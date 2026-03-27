// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using System.Text;

namespace Microsoft.McpGateway.Service.Tests
{
    [TestClass]
    public class McpAuditMiddlewareTests
    {
        private readonly Mock<ILogger<McpAuditMiddleware>> _loggerMock;
        private bool _nextWasCalled;
        private readonly RequestDelegate _next;

        public McpAuditMiddlewareTests()
        {
            _loggerMock = new Mock<ILogger<McpAuditMiddleware>>();
            _next = _ => { _nextWasCalled = true; return Task.CompletedTask; };
        }

        [TestMethod]
        public async Task InvokeAsync_NonPostRequest_DoesNotLog()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var context = CreateContext("GET", "/adapters/my-adapter/mcp", "{}");

            await middleware.InvokeAsync(context);

            _nextWasCalled.Should().BeTrue();
            VerifyNoAuditLog();
        }

        [TestMethod]
        public async Task InvokeAsync_NonMcpPath_DoesNotLog()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var context = CreateContext("POST", "/adapters/my-adapter/status",
                """{"jsonrpc":"2.0","method":"tools/call","params":{"name":"search","arguments":{}}}""");

            await middleware.InvokeAsync(context);

            _nextWasCalled.Should().BeTrue();
            VerifyNoAuditLog();
        }

        [TestMethod]
        public async Task InvokeAsync_ToolsCall_LogsAuditEntry()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var body = """{"jsonrpc":"2.0","method":"tools/call","params":{"name":"search_banks","arguments":{"query":"test"}}}""";
            var context = CreateContext("POST", "/adapters/fdic/mcp", body);

            await middleware.InvokeAsync(context);

            _nextWasCalled.Should().BeTrue();
            VerifyAuditLogged();
        }

        [TestMethod]
        public async Task InvokeAsync_PromptsGet_LogsAuditEntry()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var body = """{"jsonrpc":"2.0","method":"prompts/get","params":{"name":"summarize","arguments":{}}}""";
            var context = CreateContext("POST", "/adapters/fdic/mcp", body);

            await middleware.InvokeAsync(context);

            VerifyAuditLogged();
        }

        [TestMethod]
        public async Task InvokeAsync_SamplingCreateMessage_LogsAuditEntry()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var body = """{"jsonrpc":"2.0","method":"sampling/createMessage","params":{"messages":[{"role":"user","content":{"type":"text","text":"hello"}}]}}""";
            var context = CreateContext("POST", "/mcp", body);

            await middleware.InvokeAsync(context);

            VerifyAuditLogged();
        }

        [TestMethod]
        public async Task InvokeAsync_ToolsList_DoesNotLog()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var body = """{"jsonrpc":"2.0","method":"tools/list","params":{}}""";
            var context = CreateContext("POST", "/adapters/fdic/mcp", body);

            await middleware.InvokeAsync(context);

            _nextWasCalled.Should().BeTrue();
            VerifyNoAuditLog();
        }

        [TestMethod]
        public async Task InvokeAsync_InvalidJson_StillCallsNext()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var context = CreateContext("POST", "/adapters/fdic/mcp", "not-json");

            await middleware.InvokeAsync(context);

            _nextWasCalled.Should().BeTrue();
            VerifyNoAuditLog();
        }

        [TestMethod]
        public async Task InvokeAsync_SseMessageEndpoint_LogsAuditEntry()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var body = """{"jsonrpc":"2.0","method":"tools/call","params":{"name":"lookup","arguments":{}}}""";
            var context = CreateContext("POST", "/adapters/fdic/message", body);

            await middleware.InvokeAsync(context);

            VerifyAuditLogged();
        }

        [TestMethod]
        public async Task InvokeAsync_ResetsBodyPositionBeforeNext()
        {
            var middleware = new McpAuditMiddleware(_next, _loggerMock.Object);
            var body = """{"jsonrpc":"2.0","method":"tools/call","params":{"name":"search","arguments":{}}}""";
            var context = CreateContext("POST", "/adapters/fdic/mcp", body);

            long bodyPositionOnNext = -1;
            RequestDelegate capturingNext = ctx =>
            {
                bodyPositionOnNext = ctx.Request.Body.Position;
                return Task.CompletedTask;
            };
            var middlewareWithCapture = new McpAuditMiddleware(capturingNext, _loggerMock.Object);

            await middlewareWithCapture.InvokeAsync(context);

            bodyPositionOnNext.Should().Be(0);
        }

        private static HttpContext CreateContext(string method, string path, string body)
        {
            var context = new DefaultHttpContext();
            context.Request.Method = method;
            context.Request.Path = path;
            context.Request.ContentType = "application/json";

            var bytes = Encoding.UTF8.GetBytes(body);
            context.Request.Body = new MemoryStream(bytes);
            context.Request.ContentLength = bytes.Length;

            return context;
        }

        private void VerifyAuditLogged()
        {
            _loggerMock.Verify(
                x => x.Log(
                    LogLevel.Information,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("MCP Audit")),
                    null,
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }

        private void VerifyNoAuditLog()
        {
            _loggerMock.Verify(
                x => x.Log(
                    LogLevel.Information,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("MCP Audit")),
                    null,
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Never);
        }
    }
}
