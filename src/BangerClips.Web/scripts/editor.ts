import * as agents from "./agents";
import { desktopHost } from "./desktop-host";
import * as files from "./files";
import type { FileSource, FileState } from "./files";
import * as folders from "./folders";
import type { SaveDestination, ScannedFolder } from "./folders";
import * as runner from "./ffmpeg-runner";
import * as timeline from "./timeline";
import { expectBoolean, expectDotNetObject, expectElement, expectNumber, expectString, parseJob } from "./interop";
import type { DotNetObject, JobOutcome, RuntimeInfo } from "./interop";

// In the desktop app, files come from native dialogs and FFmpeg runs natively; dropped browser files have no path
// the host could use, so only the dialog opens files there.
let fileListener: DotNetObject | undefined;

export function attachFileSource(input: unknown, dropZone: unknown, listener: unknown): FileSource {
    const inputElement = expectElement(input, HTMLInputElement, "input");
    const dropElement = expectElement(dropZone, HTMLElement, "dropZone");
    const dotNetListener = expectDotNetObject(listener, "listener");
    if (desktopHost !== undefined) {
        fileListener = dotNetListener;
        return {
            dispose: () => {
                fileListener = undefined;
            },
        };
    }
    return files.attachFileSource(inputElement, dropElement, dotNetListener);
}

export async function openFilePicker(input: unknown): Promise<void> {
    const inputElement = expectElement(input, HTMLInputElement, "input");
    if (desktopHost === undefined) {
        inputElement.click();
        return;
    }

    const file = await desktopHost.openFile();
    if (file !== null) {
        await fileListener?.invokeMethodAsync("OnFileOpened", file);
    }
}

export async function releaseFile(fileId: unknown): Promise<void> {
    const id = expectString(fileId, "fileId");
    if (desktopHost === undefined) {
        files.releaseFile(id);
    } else {
        await desktopHost.releaseFile(id);
    }
}

function hostedFileUrl(id: string): string {
    return new URL(`bridge/files/${encodeURIComponent(id)}`, document.baseURI).href;
}

export function attachTimeline(track: unknown, canvas: unknown, playhead: unknown, clock: unknown, video: unknown, fileId: unknown,
    durationMilliseconds: unknown): FileSource {
    const elements = {
        track: expectElement(track, HTMLElement, "track"),
        canvas: expectElement(canvas, HTMLCanvasElement, "canvas"),
        playhead: expectElement(playhead, HTMLElement, "playhead"),
        clock: expectElement(clock, HTMLElement, "clock"),
        video: expectElement(video, HTMLVideoElement, "video"),
    };
    const id = expectString(fileId, "fileId");
    const duration = expectNumber(durationMilliseconds, "durationMilliseconds");
    if (desktopHost !== undefined) {
        return timeline.attachTimeline(elements, hostedFileUrl(id), duration, () => undefined);
    }
    const url = URL.createObjectURL(files.getFile(id));
    return timeline.attachTimeline(elements, url, duration, () => {
        URL.revokeObjectURL(url);
    });
}

export function showPreview(video: unknown, fileId: unknown): void {
    const videoElement = expectElement(video, HTMLVideoElement, "video");
    const id = expectString(fileId, "fileId");
    if (desktopHost === undefined) {
        files.showPreview(videoElement, id);
    } else {
        files.showHostedPreview(videoElement, hostedFileUrl(id));
    }
}

export function clearPreview(video: unknown): void {
    files.clearPreview(expectElement(video, HTMLVideoElement, "video"));
}

export function getPreviewPosition(video: unknown): number {
    return Math.round(expectElement(video, HTMLVideoElement, "video").currentTime * 1000);
}

export function seekPreview(video: unknown, milliseconds: unknown): void {
    expectElement(video, HTMLVideoElement, "video").currentTime = expectNumber(milliseconds, "milliseconds") / 1000;
}

// Blazor leaves an input's value alone when the bound value doesn't change, such as when a trim handle is held back
// at the other one, so the component puts it back itself.
export function setInputValue(input: unknown, value: unknown): void {
    expectElement(input, HTMLInputElement, "input").value = String(expectNumber(value, "value"));
}

export function describeRuntime(): RuntimeInfo {
    const agentTransport = agents.agentTransport();
    return desktopHost === undefined
        ? { ...runner.describeRuntime(), agentTransport }
        : { crossOriginIsolated: globalThis.crossOriginIsolated, core: "native", agentTransport };
}

export function enableAgentTools(toolsJson: unknown, handler: unknown): Promise<void> {
    return agents.enableAgentTools(expectString(toolsJson, "toolsJson"), expectDotNetObject(handler, "handler"));
}

export function disableAgentTools(): Promise<void> {
    return agents.disableAgentTools();
}

function requireDesktop(): NonNullable<typeof desktopHost> {
    if (desktopHost === undefined) {
        throw new Error("Only the desktop app updates itself.");
    }
    return desktopHost;
}

/** @returns The update status, or null outside the desktop app, which has nothing to update. */
export function getUpdateStatus(): Promise<unknown> {
    return desktopHost === undefined ? Promise.resolve(null) : desktopHost.getUpdateStatus();
}

export function watchUpdates(listener: unknown): FileSource {
    const dotNetListener = expectDotNetObject(listener, "listener");
    const host = requireDesktop();
    host.watchUpdates(status => {
        void dotNetListener.invokeMethodAsync("OnUpdateStatus", status);
    });
    return { dispose: () => { host.watchUpdates(undefined); } };
}

export function checkForUpdates(): Promise<unknown> {
    return requireDesktop().checkForUpdates();
}

export function setUpdateChecks(enabled: unknown): Promise<unknown> {
    return requireDesktop().setUpdateChecks(expectBoolean(enabled, "enabled"));
}

export function restartToUpdate(): Promise<void> {
    return requireDesktop().restartToUpdate();
}

export function runJob(job: unknown, inputFileId: unknown, progress: unknown): Promise<JobOutcome> {
    const parsedJob = parseJob(job);
    const id = expectString(inputFileId, "inputFileId");
    const sink = expectDotNetObject(progress, "progress");
    if (desktopHost === undefined) {
        return runner.runJob(parsedJob, id, sink);
    }
    return desktopHost.runJob(parsedJob, id, outputMicroseconds => {
        void sink.invokeMethodAsync("Report", outputMicroseconds);
    });
}

export async function cancelJob(): Promise<void> {
    if (desktopHost === undefined) {
        runner.cancelJob();
    } else {
        await desktopHost.cancelJob();
    }
}

/** @returns Whether the export was saved; false when the user cancelled the save dialog. */
export async function saveOutput(outputId: unknown, fileName: unknown): Promise<boolean> {
    const id = expectString(outputId, "outputId");
    const name = expectString(fileName, "fileName");
    if (desktopHost === undefined) {
        runner.saveOutput(id, name);
        return true;
    }
    return desktopHost.saveOutput(id, name);
}

export async function releaseOutput(outputId: unknown): Promise<void> {
    const id = expectString(outputId, "outputId");
    if (desktopHost === undefined) {
        runner.releaseOutput(id);
    } else {
        await desktopHost.releaseOutput(id);
    }
}

export function attachFolderInput(input: unknown, listener: unknown): FileSource {
    const inputElement = expectElement(input, HTMLInputElement, "input");
    const dotNetListener = expectDotNetObject(listener, "listener");
    // The desktop app scans folders natively, from the folder dialog.
    return desktopHost === undefined ? folders.attachFolderInput(inputElement, dotNetListener) : { dispose: () => undefined };
}

/** @returns The scanned folder, or null when the user cancelled or the folder input reports it instead. */
export function pickFolder(input: unknown): Promise<ScannedFolder | null> {
    const inputElement = expectElement(input, HTMLInputElement, "input");
    return desktopHost === undefined ? folders.pickFolder(inputElement) : desktopHost.openFolder();
}

export function fileState(fileId: unknown): Promise<FileState | null> {
    const id = expectString(fileId, "fileId");
    return desktopHost === undefined ? files.fileState(id) : desktopHost.fileState(id);
}

/** @returns Where exports will go, or null when the user cancelled. */
export function pickDestination(): Promise<SaveDestination | null> {
    return desktopHost === undefined ? folders.pickDestination() : desktopHost.pickDestination();
}

export async function saveOutputTo(outputId: unknown, relativePath: unknown): Promise<void> {
    const id = expectString(outputId, "outputId");
    const path = expectString(relativePath, "relativePath");
    if (desktopHost === undefined) {
        await folders.saveTo(runner.getOutput(id), path);
    } else {
        await desktopHost.saveOutputTo(id, path);
    }
}

/** Plays the preview from one point to another, so the user can check a cut point in motion. */
export async function playPreview(video: unknown, fromMilliseconds: unknown, toMilliseconds: unknown): Promise<void> {
    const videoElement = expectElement(video, HTMLVideoElement, "video");
    const from = expectNumber(fromMilliseconds, "fromMilliseconds") / 1000;
    const to = expectNumber(toMilliseconds, "toMilliseconds") / 1000;
    const stopAtEnd = (): void => {
        if (videoElement.currentTime >= to) {
            videoElement.pause();
            videoElement.removeEventListener("timeupdate", stopAtEnd);
        }
    };
    videoElement.removeEventListener("timeupdate", stopAtEnd);
    videoElement.currentTime = from;
    videoElement.addEventListener("timeupdate", stopAtEnd);
    videoElement.addEventListener("pause", () => {
        videoElement.removeEventListener("timeupdate", stopAtEnd);
    }, { once: true });
    await videoElement.play();
}
