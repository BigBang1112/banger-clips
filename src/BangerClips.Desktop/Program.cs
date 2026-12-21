using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Photino.NET;

var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
if (!File.Exists(Path.Combine(webRoot, "index.html")))
{
    Console.Error.WriteLine("Publish BangerClips.Desktop before starting it so it can load the bundled editor.");
    return 1;
}

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
{
    ContentRootPath = AppContext.BaseDirectory,
    WebRootPath = webRoot
});
builder.Configuration["AllowedHosts"] = IPAddress.Loopback.ToString();
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));

await using var server = builder.Build();
server.UseDefaultFiles();
// The bundled editor includes files the default content types skip, such as the ICU .dat data.
server.UseStaticFiles(new StaticFileOptions
{
    ServeUnknownFileTypes = true,
    DefaultContentType = "application/octet-stream"
});
await server.StartAsync();

var editorUri = new Uri(server.Urls.Single());
var window = new PhotinoWindow().SetTitle("BangerClips").Load(editorUri.ToString());
window.NavigationStarting += (_, navigation) =>
{
    navigation.Cancel = !navigation.Uri.IsAbsoluteUri ||
        navigation.Uri.GetLeftPart(UriPartial.Authority) != editorUri.GetLeftPart(UriPartial.Authority);
};

return new PhotinoApplication().Run(window);
