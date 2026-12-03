using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

// Text remains incremental; terminal metadata associates annotations with
// the original text, even if MEAI combines adjacent TextContent instances.
internal sealed class GeminiStreamingAnnotations
{
    private sealed class Block(int offset)
    {
        internal int Offset = offset;
        internal StringBuilder Text = new();
        internal JsonArray Annotations = [];
    }

    private readonly StringBuilder _text = new();
    private readonly Dictionary<int, List<Block>> _blocks = new();
    private readonly JsonArray _unbound = [];
    private Block? _current;
    private int? _currentIndex;

    internal void Break() { _current = null; _currentIndex = null; }

    internal void Text(int index, string text, JsonNode? annotations = null, bool newBlock = false)
    {
        if (newBlock || _current is null || _currentIndex != index)
        {
            _current = new Block(_text.Length);
            _currentIndex = index;
            if (!_blocks.TryGetValue(index, out var list)) _blocks[index] = list = [];
            list.Add(_current);
        }
        _current.Text.Append(text);
        _text.Append(text);
        Add(_current.Annotations, annotations);
    }

    internal void Late(int index, JsonNode? annotations)
    {
        if (_blocks.TryGetValue(index, out var list) && list.Count == 1)
            Add(list[0].Annotations, annotations);
        else if (annotations is not null)
            _unbound.Add(new JsonObject { ["index"] = index, ["annotations"] = annotations.DeepClone() });
    }

    internal JsonElement? Complete()
    {
        var groups = new JsonArray();
        foreach (var block in _blocks.Values.SelectMany(x => x).OrderBy(x => x.Offset))
            if (block.Annotations.Count > 0)
                groups.Add(new JsonObject { ["offset"] = block.Offset, ["text"] = block.Text.ToString(),
                    ["annotations"] = block.Annotations.DeepClone() });
        if (groups.Count == 0 && _unbound.Count == 0) return null;
        return JsonSerializer.SerializeToElement(new JsonObject
        {
            ["version"] = 1, ["text"] = _text.ToString(), ["groups"] = groups, ["unbound"] = _unbound.DeepClone(),
        });
    }

    private static void Add(JsonArray target, JsonNode? annotations)
    {
        if (annotations is JsonArray array)
        {
            foreach (var annotation in array)
                if (!target.Any(a => JsonNode.DeepEquals(a, annotation))) target.Add(annotation?.DeepClone());
        }
        else if (annotations is not null) target.Add(annotations.DeepClone());
    }
}
