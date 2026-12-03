namespace CatHerder.Agents.AI.Gemini;

/// <summary>Settings for inline generated images on compatible Interactions models.</summary>
public sealed record GeminiImageOutputOptions
{
    /// <summary>Also request text output, in addition to images.</summary>
    public bool IncludeText { get; init; }

    /// <summary>Optional output MIME type: image/png or image/jpeg.</summary>
    public string? MimeType { get; init; }

    /// <summary>Optional aspect ratio, for example 16:9.</summary>
    public string? AspectRatio { get; init; }

    /// <summary>Optional size: 512, 1K, 2K or 4K.</summary>
    public string? ImageSize { get; init; }

    internal void Validate()
    {
        if (MimeType is not (null or "image/png" or "image/jpeg"))
            throw new ArgumentException("Unsupported image output MIME type.");
        if (AspectRatio is not (null or "1:1" or "2:3" or "3:2" or "3:4" or "4:3" or "4:5" or "5:4" or "9:16" or "16:9" or "21:9" or "1:8" or "8:1" or "1:4" or "4:1"))
            throw new ArgumentException("Unsupported image output aspect ratio.");
        if (ImageSize is not (null or "512" or "1K" or "2K" or "4K"))
            throw new ArgumentException("Unsupported image output size.");
    }
}
