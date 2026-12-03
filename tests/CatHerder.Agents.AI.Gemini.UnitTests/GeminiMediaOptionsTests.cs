using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public class GeminiMediaOptionsTests
{
    [Theory]
    [InlineData("image/png", "image")]
    [InlineData("application/pdf", "document")]
    [InlineData("audio/wav", "audio")]
    [InlineData("video/mp4", "video")]
    public void HostedFileReferenceUsesCanonicalUri(string mime, string type)
    {
        var part = GeminiHostedFileMapper.Map(new HostedFileContent("files/probe") { MediaType = mime });
        Assert.Equal(type, part.Type);
        Assert.Equal(mime, part.MimeType);
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/files/probe", part.Uri);
        Assert.Null(part.Data);
    }

    [Theory]
    [InlineData("files/../probe", "image/png")]
    [InlineData("files/a%2fb", "image/png")]
    [InlineData("https://example.com/file", "image/png")]
    [InlineData("files/probe", null)]
    [InlineData("files/probe", "application/zip")]
    [InlineData("files/probe", "video/unsupported")]
    public void InvalidHostedReferenceIsRejected(string id, string? mime)
        => Assert.Throws<NotSupportedException>(() =>
            GeminiHostedFileMapper.Map(new HostedFileContent(id) { MediaType = mime }));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VideoInputSupportsInlineAndUriWithResolution(bool hosted)
    {
        var handler = new Endpoint();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
        using var chat = http.AsGeminiInteractionsChatClient("gemini-probe");
        AIContent input = hosted ? new UriContent("https://example.com/clip.mp4", "video/mp4") :
            new DataContent(new byte[] { 1, 2, 3 }, "video/mp4");
        input.AdditionalProperties = new() { [GeminiMediaOptions.ResolutionKey] = JsonSerializer.SerializeToElement("high") };
        await chat.GetResponseAsync([new ChatMessage(ChatRole.User, [input])]);
        var part = JsonNode.Parse(handler.Body!)!["input"]![0]!;
        Assert.Equal("video", part["type"]!.GetValue<string>());
        Assert.Equal("high", part["resolution"]!.GetValue<string>());
        Assert.Equal(hosted ? "https://example.com/clip.mp4" : "AQID", part[hosted ? "uri" : "data"]!.GetValue<string>());
    }

    [Fact]
    public void InvalidResolutionRejected()
    {
        var file = new HostedFileContent("files/probe") { MediaType = "image/png", AdditionalProperties = new() { [GeminiMediaOptions.ResolutionKey] = "enormous" } };
        Assert.Throws<ArgumentException>(() => GeminiHostedFileMapper.Map(file));
        file.MediaType = "audio/wav";
        file.AdditionalProperties[GeminiMediaOptions.ResolutionKey] = "low";
        Assert.Throws<NotSupportedException>(() => GeminiHostedFileMapper.Map(file));
    }

    private sealed class Endpoint : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"i","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}""", Encoding.UTF8, "application/json"),
            };
        }
    }
}
