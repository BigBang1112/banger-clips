# Banger Clips

Local video trimming and folder cleanup. See [the project plan](PLAN.md) for the release scope and codebase quality standards.

- `BangerClips.Core` defines trim ranges, the agent tools and their editor commands, the FFmpeg jobs both runners execute, and probe parsing.
- `BangerClips.Web` builds the standalone Blazor WebAssembly app and uses the minified styles and theme script shipped by `Reuniverse.Razor`. Its TypeScript modules in `scripts/` handle file access, preview, and ffmpeg.wasm.
- `BangerClips.Desktop` packages the published editor and opens it in PhotinoX using a loopback server.
- `BangerClips.Mcp` is the stdio MCP companion of the desktop app. It forwards tool calls to the open editor over a named pipe only the current user can open.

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

## Install and update

The desktop app is released on [GitHub Releases](https://github.com/BigBang1112/banger-clips/releases). `BangerClips-win-Setup.exe` installs it for the current user without admin rights, into `%LOCALAPPDATA%\BangerClips`, and installs the ASP.NET Core 11 Runtime and WebView2 first if they are missing.

Releases are not code-signed, so SmartScreen warns on the first install ("Windows protected your PC"). Choose **More info**, then **Run anyway**. Each release attests its packages; check a download with `gh attestation verify BangerClips-win-Setup.exe --repo BigBang1112/banger-clips`.

An installed copy checks for a new release when it starts and when **Check for updates** is pressed. This is the only request the app makes on its own; untick **Check for updates when BangerClips starts** to stop it (the choice is kept in `%APPDATA%\BangerClips\settings.json`). A found release downloads in the background, as a delta when one is published. It installs when the app closes, or right away with **Restart to update**, which waits while an export runs. Copies run from a build or publish folder don't update.

To try an update without publishing one, pack two versions with `dotnet vpk pack` into one folder, install the older one, and start it with `BANGERCLIPS_UPDATE_SOURCE` set to that folder.

## Agents

Agents can read the clip open in **Trim video**, get a trim suggestion, set the draft range, and prepare an export. They can't open, export, or save files; the user presses **Export** and saves. Access is off until the user ticks **Let AI agents use the trim editor**, and it turns off again when the page closes.

- **Browser**: the tools are registered through WebMCP (`document.modelContext`). The checkbox appears only where the browser offers it. That is Chrome 149 or later and Edge 150 or later, during their origin trial or with `chrome://flags/#enable-webmcp-testing`.
- **Desktop**: point the agent client at the companion in the install folder; that path stays the same across updates. It starts over stdio and answers every call with an error while the app is closed or access is off. Installing an update stops a running companion, so the agent client has to start it again (restart the client if it doesn't).

```json
{
  "mcpServers": {
    "bangerclips": { "command": "C:\\Users\\<you>\\AppData\\Local\\BangerClips\\current\\mcp\\BangerClips.Mcp.exe" }
  }
}
```

## Checks

Type-check and lint the TypeScript (strict compiler options and type-aware ESLint with no warnings allowed):

```sh
cd src/BangerClips.Web
bun run check
```

Verify formatting, run the Core, Desktop, and Mcp tests with coverage, and generate one report from them:

```sh
dotnet tool restore
dotnet format whitespace BangerClips.slnx --verify-no-changes --no-restore
dotnet test --project tests/BangerClips.Core.Tests -c Release --no-build \
  --coverage --coverage-output-format cobertura --coverage-output core.cobertura.xml \
  --coverage-settings tests/coverage.config --results-directory TestResults
dotnet test --project tests/BangerClips.Desktop.Tests -c Release --no-build \
  --coverage --coverage-output-format cobertura --coverage-output desktop.cobertura.xml \
  --coverage-settings tests/coverage.config --results-directory TestResults
dotnet test --project tests/BangerClips.Mcp.Tests -c Release --no-build \
  --coverage --coverage-output-format cobertura --coverage-output mcp.cobertura.xml \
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

The Desktop tests run on Windows only. Their integration tests run the bundled FFmpeg: they probe and trim the fixtures in each export mode, including a size limit that has to be met to the byte, cancel a running job, and send the same requests the editor page sends over the PhotinoX bridge. They also analyze the Clips folder, and scan it through the bridge, where a directory junction must not be followed. They save into a destination without replacing files or writing outside it. They also check the agent pipe: overlapping calls, a second app that can't take the pipe name, and malformed requests. They check that calls reach the page only while access is on. They don't open a window.

The Mcp tests start the companion from its build output and talk to it with the official MCP client over stdio. A stand-in for the desktop app answers on a pipe of its own, so the tests never reach a running app.

The TUnit browser integration tests use Playwright for .NET to check the published app at the root and a subpath. They also export the fixtures with both FFmpeg cores, once from a server that sends the cross-origin isolation headers and once from one that doesn't: a stream copy that starts at an earlier keyframe, a precise cut, a size limit met to the byte, an impossible limit, and a cancelled export followed by one that succeeds. A keyboard test moves the trim handles frame by frame. A folder test uploads the Clips fixture and checks each suggestion and the broken file. It adjusts a suggestion and approves two clips, then exports them into the page's private file system, where one name is already taken. It checks the savings report, then opens the saved clip in the trim workspace to confirm its length and streams. An agent test starts the browser with `--enable-features=WebMCP` and calls the tools through `document.modelContext`. It checks that they update the live draft, refuse stale clip IDs and out-of-range values with a reason, and prepare an export without starting it. It also checks that they disappear when access is turned off. In CI it is skipped if the pinned Chromium has no WebMCP. Run these commands from the repository root.

```sh
dotnet publish src/BangerClips.Web -c Release -o artifacts/web
dotnet build tests/BangerClips.Web.Tests -c Release
dotnet test --project tests/BangerClips.Web.Tests -c Release --no-build
```

Locally, the tests use the installed Edge (Chrome outside Windows), so no browser download is needed. CI sets `CI` and uses the Chromium build pinned by Playwright, installed with `playwright.ps1 install chromium --only-shell`. Set `BANGERCLIPS_BROWSER_CHANNEL` to choose another installed browser, or to `bundled` to use the pinned build locally after installing it.

## Releasing

1. Write the release notes in `release-notes/<version>.md`. Installed copies show them before updating, and the draft release uses them; mention the SmartScreen warning for new installs.
2. Push a tag: `git tag v1.2.0 && git push origin v1.2.0`. A tag with a pre-release suffix, such as `v1.3.0-beta.1`, becomes a GitHub pre-release, which installed copies never update to.
3. The release workflow runs the CI checks, packs the desktop app with `vpk` (pinned in `dotnet-tools.json`) and a delta against the previous release, installs and starts the new setup, attests the packages, and uploads them to a draft release.
4. Read the draft and publish it. Installed copies only see published releases.
