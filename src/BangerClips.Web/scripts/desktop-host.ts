import { isRecord } from "./interop";
import type { FfmpegJob, JobOutcome, OpenedFile } from "./interop";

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
