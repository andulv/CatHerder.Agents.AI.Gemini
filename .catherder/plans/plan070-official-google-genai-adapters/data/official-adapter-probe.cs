using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.AI;

internal static class Probe
{
    [Experimental("MEAI001")]
    public static async Task<int> Main()
    {
        using var http = new HttpClient(new Endpoint());
        using var sdk = new Client(vertexAI: false, apiKey: "not-a-real-key",
            clientOptions: new ClientOptions { HttpClientFactory = () => http });
        using var chat = sdk.AsIChatClient("gemini-probe");
        using var files = sdk.AsIHostedFileClient();
        var metadata = chat.GetService(typeof(ChatClientMetadata)) as ChatClientMetadata;
        if (metadata?.DefaultModelId != "gemini-probe") throw new Exception("Wrong model metadata.");
        if (!ReferenceEquals(chat.GetService(typeof(Client)), sdk)) throw new Exception("Missing SDK service.");
        var response = await chat.GetResponseAsync([new ChatMessage(ChatRole.User, "probe text")]);
        if (response.Text != "ok") throw new Exception("Wrong mapped answer.");
        var file = await files.GetFileInfoAsync("files/probe");
        if (file?.FileId != "files/probe") throw new Exception("Wrong file ID.");
        chat.Dispose();
        files.Dispose();
        using var again = sdk.AsIChatClient("gemini-probe");
        if ((await again.GetResponseAsync([new ChatMessage(ChatRole.User, "probe text")])).Text != "ok")
            throw new Exception("Borrowed SDK client was not reusable.");
        Console.WriteLine("PINNED GOOGLE ADAPTER PROBE PASSED");
        return 0;
    }

    private sealed class Endpoint : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            string json;
            if (path.EndsWith(":generateContent", StringComparison.Ordinal))
            {
                var body = await request.Content!.ReadAsStringAsync(ct);
                if (!body.Contains("probe text", StringComparison.Ordinal)) throw new Exception("Missing prompt.");
                json = """{"candidates":[{"index":0,"finishReason":"STOP","content":{"role":"model","parts":[{"text":"ok"}]}}]}""";
            }
            else if (path.EndsWith("/files/probe", StringComparison.Ordinal))
                json = """{"name":"files/probe","mimeType":"text/plain","displayName":"probe.txt","sizeBytes":"3","state":"ACTIVE"}""";
            else throw new Exception("Unexpected HTTP path: " + path);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }
    }
}
