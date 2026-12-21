# Banger Clips

Local video trimming and folder cleanup. See [the project plan](PLAN.md) for the release scope and codebase quality standards.

- `BangerClips.Core` defines trim ranges, shared editor commands, the FFmpeg jobs both runners execute, and probe parsing.
- `BangerClips.Web` builds the standalone Blazor WebAssembly app and uses the minified styles and theme script shipped by `Reuniverse.Razor`. Its TypeScript modules in `scripts/` handle file access, preview, and ffmpeg.wasm.
- `BangerClips.Desktop` packages the published editor and opens it in PhotinoX using a loopback server.
- `BangerClips.Mcp` initializes the desktop stdio companion. Tool registration and the live editor connection are upcoming.

## Build and run

Use the .NET SDK pinned in `global.json` and the Bun version in `src/BangerClips.Web/package.json` (`packageManager`). Building `BangerClips.Web` runs `bun install --frozen-lockfile` and the Bun build, which writes the browser modules and the FFmpeg cores to `wwwroot/js`. If `bun` is not on `PATH`, pass its location with `-p:BunExecutable=<path>`.

```sh
dotnet restore BangerClips.slnx --locked-mode
dotnet build BangerClips.slnx --no-restore
dotnet run --project src/BangerClips.Web --no-build
```

In VS Code, pick a configuration in **Run and Debug**:

- **Web (VS Code browser)** opens the editor in VS Code's integrated browser.
- **Web (Edge)** opens it in a separate Edge window.
- **Desktop** publishes to `artifacts/desktop-debug` and starts the PhotinoX app.

The web configurations run `dotnet watch` with hot reload at `http://127.0.0.1:5180`, attach the JavaScript debugger, and stop the server when the session ends. C# breakpoints in the WebAssembly app are not hit, because the Blazor Gateway dev host has no WebAssembly debug proxy.

Publish the static site to `artifacts/web/wwwroot`. Serve that directory over HTTPS with `.wasm` files served as `application/wasm` and `.mjs` files as `text/javascript`. When hosting under a subpath, serve the app at the trailing-slash URL. A host that sends `Cross-Origin-Opener-Policy: same-origin` and `Cross-Origin-Embedder-Policy: require-corp` gets the multithreaded FFmpeg core; without those headers the editor uses the single-threaded one.

```sh
dotnet publish src/BangerClips.Web -c Release -o artifacts/web
```

Publish the desktop app on Windows with .NET 11 ASP.NET Core Runtime and WebView2 available on the target machine. Run `artifacts/desktop/BangerClips.Desktop.exe` from the publish output.

```sh
dotnet publish src/BangerClips.Desktop -c Release -o artifacts/desktop
```

## Checks

Type-check and lint the TypeScript (strict compiler options and type-aware ESLint with no warnings allowed):

```sh
cd src/BangerClips.Web
bun run check
```

Verify formatting, run the Core and Desktop tests with coverage, and generate one report from both:

```sh
dotnet tool restore
dotnet format whitespace BangerClips.slnx --verify-no-changes --no-restore
dotnet test --project tests/BangerClips.Core.Tests -c Release --no-build \
  --coverage --coverage-output-format cobertura --coverage-output core.cobertura.xml \
  --coverage-settings tests/coverage.config --results-directory TestResults
dotnet test --project tests/BangerClips.Desktop.Tests -c Release --no-build \
  --coverage --coverage-output-format cobertura --coverage-output desktop.cobertura.xml \
  --coverage-settings tests/coverage.config --results-directory TestResults
dotnet tool run reportgenerator -reports:"TestResults/*.cobertura.xml" \
  -targetdir:TestResults/coverage-report -reporttypes:"Html;MarkdownSummaryGithub;Cobertura"
```

Three fixtures back the integration tests:

- `tests/Fixtures/sample.mp4`: 4 s of 320×180 H.264 and AAC, with a keyframe every second.
- `tests/Fixtures/long.mp4`: 20 s of 480×270, with a keyframe every 2 s; long enough to cancel an export in the browser.
- `tests/Fixtures/Clips/`: a nested folder for cleanup, with 160×90 clips and a keyframe every second.
  - `intro.mp4` opens with 2.5 s of black silence.
  - `Session 2/outro.mp4` ends with 3 s of frozen silence.
  - `steady.mp4` has no inactive footage.
  - `Session 2/broken.mp4` is text, not a video.
  - `notes.txt` is skipped.

The Desktop tests run on Windows only. Their integration tests run the bundled FFmpeg: they probe and trim the fixtures in each export mode, including a size limit that has to be met to the byte, cancel a running job, and send the same requests the editor page sends over the PhotinoX bridge. They also analyze the Clips folder, and scan it through the bridge, where a directory junction must not be followed. They save into a destination without replacing files or writing outside it. They don't open a window.

The TUnit browser integration tests use Playwright for .NET to check the published app at the root and a subpath. They also export the fixtures with both FFmpeg cores, once from a server that sends the cross-origin isolation headers and once from one that doesn't: a stream copy that starts at an earlier keyframe, a precise cut, a size limit met to the byte, an impossible limit, and a cancelled export followed by one that succeeds. A keyboard test moves the trim handles frame by frame. A folder test uploads the Clips fixture and checks each suggestion and the broken file. It adjusts a suggestion and approves two clips, then exports them into the page's private file system, where one name is already taken. It checks the savings report, then opens the saved clip in the trim workspace to confirm its length and streams. Run these commands from the repository root.

```sh
dotnet publish src/BangerClips.Web -c Release -o artifacts/web
dotnet build tests/BangerClips.Web.Tests -c Release
dotnet test --project tests/BangerClips.Web.Tests -c Release --no-build
```

Locally, the tests use the installed Edge (Chrome outside Windows), so no browser download is needed. CI sets `CI` and uses the Chromium build pinned by Playwright, installed with `playwright.ps1 install chromium --only-shell`. Set `BANGERCLIPS_BROWSER_CHANNEL` to choose another installed browser, or to `bundled` to use the pinned build locally after installing it.
