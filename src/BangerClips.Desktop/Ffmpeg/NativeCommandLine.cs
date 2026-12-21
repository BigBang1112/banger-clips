using System.Text.RegularExpressions;
using BangerClips.Core.Jobs;

namespace BangerClips.Desktop.Ffmpeg;

internal static partial class NativeCommandLine
{
    // Inputs may only be local files, so a crafted media file cannot make FFmpeg open URLs or other protocols.
    private static readonly string[] InputProtocols = ["-protocol_whitelist", "file,pipe"];

    // FFmpeg reads progress as key=value lines on stdout; the stats line on stderr would only repeat it.
    private static readonly string[] FfmpegPrefix = ["-nostdin", "-nostats", "-progress", "pipe:1"];

    [GeneratedRegex(@"^[\w-][\w.-]*$")]
    private static partial Regex OutputName();

    /// <summary>
    /// Replaces the job's input and outputs with paths, each given the <c>file:</c> protocol so that no name, such as
    /// one with a colon, is read as another protocol.
    /// </summary>
    public static IReadOnlyList<string> Build(FfmpegJob job, string inputPath, string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentException.ThrowIfNullOrEmpty(inputPath);
        ArgumentException.ThrowIfNullOrEmpty(outputDirectory);

        if (job.Arguments.Count(argument => argument.Kind == JobArgumentKind.Input) != 1)
        {
            throw new ArgumentException("A job takes exactly one input.", nameof(job));
        }

        var commandLine = new List<string>();
        if (job.Tool == FfmpegTool.Ffmpeg)
        {
            commandLine.AddRange(FfmpegPrefix);
        }

        for (var index = 0; index < job.Arguments.Count; index++)
        {
            var argument = job.Arguments[index];
            switch (argument.Kind)
            {
                case JobArgumentKind.Literal:
                    if (argument.Value == "-i" && index + 1 < job.Arguments.Count &&
                        job.Arguments[index + 1].Kind == JobArgumentKind.Input)
                    {
                        commandLine.AddRange(InputProtocols);
                    }

                    commandLine.Add(argument.Value);
                    break;
                case JobArgumentKind.Input:
                    if (job.Tool == FfmpegTool.Ffprobe)
                    {
                        commandLine.AddRange(InputProtocols);
                    }
                    else if (index == 0 || job.Arguments[index - 1] != JobArgument.Literal("-i"))
                    {
                        throw new ArgumentException("An FFmpeg job names its input after -i.", nameof(job));
                    }

                    commandLine.Add("file:" + Path.GetFullPath(inputPath));
                    break;
                case JobArgumentKind.TextOutput:
                case JobArgumentKind.FileOutput:
                    if (!OutputName().IsMatch(argument.Value))
                    {
                        throw new ArgumentException($"'{argument.Value}' is not a plain output file name.", nameof(job));
                    }

                    commandLine.Add("file:" + Path.Combine(Path.GetFullPath(outputDirectory), argument.Value));
                    break;
                default:
                    throw new ArgumentException($"Unknown argument kind {argument.Kind}.", nameof(job));
            }
        }

        return commandLine;
    }
}
