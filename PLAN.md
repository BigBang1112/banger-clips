# BangerClips plan

BangerClips is a local video trimmer for people who collect clips and want to reclaim disk space. The same Blazor WebAssembly app runs on a static HTTPS site and inside PhotinoX.

## First release

- **Trim a video** — Open or drop a clip, preview it, adjust start and end handles or enter timestamps, then export one kept range.
- **Fit a maximum file size** — Optionally enter a limit in MB or MiB. Keep the approved range, show when re-encoding is needed, and verify the finished file against the limit.
- **Clean up folders** — Add folders, scan their subfolders, and review suggested cuts with a preview and estimated savings. Adjust, approve, or skip each clip, then export the approved queue. Default to lossless stream copy for this workflow.
- Process videos on the device. Export to separate files so users can verify the results before removing originals in their file manager.

## Project structure and hosting

- `BangerClips.Core` holds trim ranges, suggestions, render and size rules, and editor command contracts. The UI and both agent integrations use the same commands and validation.
- `BangerClips.Web` contains the standalone Blazor UI and TypeScript modules for file access, playback, ffmpeg.wasm, and WebMCP. Publish `wwwroot` to static HTTPS hosting with the WASM MIME type and relative asset and worker URLs. Test root and subpath deployments. [Blazor WebAssembly deployment](https://learn.microsoft.com/en-us/aspnet/core/blazor/host-and-deploy/?view=aspnetcore-11.0), [Blazor app base path](https://learn.microsoft.com/en-us/aspnet/core/blazor/host-and-deploy/app-base-path?view=aspnetcore-11.0).
- `BangerClips.Desktop` packages the same published web assets and serves them offline to PhotinoX over loopback. Use native dialogs and scoped, seekable file access for desktop folders. Accept typed commands from the exact app origin and pass granted file IDs across the bridge. Start desktop validation on Windows. [PhotinoX](https://github.com/ivanvoyager/PhotinoX).
- `BangerClips.Mcp` is the desktop stdio companion. The installed companion forwards requests to the running editor.

## Build, quality, and TypeScript

- Target `net11.0` and C# 15. Pin a compatible stable SDK (`rollForward: disable`, `allowPrerelease: false`) and the `Microsoft.Testing.Platform` test runner in `global.json`.
- Use central NuGet versions (`Directory.Packages.props`), committed lock files (`packages.lock.json`, with platform-specific restores redirected under `obj/`), and a 72-hour NuGet cooldown (`minPublishAgeHours="72"`) for automatic version selection. Enable NuGet auditing across all transitive dependencies and fail builds on high and critical advisories (`NU1903`, `NU1904`), leaving low and moderate advisories (`NU1901`, `NU1902`) visible as warnings.
- Enable nullable references, .NET analyzers, `EnforceCodeStyleInBuild`, and `TreatWarningsAsErrors`. Apply `Meziantou.Analyzer` (selective mode) and `Microsoft.VisualStudio.Threading.Analyzers` globally, and escalate correctness rules to errors in `.editorconfig`: folder-matching namespaces (`IDE0130`), platform compatibility (`CA1416`), disposal (`CA2000`), `ValueTask` usage (`CA2012`), `CancellationToken` forwarding (`CA2016`), exact stream reads (`CA2022`), source layout (`MA0240`, `MA0241`), synchronous waits (`VSTHRD002`), and unawaited TUnit assertions (`TUnitAssertions0002`).
- Keep one handwritten C# type per file (a top-level entry point occupies the file's type slot) via `BannedSyntaxes.SourceLayout.txt`, use file-scoped namespaces matching folders, and verify whitespace formatting with `dotnet format whitespace`.
- Keep `BangerClips.Core` AOT- and trim-compatible (`IsAotCompatible`). In `BangerClips.Mcp`, ban `System.Console` via `Microsoft.CodeAnalysis.BannedApiAnalyzers` (`BannedSymbols.txt`) because stdout carries only MCP messages; write diagnostics through logging or stderr with a justified suppression if needed.
- Write app-owned browser modules, workers, and interop in TypeScript. Use Bun to build browser entry points as ES modules and minify them for Release. Feed the generated assets into the Blazor publish so it can fingerprint, compress, and package them. Pin Bun, commit `bun.lock`, and use `bun install --frozen-lockfile` when adding the first app-owned modules. [Bun bundler](https://bun.sh/docs/bundler).
- Enable `strict`, `noUncheckedIndexedAccess`, and `exactOptionalPropertyTypes`. Use DOM types for browser interop and Web Worker types for workers. Run `tsc --noEmit` and type-aware ESLint (zero warnings) in CI for those modules, including checks for explicit `any`, unsafe assignments or calls, and unhandled promises. [TypeScript compiler options](https://www.typescriptlang.org/tsconfig/), [typescript-eslint configurations](https://typescript-eslint.io/users/configs/#strict-type-checked).
- Use typed request and result shapes for Blazor interop, worker messages, the PhotinoX bridge, and WebMCP. Validate incoming payloads as `unknown` before using them. Pass IDs, timing, and status across Blazor interop and keep video bytes in the file and worker layer.

## FFmpeg WebAssembly

- Use upstream `@ffmpeg/ffmpeg` and the single-threaded `@ffmpeg/core` directly from TypeScript. Pin compatible versions, host the worker and WASM assets with the app, and load them on the first probe or export. [ffmpeg.wasm project](https://github.com/ffmpegwasm/ffmpeg.wasm), [FFmpeg worker API](https://ffmpegwasm.netlify.app/docs/api/ffmpeg/classes/ffmpeg/).
- Preview local files with object URLs. Use WORKERFS where supported to read inputs on demand, with a size-checked fallback. Process one job at a time, release resources after each job, and restart the worker on cancellation. Test representative footage and show a clear error for files beyond the supported size. [Emscripten file systems](https://emscripten.org/docs/api_reference/Filesystem-API.html), [ffmpeg.wasm limits](https://ffmpegwasm.netlify.app/docs/faq/).
- Start with MP4/MOV footage with H.264 video and AAC audio where present. Verify supported tracks and preview behavior with real files. Check the chosen core's distribution requirements and include the required notices and source materials. [FFmpeg licensing](https://ffmpeg.org/legal.html).

### Render modes

- **Keep original quality** — Copy compatible video and audio packets at safe cut points, retain playback metadata, and show the effective range before approval. Favor keeping the selected footage if the requested start falls between safe boundaries. Flag tracks that cannot be preserved.
- **Precise cut** — Use source timestamps and a high-quality encode when the user needs exact boundaries. Preserve resolution, frame timing, and playback properties where supported. Show any quality or track changes before export.
- **Fit maximum size** — Try stream copy when it can meet the approved range and cap. If an encode is needed, reserve space for audio and container overhead, then use the duration to set a video bitrate. Measure the finalized file, retry overshoots within a bounded attempt count, and report an error if the range cannot fit.
- Verify completed exports for duration and expected streams. For capped exports, publish only after checking the exact byte count and confirming the approved range is intact. [FFmpeg seeking, stream copy, and encoding options](https://ffmpeg.org/ffmpeg.html).

## Folder cleanup

- Scan roots chosen by the user. On the web, use `showDirectoryPicker()` where supported and a `webkitdirectory` input as the fallback. On desktop, enumerate with native file access and skip linked directories. Show relative paths and per-file errors while the queue proceeds. [Directory picker](https://developer.mozilla.org/en-US/docs/Web/API/Window/showDirectoryPicker), [Relative paths from folder input](https://developer.mozilla.org/en-US/docs/Web/API/File/webkitRelativePath).
- Inspect short windows at the start and end of each clip for black frames, frozen or low-motion footage, and silence where audio exists. Use conservative thresholds, leave a small buffer around activity, and leave the range intact when evidence or savings are weak. [FFmpeg detection filters](https://ffmpeg.org/ffmpeg-filters.html).
- Show the reason, requested and effective cut bounds, and expected size savings. Let the user preview both boundaries and edit, approve, or skip the suggestion.
- Save validated exports to a separate destination, preserving the folder tree where directory writes are available. Offer distinctly named downloads otherwise. Check for source changes before exporting, avoid overwriting existing files, and flag exports that would save no space.
- Report the measured size difference for each export and pair it with the original for manual cleanup.

## Agent integration

- **Static web app** — Register opt-in WebMCP tools through a small TypeScript adapter. Check browser support at runtime and unregister tools when access is turned off. [WebMCP imperative API](https://developer.chrome.com/docs/ai/webmcp/imperative-api).
- **PhotinoX** — Use the official C# MCP SDK over stdio in the companion. Connect to the live desktop editor through a current-user-only named pipe and forward typed commands. Check opt-in on each call and return a clear error when the app is closed or access is disabled. [MCP C# SDK transports](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/transports/transports.html), [.NET current-user pipe behavior](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/11/namedpipeserverstream-unix-permissions).
- Both transports expose `get_editor_state`, `get_trim_suggestion`, `set_trim_range`, and `prepare_export` with matching contracts and session clip IDs. Tools inspect the current clip, edit draft ranges, and prepare export settings. Folder access and file writes require direct user action in the app.

## Reuniverse UI

- Use `Reuniverse.Razor` for the layout, theme, and controls, including the minified stylesheet and theme script from its package. Match the timeline and trim handles to the library's typography, colors, and focus treatment. [Reuniverse source](https://github.com/BigBang1112/reuniverse).
- Keep two entry points, **Trim video** and **Clean up folder**. Give the preview and timeline priority, keep export controls nearby, and make the trim handles keyboard accessible.

## Build order and verification

1. **Compatibility**
   - Publish a Reuniverse-styled page. Confirm the same build can preview, probe, and render a representative clip in the browser and in a packaged PhotinoX window.
2. **Single-video editing**
   - Verify a lossless cut, a precise cut, and a capped export. Check the finished file's size and stream timing and confirm cancellation leaves the next render usable.
3. **Folder cleanup**
   - Scan a nested fixture, review and adjust a suggestion, approve an export, and verify the saved file retains its encoded streams. Check a failed input, a destination collision, and accurate savings reporting.
4. **Agent support**
   - Exercise WebMCP in a supported browser and stdio MCP from a real client in the packaged app. Check that tools update the live draft and still require user confirmation before exporting.

- Use TUnit on `Microsoft.Testing.Platform` for trim ranges, suggestion rules, size calculations, and export validation. Keep unit tests fast and in-process under `[UnitTest]` with `Method_Scenario_ExpectedResult` naming and Arrange / Act / Assert structure, and browser or process tests under `[IntegrationTest]`. Enforce test categories and unit test naming automatically with convention tests (`TestConventionTests`).
- Collect Cobertura line coverage with `coverage.config` and render reports with pinned `dotnet-reportgenerator-globaltool` (`dotnet-tools.json`). CI verifies formatting (`dotnet format whitespace`), locked restores, and a minimum of 75% line coverage across the tested .NET assemblies (expanding coverage scope to include `BangerClips.Desktop` and `BangerClips.Mcp` as their application logic and tests land).
- Run C# browser tests with TUnit and Playwright for .NET against the published app in CI. Use Chromium for real ffmpeg.wasm renders and downloads, including an impossible cap and cancellation. Cover nested folder import, keyboard editing, and an export that fits the exact byte cap. Smoke-test Firefox and WebKit for the browser fallback. [Playwright for .NET](https://playwright.dev/dotnet/docs/library).
- Smoke-test the packaged PhotinoX app separately for native folder selection, offline rendering, and the stdio connection.
