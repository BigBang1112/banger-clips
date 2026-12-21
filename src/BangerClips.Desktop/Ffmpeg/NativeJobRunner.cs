using System.Diagnostics;
using System.Text;
using BangerClips.Core.Jobs;
using BangerClips.Desktop.Files;

namespace BangerClips.Desktop.Ffmpeg;

internal sealed class NativeJobRunner(FfmpegTools tools, FileGrants grants, ExportStore exports) : IFfmpegJobRunner, IDisposable
{
    private const int ReturnedLogLines = 60;

    // Detection jobs report their findings only in the log, so those keep every line, up to a bound.
    private const int FullLogLines = 100_000;

    private readonly SemaphoreSlim oneJobAtATime = new(1, 1);

    public async ValueTask<JobResult> RunAsync(
        FfmpegJob job,
        string inputFileId,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        // Exports are read back to verify them, so an input can also be an earlier output.
        string? inputPath = null;
        if (grants.TryGet(inputFileId, out var input))
        {
            inputPath = input.Path;
        }
        else if (!exports.TryGet(inputFileId, out inputPath))
        {
            throw new FileNotFoundException("The file is no longer open.");
        }

        if (!await oneJobAtATime.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            throw new InvalidOperationException("Another FFmpeg job is still running.");
        }

        var workDirectory = Directory.CreateTempSubdirectory("bangerclips-job-");
        try
        {
            var commandLine = NativeCommandLine.Build(job, inputPath, workDirectory.FullName);
            var (exitCode, log) = await RunProcessAsync(
                tools.PathFor(job.Tool),
                commandLine,
                job.KeepsFullLog ? FullLogLines : ReturnedLogLines,
                progress,
                cancellationToken);

            var textOutputs = new Dictionary<string, string>(StringComparer.Ordinal);
            var files = new List<JobOutputFile>();
            if (exitCode == 0)
            {
                foreach (var name in job.TextOutputs)
                {
                    var path = Path.Combine(workDirectory.FullName, name);
                    if (File.Exists(path))
                    {
                        textOutputs[name] = await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken);
                    }
                }

                foreach (var name in job.FileOutputs)
                {
                    var path = Path.Combine(workDirectory.FullName, name);
                    if (File.Exists(path))
                    {
                        var bytes = new FileInfo(path).Length;
                        files.Add(new JobOutputFile(name, exports.Adopt(path), bytes));
                    }
                }
            }

            return new JobResult(exitCode, textOutputs, files, log);
        }
        finally
        {
            try
            {
                workDirectory.Delete(recursive: true);
            }
            catch (IOException)
            {
                // A partial output still held open stays in the temp folder; the next job uses a new one.
            }

            oneJobAtATime.Release();
        }
    }

    private static async Task<(int ExitCode, string Log)> RunProcessAsync(
        string executable,
        IReadOnlyList<string> commandLine,
        int keptLogLines,
        IProgress<TimeSpan>? progress,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in commandLine)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo) ??
            throw new InvalidOperationException($"{Path.GetFileName(executable)} could not be started.");
        process.StandardInput.Close();

        var log = new Queue<string>();
        var readOutput = ReadLinesAsync(process.StandardOutput, line =>
        {
            if (FfmpegProgress.TryParseOutTime(line, out var written))
            {
                progress?.Report(written);
            }
        });
        var readErrors = ReadLinesAsync(process.StandardError, line =>
        {
            lock (log)
            {
                log.Enqueue(line);
                if (log.Count > keptLogLines)
                {
                    log.Dequeue();
                }
            }
        });

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process ended on its own in the meantime.
            }

            await process.WaitForExitAsync(CancellationToken.None);
            await Task.WhenAll(readOutput, readErrors);
            throw;
        }

        await Task.WhenAll(readOutput, readErrors);
        lock (log)
        {
            return (process.ExitCode, string.Join('\n', log));
        }
    }

    private static async Task ReadLinesAsync(StreamReader reader, Action<string> onLine)
    {
        // Read to the end even after cancellation, so the process is never blocked on a full pipe.
        while (await reader.ReadLineAsync(CancellationToken.None) is { } line)
        {
            onLine(line);
        }
    }

    public ValueTask ReleaseOutputAsync(string outputId)
    {
        exports.Release(outputId);
        return ValueTask.CompletedTask;
    }

    public void Dispose() => oneJobAtATime.Dispose();
}
