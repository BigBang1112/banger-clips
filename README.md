# Banger Clips

Local video trimming and folder cleanup. See [the project plan](PLAN.md) for the release scope.

- `BangerClips.Core` defines trim ranges and shared editor commands.
- `BangerClips.Web` builds the standalone Blazor WebAssembly app and uses the minified styles and theme script shipped by `Reuniverse.Razor`.
- `BangerClips.Desktop` packages the published editor and opens it in PhotinoX using a loopback server.
- `BangerClips.Mcp` initializes the desktop stdio companion. Tool registration and the live editor connection are upcoming.

## Build and run

Use the .NET SDK in `global.json`.

```sh
dotnet restore --locked-mode
dotnet build --no-restore
dotnet run --project src/BangerClips.Web --no-build
```

Publish the static site to `artifacts/web/wwwroot`. Serve that directory over HTTPS with `.wasm` files served as `application/wasm`. When hosting under a subpath, serve the app at the trailing-slash URL.

```sh
dotnet publish src/BangerClips.Web -c Release -o artifacts/web
```

Publish the desktop app on Windows with .NET 11 ASP.NET Core Runtime and WebView2 available on the target machine. Run `artifacts/desktop/BangerClips.Desktop.exe` from the publish output.

```sh
dotnet publish src/BangerClips.Desktop -c Release -o artifacts/desktop
```

## Checks

```sh
dotnet run --project tests/BangerClips.Core.Tests
```

The TUnit browser tests use Playwright for .NET to check the published app at the root and a subpath. Run these commands from the repository root.

```sh
dotnet publish src/BangerClips.Web -c Release -o artifacts/web
dotnet build tests/BangerClips.Web.Tests -c Release
pwsh -File tests/BangerClips.Web.Tests/bin/Release/net11.0/playwright.ps1 install chromium --only-shell
dotnet run --project tests/BangerClips.Web.Tests -c Release --no-build
```
