export interface DotNetObject {
    invokeMethodAsync(methodIdentifier: string, ...args: unknown[]): Promise<unknown>;
}

export type FfmpegTool = "Ffmpeg" | "Ffprobe";

export type JobArgumentKind = "Literal" | "Input" | "TextOutput" | "FileOutput";

export interface JobArgument {
    readonly kind: JobArgumentKind;
    readonly value: string;
}

export interface FfmpegJob {
    readonly tool: FfmpegTool;
    readonly arguments: readonly JobArgument[];
    /** Whether the result's log keeps every line, for jobs whose findings only appear there. */
    readonly keepsFullLog: boolean;
}

export interface OpenedFile {
    readonly id: string;
    readonly name: string;
    readonly size: number;
    readonly contentType: string;
}

export interface JobOutputFile {
    readonly name: string;
    readonly id: string;
    readonly bytes: number;
}

export interface JobResult {
    readonly exitCode: number;
    readonly textOutputs: Readonly<Record<string, string>>;
    readonly files: readonly JobOutputFile[];
    readonly log: string;
}

export type JobOutcome =
    | { readonly status: "completed"; readonly result: JobResult }
    | { readonly status: "cancelled" };

/** The ffmpeg.wasm core in a browser, or native FFmpeg in the desktop app. */
export type FfmpegCore = "core" | "core-mt" | "native";

export interface RuntimeInfo {
    readonly crossOriginIsolated: boolean;
    readonly core: FfmpegCore;
    readonly agentTransport: "webmcp" | "desktop" | "none";
}

const tools: readonly string[] = ["Ffmpeg", "Ffprobe"] satisfies FfmpegTool[];
const argumentKinds: readonly string[] = ["Literal", "Input", "TextOutput", "FileOutput"] satisfies JobArgumentKind[];

export function isRecord(value: unknown): value is Record<string, unknown> {
    return typeof value === "object" && value !== null;
}

export function expectString(value: unknown, name: string): string {
    if (typeof value !== "string" || value.length === 0) {
        throw new TypeError(`${name} must be a non-empty string.`);
    }
    return value;
}

export function expectBoolean(value: unknown, name: string): boolean {
    if (typeof value !== "boolean") {
        throw new TypeError(`${name} must be a boolean.`);
    }
    return value;
}

export function expectNumber(value: unknown, name: string): number {
    if (typeof value !== "number" || !Number.isFinite(value)) {
        throw new TypeError(`${name} must be a finite number.`);
    }
    return value;
}

export function expectElement<T extends Element>(value: unknown, type: abstract new () => T, name: string): T {
    if (!(value instanceof type)) {
        throw new TypeError(`${name} must be a ${type.name}.`);
    }
    return value;
}

export function expectDotNetObject(value: unknown, name: string): DotNetObject {
    if (!isRecord(value) || typeof value.invokeMethodAsync !== "function") {
        throw new TypeError(`${name} must be a .NET object reference.`);
    }
    return value as unknown as DotNetObject;
}

export function parseJob(value: unknown): FfmpegJob {
    if (!isRecord(value) || typeof value.tool !== "string" || !tools.includes(value.tool) ||
        !Array.isArray(value.arguments)) {
        throw new TypeError("The job must have a tool and an argument list.");
    }

    const parsedArguments = value.arguments.map((argument: unknown): JobArgument => {
        if (!isRecord(argument) || typeof argument.kind !== "string" || !argumentKinds.includes(argument.kind) ||
            typeof argument.value !== "string") {
            throw new TypeError("Each job argument must have a kind and a value.");
        }
        const kind = argument.kind as JobArgumentKind;
        if (kind !== "Literal" && kind !== "Input" && !/^[\w.-]+$/.test(argument.value)) {
            throw new TypeError("Job output names may only use letters, digits, dots, dashes, and underscores.");
        }
        return { kind, value: argument.value };
    });

    if (parsedArguments.filter(argument => argument.kind === "Input").length !== 1) {
        throw new TypeError("A job takes exactly one input.");
    }

    return { tool: value.tool as FfmpegTool, arguments: parsedArguments, keepsFullLog: value.keepsFullLog === true };
}
