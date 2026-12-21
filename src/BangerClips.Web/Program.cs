using BangerClips.Core.Jobs;
using BangerClips.Web;
using BangerClips.Web.Agents;
using BangerClips.Web.Interop;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.AddSingleton<EditorModule>();
builder.Services.AddSingleton<EditorAgent>();
builder.Services.AddSingleton<WasmJobRunner>();
builder.Services.AddSingleton<IFfmpegJobRunner>(services => new SerialJobRunner(services.GetRequiredService<WasmJobRunner>()));
await builder.Build().RunAsync();
