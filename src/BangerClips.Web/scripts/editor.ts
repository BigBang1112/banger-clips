import * as files from "./files";
import type { FileSource } from "./files";
import * as runner from "./ffmpeg-runner";
import { expectDotNetObject, expectElement, expectNumber, expectString, parseJob } from "./interop";
import type { JobOutcome, RuntimeInfo } from "./interop";

export function attachFileSource(input: unknown, dropZone: unknown, listener: unknown): FileSource {
    return files.attachFileSource(
        expectElement(input, HTMLInputElement, "input"),
        expectElement(dropZone, HTMLElement, "dropZone"),
        expectDotNetObject(listener, "listener"));
}

export function openFilePicker(input: unknown): void {
    expectElement(input, HTMLInputElement, "input").click();
}

export function releaseFile(fileId: unknown): void {
    files.releaseFile(expectString(fileId, "fileId"));
}

export function showPreview(video: unknown, fileId: unknown): void {
    files.showPreview(expectElement(video, HTMLVideoElement, "video"), expectString(fileId, "fileId"));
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

export function describeRuntime(): RuntimeInfo {
    return runner.describeRuntime();
}

export function runJob(job: unknown, inputFileId: unknown, progress: unknown): Promise<JobOutcome> {
    return runner.runJob(parseJob(job), expectString(inputFileId, "inputFileId"), expectDotNetObject(progress, "progress"));
}

export function cancelJob(): void {
    runner.cancelJob();
}

export function saveOutput(outputId: unknown, fileName: unknown): void {
    runner.saveOutput(expectString(outputId, "outputId"), expectString(fileName, "fileName"));
}

export function releaseOutput(outputId: unknown): void {
    runner.releaseOutput(expectString(outputId, "outputId"));
}
