import type { DotNetObject, OpenedFile } from "./interop";

const openedFiles = new Map<string, File>();
const previewUrls = new WeakMap<HTMLVideoElement, string>();

export function getFile(id: string): File {
    const file = openedFiles.get(id);
    if (file === undefined) {
        throw new Error("The file is no longer open.");
    }
    return file;
}

export function releaseFile(id: string): void {
    openedFiles.delete(id);
}

function open(file: File): OpenedFile {
    const id = crypto.randomUUID();
    openedFiles.set(id, file);
    return { id, name: file.name, size: file.size, contentType: file.type };
}

export interface FileSource {
    dispose(): void;
}

export function attachFileSource(input: HTMLInputElement, dropZone: HTMLElement, listener: DotNetObject): FileSource {
    const report = (files: FileList | null | undefined): void => {
        const file = files?.[0];
        if (file !== undefined) {
            void listener.invokeMethodAsync("OnFileOpened", open(file));
        }
    };

    const onChange = (): void => {
        report(input.files);
        input.value = "";
    };
    const onDragOver = (event: DragEvent): void => {
        if (event.dataTransfer?.types.includes("Files") === true) {
            event.preventDefault();
            event.dataTransfer.dropEffect = "copy";
            dropZone.classList.add("drop-target");
        }
    };
    const onDragLeave = (): void => {
        dropZone.classList.remove("drop-target");
    };
    const onDrop = (event: DragEvent): void => {
        event.preventDefault();
        dropZone.classList.remove("drop-target");
        report(event.dataTransfer?.files);
    };

    input.addEventListener("change", onChange);
    dropZone.addEventListener("dragover", onDragOver);
    dropZone.addEventListener("dragleave", onDragLeave);
    dropZone.addEventListener("drop", onDrop);

    return {
        dispose: () => {
            input.removeEventListener("change", onChange);
            dropZone.removeEventListener("dragover", onDragOver);
            dropZone.removeEventListener("dragleave", onDragLeave);
            dropZone.removeEventListener("drop", onDrop);
        },
    };
}

export function showPreview(video: HTMLVideoElement, fileId: string): void {
    clearPreview(video);
    const url = URL.createObjectURL(getFile(fileId));
    previewUrls.set(video, url);
    video.src = url;
}

/** Previews a file the desktop host serves, which is not a browser file and needs no object URL. */
export function showHostedPreview(video: HTMLVideoElement, url: string): void {
    clearPreview(video);
    video.src = url;
}

export function clearPreview(video: HTMLVideoElement): void {
    const url = previewUrls.get(video);
    if (url !== undefined) {
        URL.revokeObjectURL(url);
        previewUrls.delete(video);
    }
    if (video.hasAttribute("src")) {
        video.removeAttribute("src");
        video.load();
    }
}

export function saveBlob(blob: Blob, fileName: string): void {
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    link.hidden = true;
    document.body.append(link);
    link.click();
    link.remove();
    // Revoking at once can cancel the download in some browsers before it starts reading the blob.
    setTimeout(() => {
        URL.revokeObjectURL(url);
    }, 60_000);
}
