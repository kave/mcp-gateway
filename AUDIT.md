# Audit User Prompts

## Can I see the original user prompt?

Not directly — and it's a fundamental architectural boundary.

The MCP gateway only sits between the AI client and the MCP server. The user's natural language prompt (e.g. *"what is 5 plus 3?"*) lives entirely inside the AI client's conversation context and is **never sent over the MCP protocol**.

```mermaid
flowchart LR
    A([User Prompt]) --> B[AI Client / LLM]
    B -->|"tools/call {name, arguments}"| C["MCP Gateway Audit Middleware"]
    C -->|forwarded request| D[MCP Server]
```

## What you CAN capture through the gateway

| Layer | What you see | Status |
|---|---|---|
| `tools/call` params | What the LLM decided to pass to the tool — a close proxy for intent | Logged ✓ |
| `prompts/get` params | Which prompt template was requested and with what arguments | Logged ✓ |
| `sampling/createMessage` | The actual LLM messages array including the user turn and context | Logged ✓ |

**`sampling/createMessage` is your best bet.** If the MCP server uses server-initiated sampling (asking the host LLM to generate something), the full message history including the original prompt is in `params.messages`. The audit middleware already captures it.

## To see the true user prompt

You'd need to instrument at the **AI client layer** (e.g. VS Code extension, Claude Desktop, your own app) — not the MCP gateway. The gateway can only see what crosses the MCP protocol boundary.

## Prompt injection detection

For prompt injection detection specifically, the `tools/call` arguments are the right signal — that's where injected content would appear as manipulated tool arguments.
