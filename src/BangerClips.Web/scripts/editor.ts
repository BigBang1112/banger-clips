import { desktopHost } from "./desktop-host";
import * as files from "./files";
import type { FileSource } from "./files";
import * as runner from "./ffmpeg-runner";
import { expectDotNetObject, expectElement, expectNumber, expectString, parseJob } from "./interop";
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

export function showPreview(video: unknown, fileId: unknown): void {
    const videoElement = expectElement(video, HTMLVideoElement, "video");
    const id = expectString(fileId, "fileId");
    if (desktopHost === undefined) {
        files.showPreview(videoElement, id);
    } else {
        files.showHostedPreview(videoElement, new URL(`bridge/files/${encodeURIComponent(id)}`, document.baseURI).href);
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
    return desktopHost === undefined
        ? runner.describeRuntime()
        : { crossOriginIsolated: globalThis.crossOriginIsolated, core: "native" };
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
