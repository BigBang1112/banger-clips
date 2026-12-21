# Banger Clips

Local video trimming and folder cleanup. See [the project plan](PLAN.md) for the release scope and codebase quality standards.

- `BangerClips.Core` defines trim ranges and shared editor commands.
- `BangerClips.Web` builds the standalone Blazor WebAssembly app and uses the minified styles and theme script shipped by `Reuniverse.Razor`.
- `BangerClips.Desktop` packages the published editor and opens it in PhotinoX using a loopback server.
- `BangerClips.Mcp` initializes the desktop stdio companion. Tool registration and the live editor connection are upcoming.

## Build and run

Use the .NET SDK pinned in `global.json`.

```sh
dotnet restore BangerClips.slnx --locked-mode
dotnet build BangerClips.slnx --no-restore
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

Verify formatting, run unit tests with coverage, and generate the coverage report:

```sh
dotnet tool restore
dotnet format whitespace BangerClips.slnx --verify-no-changes --no-restore
dotnet test --project tests/BangerClips.Core.Tests -c Release --no-build \
  --coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml \
  --coverage-settings tests/BangerClips.Core.Tests/coverage.config --results-directory TestResults
dotnet tool run reportgenerator -reports:TestResults/coverage.cobertura.xml \
  -targetdir:TestResults/coverage-report -reporttypes:"Html;MarkdownSummaryGithub"
```

The TUnit browser integration tests use Playwright for .NET to check the published app at the root and a subpath. Run these commands from the repository root.

```sh
dotnet publish src/BangerClips.Web -c Release -o artifacts/web
dotnet build tests/BangerClips.Web.Tests -c Release
pwsh -File tests/BangerClips.Web.Tests/bin/Release/net11.0/playwright.ps1 install chromium --only-shell
dotnet test --project tests/BangerClips.Web.Tests -c Release --no-build
```
