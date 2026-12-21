import { FFFSType, FFmpeg } from "@ffmpeg/ffmpeg";
import type { LogEvent, ProgressEvent } from "@ffmpeg/ffmpeg";
import { getFile, saveBlob } from "./files";
import type { DotNetObject, FfmpegCore, FfmpegJob, JobOutcome, JobOutputFile, RuntimeInfo } from "./interop";

const moduleUrl = import.meta.url;
const keptLogLines = 200;
const returnedLogLines = 60;
const progressIntervalMilliseconds = 250;

let instance: FFmpeg | undefined;
let loaded: Promise<FFmpeg> | undefined;
let runningJob: AbortController | undefined;
let jobNumber = 0;
const logLines: string[] = [];
// Detection jobs report their findings only in the log, so those keep every line, up to a bound.
const fullLogLimit = 100_000;
let fullLog: string[] | undefined;
const outputs = new Map<string, File>();

function assetUrl(path: string): string {
    return new URL(path, moduleUrl).href;
}

export function describeRuntime(): Omit<RuntimeInfo, "agentTransport"> {
    return { crossOriginIsolated: globalThis.crossOriginIsolated, core: selectedCore() };
}

// The multithreaded core needs SharedArrayBuffer, which browsers only offer to cross-origin isolated pages.
function selectedCore(): FfmpegCore {
    return globalThis.crossOriginIsolated ? "core-mt" : "core";
}

function load(): Promise<FFmpeg> {
    if (loaded !== undefined) {
        return loaded;
    }

    const ffmpeg = new FFmpeg();
    ffmpeg.on("log", (event: LogEvent) => {
        if (fullLog !== undefined && fullLog.length < fullLogLimit) {
            fullLog.push(event.message);
        }
        logLines.push(event.message);
        if (logLines.length > keptLogLines) {
            logLines.splice(0, logLines.length - keptLogLines);
        }
    });

    const core = selectedCore();
    instance = ffmpeg;
    const loading = ffmpeg.load({
        classWorkerURL: assetUrl("ffmpeg/worker.mjs"),
        coreURL: assetUrl(`ffmpeg/${core}/ffmpeg-core.mjs`),
        wasmURL: assetUrl(`ffmpeg/${core}/ffmpeg-core.wasm`),
        ...(core === "core-mt" ? { workerURL: assetUrl("ffmpeg/core-mt/ffmpeg-core.worker.mjs") } : {}),
    }).then(() => ffmpeg);
    loaded = loading;
    loading.catch(() => {
        discardInstance(ffmpeg);
    });
    return loading;
}

function discardInstance(ffmpeg: FFmpeg): void {
    if (instance === ffmpeg) {
        ffmpeg.terminate();
        instance = undefined;
        loaded = undefined;
    }
}

function extensionOf(fileName: string): string {
    const match = /\.[A-Za-z0-9]{1,8}$/.exec(fileName);
    return match?.[0].toLowerCase() ?? "";
}

function toError(reason: unknown): Error {
    return reason instanceof Error ? reason : new Error(String(reason));
}

export async function runJob(job: FfmpegJob, inputFileId: string, progress: DotNetObject): Promise<JobOutcome> {
    if (runningJob !== undefined) {
        throw new Error("Another FFmpeg job is still running.");
    }

    const cancellation = new AbortController();
    runningJob = cancellation;
    let ffmpeg: FFmpeg | undefined;
    let lastProgress = 0;
    const onProgress = (event: ProgressEvent): void => {
        const now = performance.now();
        if (now - lastProgress >= progressIntervalMilliseconds) {
            lastProgress = now;
            void progress.invokeMethodAsync("Report", event.time);
        }
    };

    try {
        // Exports are read back to verify them, so an input can also be an earlier output.
        const file = outputs.get(inputFileId) ?? getFile(inputFileId);
        ffmpeg = await load();
        ffmpeg.on("progress", onProgress);
        logLines.length = 0;
        fullLog = job.keepsFullLog ? [] : undefined;

        const directory = `/job${String(++jobNumber)}`;
        const inputDirectory = `${directory}/in`;
        const outputDirectory = `${directory}/out`;
        const inputName = `source${extensionOf(file.name)}`;
        await ffmpeg.createDir(directory);
        await ffmpeg.createDir(inputDirectory);
        await ffmpeg.createDir(outputDirectory);
        // WORKERFS reads the file on demand inside the worker instead of copying it into WebAssembly memory.
        await ffmpeg.mount(FFFSType.WORKERFS, { blobs: [{ name: inputName, data: file }] }, inputDirectory);

        const commandLine = job.arguments.map(argument => {
            switch (argument.kind) {
                case "Literal":
                    return argument.value;
                case "Input":
                    return `${inputDirectory}/${inputName}`;
                case "TextOutput":
                case "FileOutput":
                    return `${outputDirectory}/${argument.value}`;
            }
        });

        const reportedExitCode = job.tool === "Ffmpeg"
            ? await ffmpeg.exec(commandLine)
            : await ffmpeg.ffprobe(commandLine);
        const written = new Set((await ffmpeg.listDir(outputDirectory))
            .filter(node => !node.isDir)
            .map(node => node.name));
        const expectedOutputs = job.arguments.filter(argument => argument.kind === "TextOutput" || argument.kind === "FileOutput");
        // ffmpeg.wasm 0.12 never sets the exit code of ffprobe, which stays at -1 even when it succeeds.
        const exitCode = job.tool === "Ffprobe" && reportedExitCode === -1 &&
            expectedOutputs.every(argument => written.has(argument.value))
            ? 0
            : reportedExitCode;

        const textOutputs: Record<string, string> = {};
        const files: JobOutputFile[] = [];
        for (const argument of exitCode === 0 ? expectedOutputs : []) {
            const path = `${outputDirectory}/${argument.value}`;
            if (argument.kind === "TextOutput") {
                textOutputs[argument.value] = String(await ffmpeg.readFile(path, "utf8"));
            } else {
                const data = await ffmpeg.readFile(path);
                if (typeof data === "string") {
                    throw new Error(`FFmpeg returned ${argument.value} as text.`);
                }
                const id = crypto.randomUUID();
                outputs.set(id, new File([data as Uint8Array<ArrayBuffer>], argument.value, { type: file.type }));
                files.push({ name: argument.value, id, bytes: data.byteLength });
            }
        }

        await removeJobDirectory(ffmpeg, directory, inputDirectory, outputDirectory);
        return {
            status: "completed",
            result: { exitCode, textOutputs, files, log: (fullLog ?? logLines.slice(-returnedLogLines)).join("\n") },
        };
    } catch (reason: unknown) {
        if (cancellation.signal.aborted) {
            return { status: "cancelled" };
        }
        // An error inside the worker can leave its file system in an unknown state, so the next job starts fresh.
        if (ffmpeg !== undefined) {
            discardInstance(ffmpeg);
        }
        throw toError(reason);
    } finally {
        ffmpeg?.off("progress", onProgress);
        fullLog = undefined;
        runningJob = undefined;
    }
}

async function removeJobDirectory(
    ffmpeg: FFmpeg,
    directory: string,
    inputDirectory: string,
    outputDirectory: string): Promise<void> {
    await ffmpeg.unmount(inputDirectory);
    for (const node of await ffmpeg.listDir(outputDirectory)) {
        if (!node.isDir) {
            await ffmpeg.deleteFile(`${outputDirectory}/${node.name}`);
        }
    }
    await ffmpeg.deleteDir(inputDirectory);
    await ffmpeg.deleteDir(outputDirectory);
    await ffmpeg.deleteDir(directory);
}

/** Ends the running job by ending the worker, which is the only way to stop FFmpeg inside it. */
export function cancelJob(): void {
    if (runningJob !== undefined && instance !== undefined) {
        runningJob.abort();
        discardInstance(instance);
    }
}

export function getOutput(id: string): File {
    const output = outputs.get(id);
    if (output === undefined) {
        throw new Error("The export is no longer available.");
    }
    return output;
}

export function saveOutput(id: string, fileName: string): void {
    saveBlob(getOutput(id), fileName);
}

export function releaseOutput(id: string): void {
    outputs.delete(id);
}
