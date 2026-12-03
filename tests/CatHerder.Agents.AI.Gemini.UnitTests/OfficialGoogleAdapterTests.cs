using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public sealed class OfficialGoogleAdapterTests
{
    [Fact]
    public async Task GenerateContentMapsTextAndInlineMedia()
    {
        var endpoint = new Endpoint();
        using var http = new HttpClient(endpoint);
        using var sdk = CreateSdk(http);
        using var chat = sdk.AsGeminiGenerateContentChatClient("gemini-probe");
        Assert.Same(sdk, chat.GetService(typeof(Client)));
        Assert.Equal("gemini-probe", ((ChatClientMetadata)chat.GetService(typeof(ChatClientMetadata))!).DefaultModelId);

        var response = await chat.GetResponseAsync([new ChatMessage(ChatRole.User,
            [new TextContent("probe text"), new DataContent(new byte[] { 1, 2, 3 }, "image/png")])]);
        Assert.Equal("ok", response.Text);
        Assert.Contains("probe text", endpoint.LastRequestBody);
        Assert.Contains("image/png", endpoint.LastRequestBody);
        Assert.Contains("AQID", endpoint.LastRequestBody);
        Assert.EndsWith(":generateContent", endpoint.LastPath);
    }

    [Fact]
    public async Task GenerateContentPreservesOfficialUnsupportedContentBehavior()
    {
        var endpoint = new Endpoint();
        using var http = new HttpClient(endpoint);
        using var sdk = CreateSdk(http);
        using var chat = sdk.Models.AsGeminiGenerateContentChatClient("gemini-probe");
        var response = await chat.GetResponseAsync([new ChatMessage(ChatRole.User,
            [new TextContent("probe text"), new AIContent { AdditionalProperties = new() { ["probe"] = "not-a-wire-part" } }])]);
        Assert.Equal("ok", response.Text);
        Assert.DoesNotContain("not-a-wire-part", endpoint.LastRequestBody);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChatAdapterOwnership(bool disposeClient)
    {
        var endpoint = new Endpoint();
        using var http = new HttpClient(endpoint);
        using var sdk = CreateSdk(http);
        var chat = sdk.AsGeminiGenerateContentChatClient("gemini-probe", disposeClient);
        await chat.GetResponseAsync([new ChatMessage(ChatRole.User, "probe text")]);
        chat.Dispose();
        chat.Dispose();
        Assert.Equal(disposeClient, endpoint.Disposed);
        if (!disposeClient)
        {
            using var again = sdk.Models.AsGeminiGenerateContentChatClient("gemini-probe");
            Assert.Equal("ok", (await again.GetResponseAsync([new ChatMessage(ChatRole.User, "probe text")])).Text);
        }
    }

    [Fact]
    public void ApiKeyFactoryUsesRequestedModel()
    {
        using var chat = GeminiGenerateContentChatClientExtensions.CreateGeminiGenerateContentChatClient("not-a-real-key", "gemini-probe");
        Assert.IsType<Client>(chat.GetService(typeof(Client)));
        Assert.Equal("gemini-probe", ((ChatClientMetadata)chat.GetService(typeof(ChatClientMetadata))!).DefaultModelId);
        Assert.Throws<ArgumentException>(() => GeminiGenerateContentChatClientExtensions.CreateGeminiGenerateContentChatClient(" ", "gemini-probe"));
    }

    [Fact]
    [Experimental("MEAI001")]
    public async Task HostedFilesPerformLifecycleThroughOfficialAdapter()
    {
        var endpoint = new Endpoint();
        using var http = new HttpClient(endpoint);
        using var sdk = CreateSdk(http);
        using var files = sdk.AsGeminiHostedFileClient();
        Assert.Same(sdk, files.GetService(typeof(Client)));

        using var bytes = new MemoryStream("abc"u8.ToArray());
        var uploaded = await files.UploadAsync(bytes, "text/plain", "probe.txt");
        Assert.Equal("files/probe", uploaded.FileId);
        Assert.Equal("text/plain", uploaded.MediaType);
        Assert.Equal("abc", endpoint.UploadedText);

        var info = await files.GetFileInfoAsync(uploaded.FileId);
        Assert.Equal("probe.txt", info?.Name);
        var listed = new List<HostedFileContent>();
        await foreach (var file in files.ListFilesAsync()) listed.Add(file);
        Assert.Equal(uploaded.FileId, Assert.Single(listed).FileId);

        await using var download = await files.DownloadAsync(uploaded.FileId);
        using var reader = new StreamReader(download);
        Assert.Equal("abc", await reader.ReadToEndAsync());
        Assert.True(await files.DeleteAsync(uploaded.FileId));
        Assert.True(endpoint.Deleted);
    }

    [Fact]
    [Experimental("MEAI001")]
    public async Task UploadedFileCanBeReusedInInteractionsAfterSerialization()
    {
        var endpoint = new Endpoint("image/png");
        using var http = new HttpClient(endpoint) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
        using var sdk = CreateSdk(http);
        using var files = sdk.AsGeminiHostedFileClient();
        using var bytes = new MemoryStream(new byte[4096]);
        var uploaded = await files.UploadAsync(bytes, "image/png", "probe.png");
        try
        {
            var restored = System.Text.Json.JsonSerializer.Deserialize<AIContent>(
                System.Text.Json.JsonSerializer.Serialize<AIContent>(uploaded, AIJsonUtilities.DefaultOptions),
                AIJsonUtilities.DefaultOptions)!;
            using var chat = http.AsGeminiInteractionsChatClient("gemini-probe");
            foreach (var file in new[] { uploaded, restored })
            {
                var result = await chat.GetResponseAsync([new ChatMessage(ChatRole.User,
                    [new TextContent("probe"), file])]);
                Assert.Equal("ok", result.Text);
                var wire = JsonNode.Parse(endpoint.LastRequestBody!)!;
                var part = wire["input"]![1]!;
                Assert.Equal("https://generativelanguage.googleapis.com/v1beta/files/probe", part["uri"]!.GetValue<string>());
                Assert.Equal("image/png", part["mime_type"]!.GetValue<string>());
                Assert.Null(part["data"]);
                Assert.True(endpoint.LastRequestBody!.Length < 4096);
                Assert.False(endpoint.Deleted);
            }
        }
        finally
        {
            Assert.True(await files.DeleteAsync(uploaded.FileId));
        }
        Assert.True(endpoint.Deleted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Experimental("MEAI001")]
    public async Task HostedFileAdapterOwnership(bool disposeClient)
    {
        var endpoint = new Endpoint();
        using var http = new HttpClient(endpoint);
        using var sdk = CreateSdk(http);
        var files = sdk.AsGeminiHostedFileClient(disposeClient);
        Assert.NotNull(await files.GetFileInfoAsync("files/probe"));
        files.Dispose();
        files.Dispose();
        Assert.Equal(disposeClient, endpoint.Disposed);
        if (!disposeClient)
        {
            using var again = sdk.Files.AsGeminiHostedFileClient();
            Assert.NotNull(await again.GetFileInfoAsync("files/probe"));
        }
    }

    [Fact]
    [Experimental("MEAI001")]
    public void HostedFileFactoryExposesSdkService()
    {
        using var files = GeminiHostedFileClientExtensions.CreateGeminiHostedFileClient("not-a-real-key");
        Assert.IsType<Client>(files.GetService(typeof(Client)));
        Assert.Throws<ArgumentException>(() => GeminiHostedFileClientExtensions.CreateGeminiHostedFileClient(" "));
    }

    private static Client CreateSdk(HttpClient http)
        => new(vertexAI: false, apiKey: "not-a-real-key",
            clientOptions: new ClientOptions { HttpClientFactory = () => http });

    private sealed class Endpoint(string mime = "text/plain") : HttpMessageHandler
    {
        private string FileJson => """{"name":"files/probe","mimeType":"MEDIA","displayName":"probe.txt","sizeBytes":"3","state":"ACTIVE","uri":"https://generativelanguage.googleapis.com/v1beta/files/probe"}""".Replace("MEDIA", mime);
        public bool Disposed { get; private set; }
        public bool Deleted { get; private set; }
        public string? UploadedText { get; private set; }
        public string? LastRequestBody { get; private set; }
        public string? LastPath { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            LastPath = path;
            LastRequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            if (path.EndsWith("/interactions", StringComparison.Ordinal))
                return Json("""{"id":"i","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}""");

            if (path.EndsWith(":generateContent", StringComparison.Ordinal))
                return Json("""{"candidates":[{"index":0,"finishReason":"STOP","content":{"role":"model","parts":[{"text":"ok"}]}}]}""");

            if (path.EndsWith("/upload-session", StringComparison.Ordinal))
            {
                UploadedText = LastRequestBody;
                var response = Json("{\"file\":" + FileJson + "}");
                response.Headers.TryAddWithoutValidation("X-Goog-Upload-Status", "final");
                return response;
            }

            if (path.Contains("/upload/", StringComparison.Ordinal) && path.EndsWith("/files", StringComparison.Ordinal))
            {
                var response = Json("{}");
                response.Headers.TryAddWithoutValidation("X-Goog-Upload-URL", "https://generativelanguage.googleapis.com/upload-session");
                return response;
            }

            if (path.EndsWith("/files/probe:download", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("abc", Encoding.UTF8, "text/plain") };
            if (path.EndsWith("/files/probe", StringComparison.Ordinal))
            {
                if (request.Method == HttpMethod.Delete) { Deleted = true; return Json("{}"); }
                return Json(FileJson);
            }

            if (path.EndsWith("/files", StringComparison.Ordinal) && request.Method == HttpMethod.Get)
                return Json("{\"files\":[" + FileJson + "]}");

            throw new InvalidOperationException("Unexpected HTTP request: " + request.Method + " " + path);
        }

        private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

        protected override void Dispose(bool disposing)
        {
            if (disposing) Disposed = true;
            base.Dispose(disposing);
        }
    }
}
