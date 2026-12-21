import type { AgentToolCall } from "./agents";
import type { FileState } from "./files";
import type { SaveDestination, ScannedFile, ScannedFolder } from "./folders";
import { isRecord } from "./interop";
import type { FfmpegJob, JobOutcome, OpenedFile } from "./interop";

function readFileState(value: unknown): FileState {
    if (!isRecord(value) || typeof value.size !== "number" || typeof value.lastModified !== "number") {
        throw new TypeError("The desktop host returned an invalid file state.");
    }
    return { size: value.size, lastModified: value.lastModified };
}

function readScannedFile(value: unknown): ScannedFile {
    if (!isRecord(value) || typeof value.id !== "string" || typeof value.relativePath !== "string") {
        throw new TypeError("The desktop host returned an invalid file.");
    }
    return { id: value.id, relativePath: value.relativePath, ...readFileState(value) };
}

interface PhotinoExternal {
    sendMessage(message: string): void;
    receiveMessage(callback: (message: string) => void): void;
}

interface PendingRequest {
    readonly resolve: (result: unknown) => void;
    readonly reject: (error: Error) => void;
    readonly onProgress: ((outputMicroseconds: number) => void) | undefined;
}

/** The PhotinoX host of the desktop app, which runs native FFmpeg and owns file access there. */
export class DesktopHost {
    readonly #external: PhotinoExternal;
    readonly #pending = new Map<number, PendingRequest>();
    #nextId = 1;
    #agentHandler: AgentToolCall | undefined;
    #updateListener: ((status: unknown) => void) | undefined;

    constructor(external: PhotinoExternal) {
        this.#external = external;
        external.receiveMessage(message => {
            this.#receive(message);
        });
    }

    #request(type: string, payload: unknown, onProgress?: (outputMicroseconds: number) => void): Promise<unknown> {
        const id = this.#nextId++;
        return new Promise((resolve, reject) => {
            this.#pending.set(id, { resolve, reject, onProgress });
            this.#external.sendMessage(JSON.stringify({ id, type, payload }));
        });
    }

    #receive(text: string): void {
        let message: unknown;
        try {
            message = JSON.parse(text);
        } catch {
            return;
        }
        if (!isRecord(message) || typeof message.id !== "number") {
            return;
        }

        if (message.kind === "updateStatus") {
            this.#updateListener?.(message.result);
            return;
        }

        if (message.kind === "agentCall") {
            void this.#answerAgent(message.id, message.tool, message.arguments);
            return;
        }

        const pending = this.#pending.get(message.id);
        if (pending === undefined) {
            return;
        }

        if (message.kind === "progress") {
            if (typeof message.outputMicroseconds === "number") {
                pending.onProgress?.(message.outputMicroseconds);
            }
        } else if (message.kind === "response") {
            this.#pending.delete(message.id);
            if (message.ok === true) {
                pending.resolve(message.result);
            } else {
                pending.reject(new Error(typeof message.error === "string" ? message.error : "The desktop host failed."));
            }
        }
    }

    // Calls come from the MCP companion through the host, which waits for this answer to each one.
    async #answerAgent(callId: number, tool: unknown, input: unknown): Promise<void> {
        let result: { isError: boolean; text: string };
        if (typeof tool !== "string") {
            result = { isError: true, text: "The tool call has no tool name." };
        } else if (this.#agentHandler === undefined) {
            result = { isError: true, text: "Agent access is off in BangerClips." };
        } else {
            try {
                result = await this.#agentHandler(tool, input);
            } catch (reason: unknown) {
                result = { isError: true, text: reason instanceof Error ? reason.message : String(reason) };
            }
        }
        await this.#request("agentResult", { callId, ...result });
    }

    setAgentHandler(handler: AgentToolCall | undefined): void {
        this.#agentHandler = handler;
    }

    async setAgentAccess(enabled: boolean): Promise<void> {
        await this.#request("setAgentAccess", { enabled });
    }

    /** Hears every change to the update status; the editor reads the status with its generated serializer. */
    watchUpdates(listener: ((status: unknown) => void) | undefined): void {
        this.#updateListener = listener;
    }

    getUpdateStatus(): Promise<unknown> {
        return this.#request("getUpdateStatus", {});
    }

    checkForUpdates(): Promise<unknown> {
        return this.#request("checkForUpdates", {});
    }

    setUpdateChecks(enabled: boolean): Promise<unknown> {
        return this.#request("setUpdateChecks", { enabled });
    }

    async restartToUpdate(): Promise<void> {
        await this.#request("restartToUpdate", {});
    }

    async openFile(): Promise<OpenedFile | null> {
        const result = await this.#request("openFile", {});
        if (result === null) {
            return null;
        }
        if (!isRecord(result) || typeof result.id !== "string" || typeof result.name !== "string" ||
            typeof result.size !== "number" || typeof result.contentType !== "string") {
            throw new TypeError("The desktop host returned an invalid file.");
        }
        return { id: result.id, name: result.name, size: result.size, contentType: result.contentType };
    }

    async releaseFile(fileId: string): Promise<void> {
        await this.#request("releaseFile", { id: fileId });
    }

    async runJob(job: FfmpegJob, inputFileId: string, onProgress: (outputMicroseconds: number) => void): Promise<JobOutcome> {
        const outcome = await this.#request("runJob", { job, inputFileId }, onProgress);
        if (isRecord(outcome) && outcome.status === "cancelled") {
            return { status: "cancelled" };
        }
        if (!isRecord(outcome) || outcome.status !== "completed" || !isRecord(outcome.result) ||
            typeof outcome.result.exitCode !== "number") {
            throw new TypeError("The desktop host returned an invalid job outcome.");
        }
        // The editor reads the rest of the result with its generated serializer, which checks it again.
        return { status: "completed", result: outcome.result as unknown as Extract<JobOutcome, { status: "completed" }>["result"] };
    }

    async cancelJob(): Promise<void> {
        await this.#request("cancelJob", {});
    }

    async saveOutput(outputId: string, fileName: string): Promise<boolean> {
        const result = await this.#request("saveOutput", { id: outputId, fileName });
        return isRecord(result) && result.saved === true;
    }

    async releaseOutput(outputId: string): Promise<void> {
        await this.#request("releaseOutput", { id: outputId });
    }

    async openFolder(): Promise<ScannedFolder | null> {
        const result = await this.#request("openFolder", {});
        if (result === null) {
            return null;
        }
        if (!isRecord(result) || typeof result.root !== "string" || !Array.isArray(result.files) ||
            !Array.isArray(result.problems) || !result.problems.every(problem => typeof problem === "string")) {
            throw new TypeError("The desktop host returned an invalid folder.");
        }
        return { root: result.root, files: result.files.map(readScannedFile), problems: result.problems };
    }

    async fileState(fileId: string): Promise<FileState | null> {
        const result = await this.#request("fileState", { id: fileId });
        return result === null ? null : readFileState(result);
    }

    async pickDestination(): Promise<SaveDestination | null> {
        const result = await this.#request("pickDestination", {});
        if (result === null) {
            return null;
        }
        if (!isRecord(result) || typeof result.name !== "string") {
            throw new TypeError("The desktop host returned an invalid destination.");
        }
        return { kind: "folder", name: result.name };
    }

    async saveOutputTo(outputId: string, relativePath: string): Promise<void> {
        await this.#request("saveOutputTo", { id: outputId, relativePath });
    }
}

function findExternal(): PhotinoExternal | undefined {
    // Browsers also have window.external, but only PhotinoX adds these two functions to it.
    const external: unknown = (globalThis as { external?: unknown }).external;
    return isRecord(external) && typeof external.sendMessage === "function" && typeof external.receiveMessage === "function"
        ? external as unknown as PhotinoExternal
        : undefined;
}

const external = findExternal();

export const desktopHost: DesktopHost | undefined = external === undefined ? undefined : new DesktopHost(external);
