using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

internal static class GeminiHostedFileMapper
{
    internal static GeminiInteractionContent Map(HostedFileContent file)
    {
        // Files API resource names are provider-specific, not arbitrary URLs.
        var id = file.FileId;
        if (!id.StartsWith("files/", StringComparison.Ordinal) || id.Length <= 6 || id.Length > 46 ||
            id.AsSpan(6).ContainsAnyExcept("abcdefghijklmnopqrstuvwxyz0123456789-"))
            throw new NotSupportedException($"Gemini Interactions cannot send hosted file '{id}': expected a Google Developer API files/{{id}} resource name.");
        var mime = file.MediaType ?? throw new NotSupportedException("Gemini hosted-file references require a media type.");
        var type = file.HasTopLevelMediaType("image") ? "image" :
            file.HasTopLevelMediaType("audio") ? "audio" :
            mime.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) ? "document" :
            GeminiMediaOptions.IsVideoMime(mime) ? "video" :
            throw new NotSupportedException($"Unsupported Gemini hosted-file media type '{mime}'.");

        var uri = "https://generativelanguage.googleapis.com/v1beta/" + id;
        if (file.RawRepresentation is Google.GenAI.Types.File raw &&
            ((raw.Name is not null && raw.Name != id) ||
             (raw.MimeType is not null && !raw.MimeType.Equals(mime, StringComparison.OrdinalIgnoreCase)) ||
             (raw.Uri is not null && raw.Uri != uri)))
            throw new NotSupportedException("The Gemini file metadata does not match its canonical Files API reference.");
        return new GeminiInteractionContent
        {
            Type = type, MimeType = mime, Uri = uri, Resolution = GeminiMediaOptions.Resolution(file, type),
        };
    }
}
