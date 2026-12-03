#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 1 || ! -f "$1" ]]; then
    echo "Usage: $0 path/to/current-package.nupkg" >&2
    exit 2
fi

package="$(realpath "$1")"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
mkdir -p "$scratch/feed"
cp "$package" "$scratch/feed/"

# Inspect the actual package, not the project reference or the historical preview.1 file.
version="$(python3 - "$package" <<'PY'
import sys
import xml.etree.ElementTree as ET
import zipfile

with zipfile.ZipFile(sys.argv[1]) as package:
    names = package.namelist()
    required = {
        "lib/net11.0/CatHerder.Agents.AI.Gemini.dll",
        "lib/net11.0/CatHerder.Agents.AI.Gemini.xml",
        "README.md",
        "LICENSE",
    }
    missing = required.difference(names)
    if missing:
        raise SystemExit(f"Missing package files: {sorted(missing)}")
    if any("UnitTests" in name or "IntegrationTests" in name or "appsettings" in name or "secrets.json" in name for name in names):
        raise SystemExit("Unexpected test or configuration file in package.")
    nuspec = next(name for name in names if name.endswith(".nuspec"))
    root = ET.fromstring(package.read(nuspec))
    metadata = root.find("{*}metadata")
    if metadata.findtext("{*}id") != "CatHerder.Agents.AI.Gemini":
        raise SystemExit("Unexpected package identity.")
    dependencies = {dep.attrib["id"]: dep.attrib["version"] for dep in metadata.findall(".//{*}dependency")}
    if not {"Google.GenAI", "Microsoft.Agents.AI"}.issubset(dependencies):
        raise SystemExit(f"Missing dependencies: {dependencies}")
    if any(key.startswith("CatHerder.") for key in dependencies):
        raise SystemExit(f"Unexpected CatHerder dependency: {dependencies}")
    if metadata.findtext("{*}readme") != "README.md":
        raise SystemExit("Missing package README metadata.")
    repository = metadata.find("{*}repository")
    if repository is None or repository.attrib.get("url") != "https://github.com/andulv/CatHerder.Agents.AI.Gemini":
        raise SystemExit("Incorrect repository metadata.")
    print(f"Verified package files and dependencies: {dependencies}", file=sys.stderr)
    print(metadata.findtext("{*}version"))
PY
)"

# A new project outside the repository, no project references and a fresh package cache.
# Package source mapping forces this package to come from the local feed.
python3 - "$scratch" <<'PY'
import sys
import pathlib
import xml.etree.ElementTree as ET

root = pathlib.Path(sys.argv[1])
config = ET.Element("configuration")
sources = ET.SubElement(config, "packageSources")
ET.SubElement(sources, "clear")
ET.SubElement(sources, "add", key="local", value=str(root / "feed"))
ET.SubElement(sources, "add", key="nuget.org", value="https://api.nuget.org/v3/index.json")
mapping = ET.SubElement(config, "packageSourceMapping")
ET.SubElement(ET.SubElement(mapping, "packageSource", key="local"), "package", pattern="CatHerder.Agents.AI.Gemini")
ET.SubElement(ET.SubElement(mapping, "packageSource", key="nuget.org"), "package", pattern="*")
ET.ElementTree(config).write(root / "NuGet.Config", encoding="utf-8", xml_declaration=True)
PY

export NUGET_PACKAGES="$scratch/nuget-cache"
dotnet new console --framework net11.0 --no-restore -o "$scratch/consumer"
# Host DI and HTTP factory implementations belong to the consumer, not the provider.
sed -i '/<\/Project>/i\  <ItemGroup><FrameworkReference Include="Microsoft.AspNetCore.App" /></ItemGroup>' "$scratch/consumer/consumer.csproj"
dotnet add "$scratch/consumer/consumer.csproj" package CatHerder.Agents.AI.Gemini --version "$version" --no-restore
cat > "$scratch/consumer/Program.cs" <<'CS'
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using CatHerder.Agents.AI.Gemini;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

internal static class Program
{
    [Experimental("MEAI001")]
    private static async Task Main()
    {
        using var http = new HttpClient(new Endpoint())
        {
            BaseAddress = new Uri("https://example.invalid/v1beta/"),
        };
        using var interactions = http.AsGeminiInteractionsChatClient("gemini-probe");
        var agent = interactions.AsAIAgent();
        var session = await agent.CreateSessionAsync();
        var response = await agent.RunAsync("probe", session);
        if (response.Text != "package smoke test")
            throw new InvalidOperationException("Installed Interactions/MAF adapter did not respond.");

        using var generate = GeminiGenerateContentChatClientExtensions.CreateGeminiGenerateContentChatClient("not-a-real-key", "gemini-probe");
        if (((ChatClientMetadata?)generate.GetService(typeof(ChatClientMetadata)))?.DefaultModelId != "gemini-probe")
            throw new InvalidOperationException("Installed GenerateContent adapter metadata mismatch.");
        using var files = GeminiHostedFileClientExtensions.CreateGeminiHostedFileClient("not-a-real-key");
        if (files.GetService(typeof(Google.GenAI.Client)) is null)
            throw new InvalidOperationException("Installed hosted-file adapter missing SDK service.");

        var services = new ServiceCollection();
        services.AddHttpClient("gemini", http =>
            http.BaseAddress = new Uri("https://example.invalid/v1beta/"))
            .ConfigurePrimaryHttpMessageHandler(() => new Endpoint());
        services.AddChatClient(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("gemini")
            .AsGeminiInteractionsChatClient("gemini-probe", disposeHttpClient: true,
            options: new GeminiInteractionsChatClientOptions
            {
                RequestDefaults = new() { IncludeThinkingSummaries = false }
            }))
            .Use(inner => new GeminiFunctionInvokingChatClient(inner))
            .UseOpenTelemetry();
        using var provider = services.BuildServiceProvider();
        var chat = provider.GetRequiredService<IChatClient>();
        if ((await chat.GetResponseAsync([new ChatMessage(ChatRole.User, "probe")])).Text != "package smoke test")
            throw new InvalidOperationException("Installed MEAI pipeline did not respond.");

        Console.WriteLine("INDEPENDENT PACKAGE INSTALL PASSED");
    }

    private sealed class Endpoint : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath != "/v1beta/interactions")
                throw new InvalidOperationException("Unexpected API request.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"id":"probe","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"package smoke test"}]}]}""",
                    Encoding.UTF8, "application/json")
            });
        }
    }
}
CS

dotnet restore "$scratch/consumer/consumer.csproj" --configfile "$scratch/NuGet.Config"
dotnet run --project "$scratch/consumer/consumer.csproj" -c Release --no-restore
echo "Verified CatHerder.Agents.AI.Gemini $version"
