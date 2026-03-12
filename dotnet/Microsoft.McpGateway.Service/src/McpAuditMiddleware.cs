// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.McpGateway.Management.Extensions;
using System.Text.Json;

namespace Microsoft.McpGateway.Service
{
    /// <summary>
    /// Middleware that audits inbound MCP JSON-RPC messages (tools/call, prompts/get,
    /// sampling/createMessage) before they are proxied to backend MCP servers.
    /// Logs adapter name, authenticated user, JSON-RPC method, and request parameters
    /// to enable detection of malicious or unexpected prompt content.
    /// </summary>
    public class McpAuditMiddleware(RequestDelegate next, ILogger<McpAuditMiddleware> logger)
    {
        private static readonly HashSet<string> AuditedMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            "tools/call",
            "prompts/get",
            "sampling/createMessage"
        };

        public async Task InvokeAsync(HttpContext context)
        {
            if (IsMcpPostRequest(context))
            {
                context.Request.EnableBuffering();
                await AuditRequestAsync(context).ConfigureAwait(false);
                context.Request.Body.Position = 0;
            }

            await next(context).ConfigureAwait(false);
        }

        private static bool IsMcpPostRequest(HttpContext context)
        {
            if (!HttpMethods.IsPost(context.Request.Method))
                return false;

            var path = context.Request.Path.Value ?? string.Empty;
            return path.EndsWith("/mcp", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith("/message", StringComparison.OrdinalIgnoreCase);
        }

        private async Task AuditRequestAsync(HttpContext context)
        {
            try
            {
                using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
                var body = await reader.ReadToEndAsync().ConfigureAwait(false);

                logger.LogDebug("MCP Audit probe | Path: {Path} | BodyLength: {Length}", context.Request.Path, body.Length);

                if (string.IsNullOrWhiteSpace(body))
                    return;

                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;

                if (!root.TryGetProperty("method", out var methodElement))
                    return;

                var method = methodElement.GetString();

                logger.LogDebug("MCP Audit probe | JsonRpc method: {Method}", method?.Sanitize());

                if (method == null || !AuditedMethods.Contains(method))
                    return;

                var adapterName = GetAdapterName(context);
                var userId = context.User?.GetUserId() ?? context.User?.Identity?.Name ?? "anonymous";
                var paramsJson = root.TryGetProperty("params", out var p) ? p.GetRawText() : "{}";

                logger.LogInformation(
                    "MCP Audit | Adapter: {Adapter} | User: {UserId} | Method: {Method} | Params: {Params}",
                    adapterName?.Sanitize(),
                    userId?.Sanitize(),
                    method?.Sanitize(),
                    paramsJson?.Sanitize());
            }
            catch (JsonException)
            {
                // Not valid JSON (e.g. SSE ping frame), skip auditing
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "MCP Audit probe failed unexpectedly for path {Path}", context.Request.Path);
            }
        }

        private static string? GetAdapterName(HttpContext context)
        {
            var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments?.Length >= 2 && string.Equals(segments[0], "adapters", StringComparison.OrdinalIgnoreCase))
                return segments[1];
            return null;
        }
    }
}
