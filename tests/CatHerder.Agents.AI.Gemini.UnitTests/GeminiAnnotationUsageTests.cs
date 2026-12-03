using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Xunit;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public class GeminiAnnotationUsageTests
{
    [Fact]
    public void UnicodeByteOffsetsBecomeUtf16Spans()
    {
        var content = new TextContent("Aé😀Z");
        GeminiAnnotationMapper.Attach(content, JsonNode.Parse("""[{"type":"url_citation","url":"https://example.com","start_index":1,"end_index":7},{"type":"file_citation","file_name":"file.pdf","start_index":2,"end_index":7},{"type":"word_info","text":"A"}]"""));
        var citations = content.Annotations!.OfType<CitationAnnotation>().ToArray();
        Assert.Equal(2, citations.Length);
        var region = Assert.IsType<TextSpanAnnotatedRegion>(Assert.Single(citations[0].AnnotatedRegions!));
        Assert.Equal(1, region.StartIndex);
        Assert.Equal(4, region.EndIndex);
        Assert.Null(citations[1].AnnotatedRegions);
        Assert.True(content.AdditionalProperties!.ContainsKey(GeminiAnnotationMapper.Key));
    }

    [Fact]
    public void DelayedAnnotationsSurviveAggregationAndCanBeAppliedOnce()
    {
        var reducer = new GeminiSseEventReducer(null);
        List<ChatResponseUpdate> updates = [];
        void Feed(string type, string json) => updates.AddRange(reducer.Reduce(type, JsonNode.Parse(json)!.AsObject()));
        Feed("interaction.created", """{"interaction":{"id":"i"}}""");
        Feed("step.start", """{"index":0,"step":{"type":"model_output"}}""");
        Feed("step.delta", """{"index":0,"delta":{"type":"text","text":"Aé"}}""");
        Feed("step.delta", """{"index":0,"delta":{"type":"text","text":"😀Z"}}""");
        Feed("step.delta", """{"index":0,"delta":{"type":"text_annotation_delta","annotations":[{"type":"url_citation","url":"https://example.com","start_index":1,"end_index":7}]}}""");
        Feed("step.stop", """{"index":0}""");
        Feed("interaction.completed", """{"interaction":{"id":"i","status":"completed"}}""");
        var response = updates.ToChatResponse();
        var message = Assert.Single(response.Messages);
        message.ApplyGeminiAnnotations().ApplyGeminiAnnotations();
        var content = Assert.Single(message.Contents.OfType<TextContent>());
        Assert.Equal("Aé😀Z", content.Text);
        var citation = Assert.IsType<CitationAnnotation>(Assert.Single(content.Annotations!));
        var region = Assert.IsType<TextSpanAnnotatedRegion>(Assert.Single(citation.AnnotatedRegions!));
        Assert.Equal(1, region.StartIndex);
        Assert.Equal(4, region.EndIndex);
    }

    [Fact]
    public void UsageBreakdownsPreserveTotalsAndLongCounts()
    {
        var usage = GeminiUsageMapper.Map(JsonNode.Parse("""{"total_input_tokens":3000000000,"total_tokens":3000000001,"initial_input_tokens":10,"total_cached_tokens":20,"input_tokens_by_modality":[{"modality":"audio","tokens":4},{"modality":"text","tokens":6}],"output_tokens_by_modality":[{"modality":"text","tokens":1}],"grounding_tool_count":[{"type":"google_search","count":2}]}"""))!;
        Assert.Equal(3000000000L, usage.InputTokenCount);
        Assert.Equal(3000000001L, usage.TotalTokenCount);
        Assert.Equal(4L, usage.AdditionalCounts!["input_tokens_by_modality.audio"]);
        Assert.Equal(6L, usage.AdditionalCounts!["input_tokens_by_modality.text"]);
        Assert.Equal(2L, usage.AdditionalCounts!["grounding_tool_count.google_search"]);
        Assert.Equal(10L, usage.AdditionalCounts["initial_input_tokens"]);
    }

    [Theory]
    [InlineData("""{"total_tokens":-1}""")]
    [InlineData("""{"grounding_tool_count":[{"type":"google_search","count":-1}]}""")]
    [InlineData("""{"input_tokens_by_modality":[{"modality":"text","tokens":1},{"modality":"text","tokens":2}]}""")]
    public void MalformedUsageIsRejected(string json) =>
        Assert.Throws<GeminiProtocolException>(() => GeminiUsageMapper.Map(JsonNode.Parse(json)));
}
