using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public sealed class PortableInvocationTests
{
    [Fact]
    public async Task StandardMeaiStatefulLoopNeedsNameBridge()
    {
        using var endpoint = new Endpoint();
        using var http = new HttpClient(endpoint) { BaseAddress = new Uri("https://example.invalid/v1beta/") };
        using var raw = new GeminiInteractionsChatClient(http, "mock");
        using var invoker = new FunctionInvokingChatClient(raw);
        var tool = AIFunctionFactory.Create(() => "value", name: "lookup");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            invoker.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], new ChatOptions { Tools = [tool] }));
        Assert.Contains("function name could not be resolved", error.Message);
        Assert.Single(endpoint.Bodies);
    }

    internal sealed class Endpoint : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(ct));
            var json = Bodies.Count == 1
                ? """{"id":"i1","status":"requires_action","steps":[{"type":"function_call","id":"c1","name":"lookup","arguments":{}}]}"""
                : """{"id":"i2","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}""";
            return new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
