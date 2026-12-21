using System.Net;
using BangerClips.Core.Agents;
using BangerClips.Desktop.Agents;
using BangerClips.Desktop.Bridge;
using BangerClips.Desktop.Ffmpeg;
using BangerClips.Desktop.Files;
using BangerClips.Desktop.Updates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Photino.NET;
using Velopack;

// Velopack runs its install, update, and uninstall hooks here and exits for them, before anything else starts.
VelopackApp.Build().Run();

var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
if (!File.Exists(Path.Combine(webRoot, "index.html")))
{
    Console.Error.WriteLine("Publish BangerClips.Desktop before starting it so it can load the bundled editor.");
    return 1;
}

if (!FfmpegTools.Bundled.Exist)
{
    Console.Error.WriteLine($"BangerClips.Desktop is missing its bundled FFmpeg at {Path.GetDirectoryName(FfmpegTools.Bundled.FfmpegPath)}.");
    return 1;
}

var grants = new FileGrants();
using var exports = new ExportStore();
using var runner = new NativeJobRunner(FfmpegTools.Bundled, grants, exports);

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
{
    ContentRootPath = AppContext.BaseDirectory,
    WebRootPath = webRoot
});
builder.Configuration["AllowedHosts"] = IPAddress.Loopback.ToString();
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));

await using var server = builder.Build();
// Cross-origin isolation lets the editor load the multithreaded FFmpeg core. Every asset is served from this
// origin, so requiring CORP blocks nothing.
server.Use((context, next) =>
{
    context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
    context.Response.Headers["Cross-Origin-Embedder-Policy"] = "require-corp";
    return next(context);
});
server.UseDefaultFiles();
// The bundled editor includes files the default content types skip, such as the ICU .dat data.
server.UseStaticFiles(new StaticFileOptions
{
    ServeUnknownFileTypes = true,
    DefaultContentType = "application/octet-stream"
});
// Previews of granted files, with range requests so the video element can seek without reading the whole file.
server.MapGet("/bridge/files/{id}", (string id) =>
    grants.TryGet(id, out var file)
        ? Results.File(file.Path, file.ContentType, enableRangeProcessing: true)
        : Results.NotFound());
await server.StartAsync();

var editorUri = new Uri(server.Urls.Single());
var window = new PhotinoWindow().SetTitle("BangerClips").Load(editorUri.ToString());
window.NavigationStarting += (_, navigation) =>
{
    navigation.Cancel = !navigation.Uri.IsAbsoluteUri ||
        navigation.Uri.GetLeftPart(UriPartial.Authority) != editorUri.GetLeftPart(UriPartial.Authority);
};

BridgeHost? bridge = null;
var updates = new UpdateCoordinator(VelopackUpdater.Create(), UpdateSettings.Load(UpdateSettings.DefaultPath), () => bridge?.JobRunning == true);
bridge = new BridgeHost(new PhotinoShell(window), editorUri, grants, exports, runner, updates);
window.RegisterWebMessageReceivedHandler((_, message) => _ = bridge.HandleAsync(message.Message, message.Uri));

using var agentLifetime = new CancellationTokenSource();
var agentPipe = Task.Run(async () =>
{
    if (!await new AgentPipeServer(AgentPipe.Name, bridge.CallEditorAsync).RunAsync(agentLifetime.Token))
    {
        await Console.Error.WriteLineAsync("Another BangerClips window already takes agent connections, so this one doesn't.");
    }
});

// The startup check is the only request the app makes on its own; it is skipped when the user turned checks off.
var updateCheck = Task.Run(() => updates.StartAsync(agentLifetime.Token));

var exitCode = new PhotinoApplication().Run(window);
await agentLifetime.CancelAsync();
await agentPipe;
try
{
    await updateCheck.WaitAsync(TimeSpan.FromSeconds(5));
}
catch (TimeoutException)
{
    // A download that won't stop is left behind; it is simply not installed.
}

// A downloaded update installs now that the window is closed, so it never replaces files under a running export.
updates.ApplyOnExit();
return exitCode;
