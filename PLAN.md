# BangerClips plan

Local video trimmer for people who collect clips and want to reclaim disk space. One Blazor WebAssembly app runs on a static HTTPS site and inside PhotinoX.

## First release

- **Trim a video**
  - Open or drop a clip and preview it.
  - Adjust start and end handles or enter timestamps.
  - Export one kept range.
- **Fit a maximum file size**
  - Optional limit in MB or MiB.
  - Keep the approved range and show when re-encoding is needed.
  - Verify the finished file against the limit.
- **Clean up folders**
  - Add folders and scan their subfolders.
  - Review suggested cuts with a preview and estimated savings.
  - Adjust, approve, or skip each clip, then export the approved queue.
  - Default to lossless stream copy.
- **Everywhere**
  - Process videos on the device.
  - Export to separate files, so users verify results before removing originals in their file manager.

## Project structure and hosting

- **`BangerClips.Core`**
  - Trim ranges, suggestions, render and size rules, FFmpeg job definitions, and editor command contracts.
  - The UI and both agent integrations use the same commands and validation.
- **`BangerClips.Web`**
  - Standalone Blazor UI plus TypeScript modules for file access, playback, ffmpeg.wasm, and WebMCP.
  - Publish `wwwroot` to static HTTPS hosting with the WASM MIME type and relative asset and worker URLs.
  - Prefer a host that sends the cross-origin isolation headers multithreaded FFmpeg needs ([FFmpeg](#ffmpeg)).
  - Test root and subpath deployments. [Blazor WebAssembly deployment](https://learn.microsoft.com/en-us/aspnet/core/blazor/host-and-deploy/?view=aspnetcore-11.0), [Blazor app base path](https://learn.microsoft.com/en-us/aspnet/core/blazor/host-and-deploy/app-base-path?view=aspnetcore-11.0)
- **`BangerClips.Desktop`**
  - Packages the same published web assets and serves them offline to PhotinoX over loopback.
  - Runs native FFmpeg instead of ffmpeg.wasm.
  - Native dialogs and scoped, seekable file access for desktop folders.
  - Accepts typed commands only from the exact app origin; passes granted file IDs across the bridge.
  - Validate on Windows first. [PhotinoX](https://github.com/ivanvoyager/PhotinoX)
- **`BangerClips.Mcp`**
  - Desktop stdio companion that forwards requests to the running editor.

## Build, quality, and TypeScript

- **SDK**
  - Target `net11.0` and C# 15.
  - Pin in `global.json`: a stable SDK (`rollForward: disable`, `allowPrerelease: false`) and the `Microsoft.Testing.Platform` test runner.
- **NuGet**
  - Central versions (`Directory.Packages.props`).
  - Committed lock files (`packages.lock.json`); platform-specific restores go under `obj/`.
  - 72-hour cooldown for automatic version selection (`minPublishAgeHours="72"`).
  - Audit all transitive dependencies: fail on high and critical advisories (`NU1903`, `NU1904`), keep low and moderate (`NU1901`, `NU1902`) as warnings.
- **Analyzers**
  - Nullable references, .NET analyzers, `EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`.
  - `Meziantou.Analyzer` (selective mode) and `Microsoft.VisualStudio.Threading.Analyzers` on every project.
  - Errors in `.editorconfig`: folder-matching namespaces (`IDE0130`), platform compatibility (`CA1416`), disposal (`CA2000`), `ValueTask` usage (`CA2012`), `CancellationToken` forwarding (`CA2016`), exact stream reads (`CA2022`), source layout (`MA0240`, `MA0241`), synchronous waits (`VSTHRD002`), unawaited TUnit assertions (`TUnitAssertions0002`).
- **Code layout**
  - One handwritten C# type per file via `BannedSyntaxes.SourceLayout.txt`; a top-level entry point counts as the file's type.
  - File-scoped namespaces matching folders.
  - Whitespace verified with `dotnet format whitespace`.
  - Comment only what the code can't say: why a choice was made, a constraint, or a workaround. No comments that restate the code, and no doc comments on self-explanatory members.
- **Project rules**
  - `BangerClips.Core` stays AOT- and trim-compatible (`IsAotCompatible`).
  - `BangerClips.Mcp` bans `System.Console` (`Microsoft.CodeAnalysis.BannedApiAnalyzers`, `BannedSymbols.txt`) because stdout carries only MCP messages. Diagnostics go through logging, or stderr with a justified suppression.
- **TypeScript build**
  - App-owned browser modules, workers, and interop are TypeScript.
  - Bun builds entry points as ES modules, minified for Release. [Bun bundler](https://bun.sh/docs/bundler)
  - Output feeds the Blazor publish, which fingerprints, compresses, and packages it.
  - Pin Bun, commit `bun.lock`, and use `bun install --frozen-lockfile` once the first modules land.
- **TypeScript checks**
  - `strict`, `noUncheckedIndexedAccess`, `exactOptionalPropertyTypes`.
  - DOM types for browser interop, Web Worker types for workers.
  - CI runs `tsc --noEmit` and type-aware ESLint with zero warnings, covering explicit `any`, unsafe assignments or calls, and unhandled promises. [TypeScript compiler options](https://www.typescriptlang.org/tsconfig/), [typescript-eslint configurations](https://typescript-eslint.io/users/configs/#strict-type-checked)
- **Boundaries**
  - Typed request and result shapes for Blazor interop, worker messages, the PhotinoX bridge, and WebMCP.
  - Validate incoming payloads as `unknown` before use.
  - Only IDs, timing, and status cross Blazor interop.
  - Video bytes stay in the file and worker layer on the web and in the native host on desktop; they never cross the PhotinoX bridge.

## FFmpeg

- **Web** runs ffmpeg.wasm. **Desktop** runs native FFmpeg: several times faster, hardware encoders, no WebAssembly memory limit, and no file bytes through the PhotinoX bridge. [ffmpeg.wasm performance](https://ffmpegwasm.netlify.app/docs/performance/)

### Shared jobs

- `BangerClips.Core` defines each probe, detection, and render as a job: inputs, arguments, expected outputs, and verification checks.
- Runners report progress, cancellation, and results through one contract, so both platforms produce the same cut points, effective ranges, and size estimates.
- Pin each runner's FFmpeg on its own: the ffmpeg.wasm 0.12 cores are FFmpeg 5.1, and desktop ships a current release. Both take the same jobs, and CI runs the same render cases on both runners, comparing cut points and ranges within a tolerance. For example, FFmpeg 8 hides the AAC encoder delay through the MP4 edit list, so it reads the 4.022 s test clip as 4.000 s.
- Start with MP4/MOV, H.264 video, and AAC audio where present. Verify supported tracks and preview behavior with real files.
- Include each FFmpeg build's required notices and source materials. BangerClips is GPLv3, so GPL builds (such as with x264) are compatible. [FFmpeg licensing](https://ffmpeg.org/legal.html)

### Web (ffmpeg.wasm)

- **Loading** [ffmpeg.wasm project](https://github.com/ffmpegwasm/ffmpeg.wasm), [FFmpeg worker API](https://ffmpegwasm.netlify.app/docs/api/ffmpeg/classes/ffmpeg/)
  - Use upstream `@ffmpeg/ffmpeg` directly from TypeScript.
  - Load `@ffmpeg/core-mt` when `crossOriginIsolated` is true, `@ffmpeg/core` otherwise; both take the same jobs.
  - Pin compatible versions, self-host the worker and WASM assets, and load them on the first probe or export.
- **Cross-origin isolation** [Cross-origin isolation](https://developer.mozilla.org/en-US/docs/Web/API/Window/crossOriginIsolated)
  - `@ffmpeg/core-mt` needs `SharedArrayBuffer`, which requires `Cross-Origin-Opener-Policy: same-origin` and `Cross-Origin-Embedder-Policy: require-corp`.
  - All assets are self-hosted, so `require-corp` blocks nothing.
  - Prefer a host that sends the headers over a service worker that adds them, which costs a reload on first visit.
- **Threads**: `@ffmpeg/core-mt` 0.12 starts a fixed pool of 32 worker threads and `load()` takes no thread count, so cap FFmpeg's own `-threads` per job, lower for jobs with many inputs. Encodes pass `-threads 4` to both the decoder and the encoder there; native FFmpeg chooses its own.
- **Exit codes**: the 0.12 cores never set `ffprobe`'s exit code, so the web runner treats a probe that wrote all its outputs as successful.
- **Files and jobs** [Emscripten file systems](https://emscripten.org/docs/api_reference/Filesystem-API.html), [ffmpeg.wasm limits](https://ffmpegwasm.netlify.app/docs/faq/)
  - Preview local files with object URLs.
  - Read inputs on demand with WORKERFS where supported, with a size-checked fallback; write outputs outside the read-only mount.
  - One job at a time; release resources after each job; restart the worker on cancellation.
  - Test representative footage and show a clear error for jobs beyond the 4 GB WebAssembly memory limit.

### Desktop (native FFmpeg)

- **Binaries**
  - Ship pinned `ffmpeg` and `ffprobe` for each runtime in the desktop package.
  - Build them in CI, or download pinned builds checked against recorded SHA-256 hashes.
  - Windows: the BtbN `win64-gpl-shared` build of FFmpeg 8.1.4, pinned by release tag and SHA-256 in `BangerClips.Desktop.csproj`, cached under `artifacts/cache/ffmpeg`. Mirror the archive to this repository's GitHub releases, because BtbN prunes old autobuilds.
  - Move to a new FFmpeg release only after the 72-hour cooldown, and right away for security releases.
  - Run them as separate processes; don't link FFmpeg.
- **Running jobs**
  - One job at a time.
  - Arguments as a list (`ProcessStartInfo.ArgumentList`), never a shell string.
  - `-nostdin` and `-protocol_whitelist file,pipe`, so inputs can only reference local files.
  - Progress from `-progress pipe:1`; cancel by ending the process tree and deleting partial outputs.
- **Encoders**
  - Default to the web build's software encoders so results match.
  - Opt-in hardware encoders (NVENC, Quick Sync, AMF, VideoToolbox) when `ffmpeg -encoders` lists them and a short test encode succeeds.
  - Same export verification for hardware-encoded output.
- **Preview**: serve granted files through the loopback server with HTTP range requests, scoped to granted file IDs.
- **Security**: native FFmpeg parses inputs with the user's permissions, not in a browser sandbox. Treat inputs as untrusted and ship FFmpeg security releases through desktop updates.

### Render modes

- **Keep original quality**
  - Copy compatible video and audio packets at safe cut points; retain playback metadata.
  - Show the effective range before approval; if the requested start falls between safe boundaries, keep the selected footage.
  - Flag tracks that cannot be preserved.
  - The review finds the keyframe at or before the start by reading the video packets from 10 s before it (or from the beginning if none is that close), the same keyframe `-ss` lands on for stream copy; the size is estimated from the source's average bitrate.
- **Precise cut**
  - Source timestamps and a high-quality encode for exact boundaries.
  - H.264 at CRF 18 with the `faster` preset, so WebAssembly encodes of long clips stay practical; audio is copied, and WebM sources become Matroska because WebM can't hold H.264.
  - Preserve resolution, frame timing, and playback properties where supported.
  - Show any quality or track changes before export.
- **Fit maximum size**
  - Try stream copy when it meets the approved range and cap.
  - Otherwise encode: reserve space for audio and container overhead, then set the video bitrate from the duration.
  - Measure the finalized file, retry overshoots a bounded number of times, and report an error if the range cannot fit.
  - CRF 18 under a `-maxrate` ceiling with a one-second buffer: footage that compresses well keeps its quality, and the rest is held to the budget. 2% plus 4 KiB is reserved for the container, AAC gets 32–160 kbit/s depending on the budget, and video below 16 kbit/s is reported as not fitting.
  - Up to 3 encodes, each scaling the video bitrate by how far over the last one came out, with a 5% margin. A stream copy that comes out over the limit is re-encoded to fit the same approved range.
- **Verification** [FFmpeg seeking, stream copy, and encoding options](https://ffmpeg.org/ffmpeg.html)
  - Check every export for duration and expected streams by probing the finished file.
  - Duration tolerances: 100 ms (or two frames) short; 400 ms long for stream copy, whose whole packets and B-frame delay run past the end, and 150 ms long for encodes. Copies must keep their codecs, and video keeps its dimensions.
  - An export that fails its checks is discarded, not offered for saving.
  - Publish capped exports only after checking the exact byte count and that the approved range is intact.

## Folder cleanup

- **Scanning** [Directory picker](https://developer.mozilla.org/en-US/docs/Web/API/Window/showDirectoryPicker), [Relative paths from folder input](https://developer.mozilla.org/en-US/docs/Web/API/File/webkitRelativePath)
  - Scan only roots the user chose.
  - Web: `showDirectoryPicker()` where supported, `webkitdirectory` input as the fallback.
  - Desktop: native enumeration, skipping linked directories.
  - Show relative paths and per-file errors while the queue proceeds.
  - Only `.mp4`, `.m4v`, `.mov`, `.mkv`, and `.webm` files are added; hidden files and folders are skipped. Relative paths start with the chosen folder's name.
  - Clips are analyzed one at a time, and every FFmpeg job goes through one queue, so a keyframe lookup started while the folder is being analyzed waits its turn. Both workspaces stay mounted, so analysis keeps running while a single clip is trimmed.
- **Suggestions** [FFmpeg detection filters](https://ffmpeg.org/ffmpeg-filters.html)
  - Inspect short windows at each clip's start and end for black frames, frozen or low-motion footage, and silence where audio exists.
  - Conservative thresholds and a small buffer around activity; leave the range intact when evidence or savings are weak.
  - Show the reason, requested and effective bounds, and expected savings.
  - Let the user preview both boundaries and edit, approve, or skip.
  - Clips up to 40 s are analyzed whole; longer ones by their first and last 20 s. Each window is decoded once, with the video scaled to 160 px wide for `blackdetect` (`d=0.5`, `pic_th=0.98`, `pix_th=0.10`) and `freezedetect` (`n=-50dB`, `d=1`), and the first audio stream through `silencedetect` (`n=-50dB`, `d=1`). The job sets `-loglevel info` itself, because ffmpeg.wasm keeps the log level an earlier FFprobe run set.
  - Footage counts as inactive where it is black or frozen and, when the clip has audio, also silent. Stretches less than 100 ms apart merge. Only stretches touching the start or end count; the cut keeps 0.5 s next to the activity, is made only when it removes at least 1 s, and must leave at least 1 s.
  - The suggestion is planned as a stream copy. When the keyframe before the start is the clip's first frame, or the estimated copy saves nothing, no cut is suggested.
- **Export**
  - Save validated exports to a separate destination, preserving the folder tree where directory writes are available; otherwise offer distinctly named downloads.
  - Check for source changes first, never overwrite existing files, and flag exports that save no space.
  - Report the measured size difference per export, paired with the original for manual cleanup.
  - Approved clips are exported as stream copies and verified like single-clip exports. Each is saved as `<name> (trimmed).<ext>` in the same folders under the destination, including the scanned folder's name. A source is re-checked by size and modification time just before its export. A name already taken fails that clip with a message, and the queue goes on.
  - Web: the destination comes from `showDirectoryPicker({ mode: "readwrite" })`. Without it, exports become downloads named after their whole path, such as `Clips - Session 2 - outro (trimmed).mp4`.
  - Desktop: the destination comes from a native folder dialog. Paths are checked to stay inside it, files are created with `FileMode.CreateNew`, and a partial file from a failed copy is removed.

## Agent integration

- **Static web app** [WebMCP imperative API](https://developer.chrome.com/docs/ai/webmcp/imperative-api)
  - Opt-in WebMCP tools registered through a small TypeScript adapter.
  - Check browser support at runtime; unregister tools when access is turned off.
  - Tools are registered with `document.modelContext.registerTool(tool, { signal })`, and aborting the signal unregisters them. The checkbox only appears when `registerTool` exists.
  - A thrown error reaches the agent only as a generic "Tool execution failed", so a refusal comes back as a result, `{"error": "…"}`, that says why. MCP tool errors do the same.
- **PhotinoX** [MCP C# SDK transports](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/transports/transports.html), [.NET current-user pipe behavior](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/11/namedpipeserverstream-unix-permissions)
  - The companion uses the official C# MCP SDK over stdio.
  - It forwards typed commands to the live editor through a current-user-only named pipe.
  - Check opt-in on each call; return a clear error when the app is closed or access is disabled.
  - The companion ships in `mcp/` beside the app and connects anew for each call: one JSON request and one JSON response, each on a line of at most 1 MiB. The app creates the pipe `BangerClips.Agent` with `CurrentUserOnly` and `FirstPipeInstance`, so another process can't create it first. A second window leaves it to the first.
  - The app forwards a call to the page only while the page reports access on. The page checks again, so a reload, which turns access off, refuses calls too. A call the page doesn't answer within 5 minutes fails.
- **Tools**
  - Both transports expose `get_editor_state`, `get_trim_suggestion`, `set_trim_range`, and `prepare_export` with matching contracts and session clip IDs.
  - Tools inspect the current clip, edit draft ranges, and prepare export settings.
  - Folder access and file writes require direct user action in the app.
  - Core holds the definitions (names, descriptions, JSON schemas) and the dispatcher. The browser registers them and the companion lists them, and both run calls through the same dispatcher in the page.
  - Arguments are read strictly: no unknown properties, no numbers given as strings, and camelCase enum names only (`streamCopy`, `precise`).
  - A new clip ID is issued each time a clip opens, so a call meant for an earlier clip is refused. `prepare_export` fills in the export options and shows the review; only the user's **Export** starts it. Access is per session and never saved.

## Desktop updates

- **Velopack** [Velopack](https://docs.velopack.io/)
  - Package `BangerClips.Desktop` with Velopack and update from GitHub Releases.
  - Per-user installs without admin rights, delta packages when available, updates applied after the app exits.
  - Covers Windows, macOS, and Linux like PhotinoX; maintained successor to Squirrel.
- **App code**
  - Call `VelopackApp.Build().Run()` first in `Program.cs`, before the loopback server starts.
  - Skip update checks when the copy isn't installed, such as development builds and tests.
  - Keep the updater behind a small interface so view models can be tested with a fake.
  - Velopack 1.2.161 behind `IAppUpdater`; `UpdateCoordinator` holds the rules (check, background download, install on exit, restart refused during a job) and pushes each status to the page, which keeps the one with the highest revision.
  - `BANGERCLIPS_UPDATE_SOURCE` names a folder of packed releases to update from instead of GitHub, to try an update locally.
- **Package contents**
  - The Windows installer installs the ASP.NET Core Runtime and WebView2 through Velopack's prerequisite support; switch to a self-contained publish if that proves unreliable.
  - Pinned FFmpeg executables; delta updates skip them unless an FFmpeg release ships.
  - `BangerClips.Mcp`, so the companion and editor always share one command contract.
  - MCP clients register the companion at the install's stable path (`%LOCALAPPDATA%\BangerClips\current\mcp`), which survives updates.
  - The companion keeps running across app restarts, so the agent client keeps its connection. Velopack stops it before replacing the install's files, and the client starts it again; the smoke test confirmed a companion from the updated install reaches the updated app.
- **Checking and installing**
  - Check at startup and on demand, with a setting to turn checks off.
  - The only network request the desktop app makes on its own.
  - Show the new version and release notes, download in the background, and install on restart or quit, never during an export.
- **Releasing**
  - Triggered by a version tag; each runtime publishes on its own runner and is smoke-tested. Only Windows so far, since only a Windows FFmpeg build is bundled.
  - Release notes live in `release-notes/<version>.md`; the workflow refuses a tag without them, since installed copies show them before updating.
  - Pack with `vpk` pinned in `dotnet-tools.json`, building deltas against the previous release.
  - Attest the packages and upload them to a draft release that a person publishes.
  - One channel per runtime; pre-releases stay off the stable channel.
  - Releases are not code-signed; the release notes and README warn that SmartScreen and Gatekeeper flag the first install.

## Reuniverse UI

- Use `Reuniverse.Razor` for layout, theme, and controls, including its minified stylesheet and theme script. [Reuniverse source](https://github.com/BigBang1112/reuniverse)
- Match the timeline and trim handles to the library's typography, colors, and focus treatment.
- Two entry points: **Trim video** and **Clean up folder**.
- The trim workspace fits one window: preview and timeline on the left, export on the right. Agent access and updates sit in a settings popover.
- The timeline shows frames of the clip, the preview position, and the footage a lossless cut keeps before the start; pressing it seeks the preview.
- Shared styles live in `wwwroot/app.css`, built on Reuniverse's tokens so both themes work.
- Preview and timeline get priority, export controls stay nearby, and trim handles are keyboard accessible.

## Build order and verification

1. **Compatibility**: publish a Reuniverse-styled page; preview, probe, and render a representative clip in the browser with both ffmpeg.wasm cores and with native FFmpeg in a packaged PhotinoX window.
2. **Single-video editing**: lossless cut, precise cut, and capped export; check size and stream timing; cancellation leaves the next render usable.
3. **Folder cleanup**: scan a nested fixture, adjust a suggestion, approve an export, and confirm the saved file keeps its encoded streams; check a failed input, a destination collision, and savings reporting.
4. **Agent support**: WebMCP in a supported browser and stdio MCP from a real client in the packaged app; tools update the live draft and exports still need user confirmation.
5. **Desktop updates**: update an installed older release to a newer one after exit; check a delta update, that updates wait for a running export, and that the MCP companion still connects.

### Testing

- **Unit and integration tests**
  - TUnit on `Microsoft.Testing.Platform` for trim ranges, suggestion rules, size calculations, and export validation.
  - Fast in-process unit tests under `[UnitTest]`, with `Method_Scenario_ExpectedResult` names and Arrange / Act / Assert.
  - Browser and process tests under `[IntegrationTest]`.
  - Convention tests (`TestConventionTests`) enforce categories and unit test naming.
- **Coverage**
  - Cobertura line coverage with `coverage.config`; reports from `dotnet-reportgenerator-globaltool` pinned in `dotnet-tools.json`.
  - CI verifies formatting (`dotnet format whitespace`), locked restores, and at least 75% line coverage across the tested .NET assemblies.
  - Core, Desktop, and Mcp are covered, merged into one report.
- **Browser tests** [Playwright for .NET](https://playwright.dev/dotnet/docs/library)
  - TUnit with Playwright for .NET against the published app in CI.
  - Chromium for real ffmpeg.wasm renders and downloads, including an impossible cap and cancellation.
  - Run on a test server that sends the isolation headers (`@ffmpeg/core-mt`) and one that doesn't (`@ffmpeg/core`).
  - Cover nested folder import, keyboard editing, and an export that fits the exact byte cap.
  - Smoke-test Firefox and WebKit for the browser fallback.
- **Desktop tests**
  - CI runs the shared render cases through the native runner and checks that cut points, effective ranges, and verification results match the ffmpeg.wasm runs within a tolerance.
  - Bridge tests send the editor page's requests to the host with a stand-in window: origin checks, file grants, saving without replacing files, and cancellation.
  - Smoke-test the packaged PhotinoX app for native folder selection, offline rendering with the bundled FFmpeg, and the stdio connection.
