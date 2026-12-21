import { cp, mkdir, readFile, rm, writeFile } from "node:fs/promises";
import { dirname, join } from "node:path";

const release = process.argv.includes("--release");
const projectDirectory = join(import.meta.dir, "..");
const outputDirectory = join(projectDirectory, "wwwroot", "js");
const ffmpegDirectory = join(outputDirectory, "ffmpeg");

await rm(outputDirectory, { recursive: true, force: true });

async function bundle(config: Bun.BuildConfig): Promise<void> {
    const result = await Bun.build({
        target: "browser",
        format: "esm",
        minify: release,
        sourcemap: release ? "none" : "linked",
        throw: false,
        ...config,
    });
    if (!result.success) {
        for (const log of result.logs) {
            console.error(log);
        }
        process.exit(1);
    }
}

await bundle({
    entrypoints: [join(projectDirectory, "scripts", "editor.ts")],
    outdir: outputDirectory,
    splitting: true,
});

// Module workers ignore the page's import map, so the worker and core files keep stable .mjs names that the
// Blazor publish does not fingerprint.
await bundle({
    entrypoints: [Bun.resolveSync("@ffmpeg/ffmpeg/worker", projectDirectory)],
    outdir: ffmpegDirectory,
    naming: "worker.mjs",
});

const cores = [
    { name: "@ffmpeg/core", folder: "core", files: ["ffmpeg-core.js", "ffmpeg-core.wasm"] },
    { name: "@ffmpeg/core-mt", folder: "core-mt", files: ["ffmpeg-core.js", "ffmpeg-core.wasm", "ffmpeg-core.worker.js"] },
] as const;

const notices: string[] = [];
for (const core of cores) {
    const packageJsonPath = Bun.resolveSync(`${core.name}/package.json`, projectDirectory);
    const packageDirectory = dirname(packageJsonPath);
    const target = join(ffmpegDirectory, core.folder);
    await mkdir(target, { recursive: true });
    for (const file of core.files) {
        await cp(join(packageDirectory, "dist", "esm", file), join(target, file.replace(/\.js$/, ".mjs")));
    }

    const manifest: unknown = JSON.parse(await readFile(packageJsonPath, "utf8"));
    notices.push(describePackage(core.name, manifest));
}

await writeFile(join(ffmpegDirectory, "NOTICE.txt"), [
    "BangerClips loads these FFmpeg WebAssembly builds. FFmpeg is licensed under the GPL; its source is available from",
    "https://ffmpeg.org/download.html and the build scripts from https://github.com/ffmpegwasm/ffmpeg.wasm.",
    "",
    ...notices,
    "",
].join("\n"));

function describePackage(name: string, manifest: unknown): string {
    if (typeof manifest !== "object" || manifest === null) {
        throw new Error(`${name} has no package manifest.`);
    }
    const version = "version" in manifest && typeof manifest.version === "string" ? manifest.version : "unknown";
    const license = "license" in manifest && typeof manifest.license === "string" ? manifest.license : "unknown";
    return `${name} ${version} (${license})`;
}
