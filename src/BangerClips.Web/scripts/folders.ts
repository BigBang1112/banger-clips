import { registerFile, saveBlob } from "./files";
import type { DotNetObject } from "./interop";

const videoExtensions = [".mp4", ".m4v", ".mov", ".mkv", ".webm"];

export interface ScannedFile {
    readonly id: string;
    readonly relativePath: string;
    readonly size: number;
    readonly lastModified: number;
}

export interface ScannedFolder {
    readonly root: string;
    readonly files: ScannedFile[];
    readonly problems: string[];
}

export type SaveDestination = { readonly kind: "folder"; readonly name: string } | { readonly kind: "downloads" };

interface DirectoryPickerOptions {
    readonly id?: string;
    readonly mode?: "read" | "readwrite";
}

type DirectoryPicker = (options?: DirectoryPickerOptions) => Promise<FileSystemDirectoryHandle>;

let destination: FileSystemDirectoryHandle | undefined;

// Chromium browsers offer the directory picker; elsewhere a folder comes from a webkitdirectory input and exports
// become downloads.
function directoryPicker(): DirectoryPicker | undefined {
    const picker = (globalThis as { showDirectoryPicker?: DirectoryPicker }).showDirectoryPicker;
    return typeof picker === "function" ? picker.bind(globalThis) : undefined;
}

function isVideoName(name: string): boolean {
    const lower = name.toLowerCase();
    return !lower.startsWith(".") && videoExtensions.some(extension => lower.endsWith(extension));
}

function isAbort(reason: unknown): boolean {
    return reason instanceof DOMException && reason.name === "AbortError";
}

function byPath(first: ScannedFile, second: ScannedFile): number {
    return first.relativePath.localeCompare(second.relativePath, undefined, { numeric: true });
}

export function attachFolderInput(input: HTMLInputElement, listener: DotNetObject): { dispose(): void } {
    const onChange = (): void => {
        const folders = new Map<string, ScannedFolder>();
        for (const file of Array.from(input.files ?? [])) {
            const relativePath = file.webkitRelativePath || file.name;
            const segments = relativePath.split("/");
            if (!isVideoName(file.name) || segments.some(segment => segment.startsWith("."))) {
                continue;
            }
            const root = segments[0] ?? relativePath;
            const folder = folders.get(root) ?? { root, files: [], problems: [] };
            folders.set(root, folder);
            folder.files.push({ id: registerFile(file), relativePath, size: file.size, lastModified: file.lastModified });
        }
        input.value = "";
        for (const folder of folders.values()) {
            folder.files.sort(byPath);
            void listener.invokeMethodAsync("OnFolderScanned", folder);
        }
    };
    input.addEventListener("change", onChange);
    return {
        dispose: () => {
            input.removeEventListener("change", onChange);
        },
    };
}

/** @returns The scanned folder, or null when the input is used instead or the user cancelled. */
export async function pickFolder(input: HTMLInputElement): Promise<ScannedFolder | null> {
    const picker = directoryPicker();
    if (picker === undefined) {
        input.click();
        return null;
    }

    let root: FileSystemDirectoryHandle;
    try {
        root = await picker({ id: "bangerclips-source", mode: "read" });
    } catch (reason: unknown) {
        if (isAbort(reason)) {
            return null;
        }
        throw reason;
    }
    return scan(root);
}

async function scan(root: FileSystemDirectoryHandle): Promise<ScannedFolder> {
    const folder: ScannedFolder = { root: root.name, files: [], problems: [] };
    const walk = async (directory: FileSystemDirectoryHandle, path: string): Promise<void> => {
        try {
            for await (const entry of directory.values()) {
                if (entry.name.startsWith(".")) {
                    continue;
                }
                const entryPath = `${path}/${entry.name}`;
                if (entry instanceof FileSystemDirectoryHandle) {
                    await walk(entry, entryPath);
                } else if (entry instanceof FileSystemFileHandle && isVideoName(entry.name)) {
                    try {
                        const file = await entry.getFile();
                        folder.files.push({
                            id: registerFile(file, entry),
                            relativePath: entryPath,
                            size: file.size,
                            lastModified: file.lastModified,
                        });
                    } catch {
                        folder.problems.push(`${entryPath} could not be read.`);
                    }
                }
            }
        } catch {
            folder.problems.push(`The folder ${path} could not be read.`);
        }
    };
    await walk(root, root.name);
    folder.files.sort(byPath);
    return folder;
}

/** @returns Where exports will go, or null when the user cancelled the folder picker. */
export async function pickDestination(): Promise<SaveDestination | null> {
    const picker = directoryPicker();
    if (picker === undefined) {
        destination = undefined;
        return { kind: "downloads" };
    }
    try {
        destination = await picker({ id: "bangerclips-destination", mode: "readwrite" });
    } catch (reason: unknown) {
        if (isAbort(reason)) {
            return null;
        }
        throw reason;
    }
    return { kind: "folder", name: destination.name };
}

function pathSegments(relativePath: string): string[] {
    const segments = relativePath.split("/");
    if (segments.some(segment => segment === "" || segment === "." || segment === ".." || segment.includes("\\"))) {
        throw new TypeError(`${relativePath} is not a relative path.`);
    }
    return segments;
}

/**
 * Saves an export under the destination, creating its folders. An existing file is never replaced; without a
 * destination folder the export becomes a download named after its whole path, so names from different folders differ.
 */
export async function saveTo(blob: Blob, relativePath: string): Promise<void> {
    const segments = pathSegments(relativePath);
    if (destination === undefined) {
        saveBlob(blob, segments.join(" - "));
        return;
    }

    let directory = destination;
    for (const segment of segments.slice(0, -1)) {
        directory = await directory.getDirectoryHandle(segment, { create: true });
    }
    const name = segments[segments.length - 1] ?? relativePath;
    if (await exists(directory, name)) {
        throw new Error(`${relativePath} already exists in the destination. BangerClips never replaces files.`);
    }
    const handle = await directory.getFileHandle(name, { create: true });
    const writable = await handle.createWritable();
    try {
        await writable.write(blob);
    } finally {
        await writable.close();
    }
}

async function exists(directory: FileSystemDirectoryHandle, name: string): Promise<boolean> {
    try {
        await directory.getFileHandle(name);
        return true;
    } catch (reason: unknown) {
        if (reason instanceof DOMException && reason.name === "NotFoundError") {
            return false;
        }
        // A folder of the same name counts as taken too.
        if (reason instanceof DOMException && reason.name === "TypeMismatchError") {
            return true;
        }
        throw reason;
    }
}
