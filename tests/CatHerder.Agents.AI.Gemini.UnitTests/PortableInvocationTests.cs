using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.Json;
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PortableMiddlewareResolvesStatefulResults(bool streaming)
    {
        using var endpoint = new Endpoint(streaming);
        using var http = new HttpClient(endpoint) { BaseAddress = new Uri("https://example.invalid/v1beta/") };
        using var raw = new GeminiInteractionsChatClient(http, "mock");
        using var invoker = new GeminiFunctionInvokingChatClient(raw);
        var tool = AIFunctionFactory.Create(() => "value", name: "lookup");
        var options = new ChatOptions { Tools = [tool] };
        var prompt = new[] { new ChatMessage(ChatRole.User, "test") };
        if (streaming)
        {
            var updates = new List<ChatResponseUpdate>();
            await foreach (var update in invoker.GetStreamingResponseAsync(prompt, options)) updates.Add(update);
            Assert.Equal("ok", updates.ToChatResponse().Text);
            var content = Assert.Single(updates.SelectMany(u => u.Contents).OfType<FunctionResultContent>());
            Assert.Equal("lookup", content.AdditionalProperties!["name"]);
        }
        else
        {
            var response = await invoker.GetResponseAsync(prompt, options);
            Assert.Equal("ok", response.Text);
            var content = Assert.Single(response.Messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>());
            var serialized = JsonSerializer.Serialize<AIContent>(content, AIJsonUtilities.DefaultOptions);
            var restored = Assert.IsType<FunctionResultContent>(JsonSerializer.Deserialize<AIContent>(serialized, AIJsonUtilities.DefaultOptions));
            Assert.Equal("lookup", restored.AdditionalProperties!["name"]?.ToString());
        }
        Assert.Equal(2, endpoint.Bodies.Count);
        var request = JsonNode.Parse(endpoint.Bodies[1])!;
        Assert.Equal("i1", request["previous_interaction_id"]!.GetValue<string>());
        var result = Assert.Single(request["input"]!.AsArray());
        Assert.Equal("lookup", result!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task IndependentInvocationsDoNotShareCallNames()
    {
        async Task Run(string name)
        {
            using var endpoint = new Endpoint(false, name);
            using var http = new HttpClient(endpoint) { BaseAddress = new Uri("https://example.invalid/v1beta/") };
            using var raw = new GeminiInteractionsChatClient(http, "mock");
            using var invoker = new GeminiFunctionInvokingChatClient(raw);
            var tool = AIFunctionFactory.Create(() => name, name: name);
            var response = await invoker.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], new ChatOptions { Tools = [tool] });
            Assert.Equal("ok", response.Text);
            Assert.Equal(name, JsonNode.Parse(endpoint.Bodies[1])!["input"]![0]!["name"]!.GetValue<string>());
        }
        await Task.WhenAll(Run("lookupA"), Run("lookupB"));
    }

    internal sealed class Endpoint(bool streaming = false, string name = "lookup") : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(ct));
            var json = Bodies.Count == 1
                ? """{"id":"i1","status":"requires_action","steps":[{"type":"function_call","id":"c1","name":"lookup","arguments":{}}]}"""
                : """{"id":"i2","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}""";
            json = json.Replace("lookup", name, StringComparison.Ordinal);
            if (streaming)
            {
                var first = Bodies.Count == 1;
                var frames = first
                    ? new[] {
                        ("interaction.created", """{"interaction":{"id":"i1","status":"in_progress"}}"""),
                        ("step.start", """{"index":0,"step":{"type":"function_call","id":"c1","name":"lookup","arguments":{}}}""".Replace("lookup", name)),
                        ("step.stop", """{"index":0}"""),
                        ("interaction.completed", """{"interaction":{"id":"i1","status":"requires_action"}}"""))
                    }
                    : new[] {
                        ("interaction.created", """{"interaction":{"id":"i2","status":"in_progress"}}"""),
                        ("step.delta", """{"index":0,"delta":{"type":"text","text":"ok"}}"""),
                        ("interaction.completed", """{"interaction":{"id":"i2","status":"completed"}}"""))
                    };
                json = string.Concat(frames.Select(f => $"event: {f.Item1}\ndata: {f.Item2}\n\n"));
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, streaming ? "text/event-stream" : "application/json") };
        }
    }
}
