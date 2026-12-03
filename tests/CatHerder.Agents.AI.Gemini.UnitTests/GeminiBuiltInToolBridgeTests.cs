using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public sealed class GeminiBuiltInToolBridgeTests
{
    private static JsonObject Payload(string json) => JsonNode.Parse(json)!.AsObject();

    [Theory]
    [InlineData("url_context")]
    [InlineData("google_maps")]
    [InlineData("future_tool")]
    public void GenericHostedToolRoundTrips(string tool)
    {
        var call = GeminiBuiltInToolBridge.CreateToolCall(new JsonObject
        {
            ["type"] = tool + "_call", ["id"] = "c1",
            ["arguments"] = new JsonObject { ["query"] = "Bergen" },
        });
        var result = GeminiBuiltInToolBridge.CreateToolResult(new JsonObject
        {
            ["type"] = tool + "_result", ["call_id"] = "c1", ["result"] = "data", ["is_error"] = true,
        });
        Assert.IsType<ToolCallContent>(call);
        Assert.IsType<ToolResultContent>(result);
        Assert.IsType<JsonObject>(call.RawRepresentation);
        var message = RoundTrip(call, result);
        var restoredCall = Assert.IsType<ToolCallContent>(message.Contents[0]);
        var restoredResult = Assert.IsType<ToolResultContent>(message.Contents[1]);
        Assert.Equal(restoredCall.CallId, restoredResult.CallId);
        Assert.Equal(tool, restoredCall.AdditionalProperties!["tool_type"]?.ToString());
        Assert.Contains("Bergen", restoredCall.AdditionalProperties!["arguments"]?.ToString());
        Assert.Equal("data", restoredResult.AdditionalProperties!["result"]?.ToString());
        Assert.True(Assert.IsType<JsonElement>(restoredResult.AdditionalProperties!["is_error"]).GetBoolean());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CodeExecutionRoundTrips(bool isError)
    {
        var call = GeminiBuiltInToolBridge.CreateToolCall(Payload("""
            {"type":"code_execution_call","id":"c1","arguments":{"code":"print(42)"}}
            """));
        var result = GeminiBuiltInToolBridge.CreateToolResult(new JsonObject
        {
            ["type"] = "code_execution_result", ["call_id"] = "c1",
            ["result"] = isError ? "execution failed" : "42", ["is_error"] = isError,
        });
        var message = RoundTrip(call, result);
        var code = Assert.IsType<CodeInterpreterToolCallContent>(message.Contents[0]);
        var output = Assert.IsType<CodeInterpreterToolResultContent>(message.Contents[1]);
        Assert.Equal(code.CallId, output.CallId);
        var input = Assert.IsType<DataContent>(Assert.Single(code.Inputs!));
        Assert.Equal("text/x-python", input.MediaType);
        Assert.Equal("print(42)", Encoding.UTF8.GetString(input.Data.Span));
        if (isError) Assert.Equal("execution failed", Assert.IsType<ErrorContent>(Assert.Single(output.Outputs!)).Message);
        else Assert.Equal("42", Assert.IsType<TextContent>(Assert.Single(output.Outputs!)).Text);
    }

    [Fact]
    public void SearchSourcesAndRenderingRoundTrip()
    {
        var call = GeminiBuiltInToolBridge.CreateToolCall(Payload("""
            {"type":"google_search_call","id":"g1","arguments":{"queries":["bergen"]}}
            """));
        var result = GeminiBuiltInToolBridge.CreateToolResult(Payload("""
            {"type":"google_search_result","call_id":"g1","result":[{"url":"https://example.com","title":"Example"}],"rendered_content":"<div>suggestions</div>"}
            """));
        var message = RoundTrip(call, result);
        var search = Assert.IsType<WebSearchToolCallContent>(message.Contents[0]);
        var output = Assert.IsType<WebSearchToolResultContent>(message.Contents[1]);
        Assert.Equal(search.CallId, output.CallId);
        Assert.Equal("bergen", Assert.Single(search.Queries!));
        var source = Assert.IsType<UriContent>(Assert.Single(output.Outputs!));
        Assert.Equal("Example", source.AdditionalProperties!["title"]?.ToString());
        Assert.Equal("<div>suggestions</div>", output.AdditionalProperties!["rendered_content"]?.ToString());
    }

    [Fact]
    public void MissingCallIdsFailFast()
    {
        Assert.Throws<InvalidOperationException>(() => GeminiBuiltInToolBridge.CreateToolCall(Payload(
            """{"type":"google_search_call"}""")));
        Assert.Throws<InvalidOperationException>(() => GeminiBuiltInToolBridge.CreateToolResult(Payload(
            """{"type":"google_search_result","result":[]}""")));
    }

    private static ChatMessage RoundTrip(params AIContent[] contents)
        => JsonSerializer.Deserialize<ChatMessage>(JsonSerializer.Serialize(
            new ChatMessage(ChatRole.Assistant, contents), AIJsonUtilities.DefaultOptions),
            AIJsonUtilities.DefaultOptions)!;
}
