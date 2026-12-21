import { desktopHost } from "./desktop-host";
import { isRecord } from "./interop";
import type { DotNetObject } from "./interop";

export type AgentTransport = "webmcp" | "desktop" | "none";

interface AgentTool {
    readonly name: string;
    readonly title: string;
    readonly description: string;
    readonly inputSchema: object;
    readonly readOnly: boolean;
}

export interface AgentToolResult {
    readonly isError: boolean;
    readonly text: string;
}

export type AgentToolCall = (name: string, input: unknown) => Promise<AgentToolResult>;

interface ModelContextTool {
    readonly name: string;
    readonly title: string;
    readonly description: string;
    readonly inputSchema: object;
    readonly annotations: { readonly readOnlyHint: boolean };
    readonly execute: (input: unknown) => Promise<string>;
}

interface ModelContext {
    registerTool(tool: ModelContextTool, options: { readonly signal: AbortSignal }): Promise<void>;
}

let registration: AbortController | undefined;

// WebMCP puts the registry on the document; it is still behind an origin trial, so most browsers lack it.
function modelContext(): ModelContext | undefined {
    const context: unknown = (document as { modelContext?: unknown }).modelContext;
    return isRecord(context) && typeof context.registerTool === "function" ? context as unknown as ModelContext : undefined;
}

export function agentTransport(): AgentTransport {
    if (desktopHost !== undefined) {
        return "desktop";
    }
    return modelContext() === undefined ? "none" : "webmcp";
}

function parseTools(json: string): AgentTool[] {
    const value: unknown = JSON.parse(json);
    if (!Array.isArray(value) || !value.every(tool => isRecord(tool) && typeof tool.name === "string" &&
        typeof tool.title === "string" && typeof tool.description === "string" && isRecord(tool.inputSchema) &&
        typeof tool.readOnly === "boolean")) {
        throw new TypeError("The agent tools must be a list of named tools with input schemas.");
    }
    return value as AgentTool[];
}

function parseResult(json: string): AgentToolResult {
    const value: unknown = JSON.parse(json);
    if (!isRecord(value) || typeof value.isError !== "boolean" || typeof value.text !== "string") {
        throw new TypeError("The editor returned an invalid tool result.");
    }
    return { isError: value.isError, text: value.text };
}

/** Offers the tools to agents: through WebMCP in a browser, or to the MCP companion through the desktop host. */
export async function enableAgentTools(toolsJson: string, handler: DotNetObject): Promise<void> {
    disableWebMcpTools();
    const call: AgentToolCall = async (name, input) => {
        const result = await handler.invokeMethodAsync("CallToolAsync", name, JSON.stringify(input ?? {}));
        if (typeof result !== "string") {
            throw new TypeError("The editor returned an invalid tool result.");
        }
        return parseResult(result);
    };

    if (desktopHost !== undefined) {
        desktopHost.setAgentHandler(call);
        await desktopHost.setAgentAccess(true);
        return;
    }

    const context = modelContext();
    if (context === undefined) {
        throw new Error("This browser doesn't offer WebMCP.");
    }

    const controller = new AbortController();
    registration = controller;
    try {
        for (const tool of parseTools(toolsJson)) {
            await context.registerTool({
                name: tool.name,
                title: tool.title,
                description: tool.description,
                inputSchema: tool.inputSchema,
                annotations: { readOnlyHint: tool.readOnly },
                // A thrown error reaches the agent only as a generic failure, so refusals come back as results
                // that say why, as MCP tool errors do.
                execute: async input => {
                    const result = await call(tool.name, input);
                    return result.isError ? JSON.stringify({ error: result.text }) : result.text;
                },
            }, { signal: controller.signal });
        }
    } catch (reason: unknown) {
        disableWebMcpTools();
        throw reason;
    }
}

function disableWebMcpTools(): void {
    // Aborting the signal unregisters every tool registered with it.
    registration?.abort();
    registration = undefined;
}

export async function disableAgentTools(): Promise<void> {
    disableWebMcpTools();
    if (desktopHost !== undefined) {
        desktopHost.setAgentHandler(undefined);
        await desktopHost.setAgentAccess(false);
    }
}
