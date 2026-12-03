using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>
/// Standard MEAI function invocation with durable Gemini function-result name metadata.
/// Use in place of FunctionInvokingChatClient when the caller is not a MAF agent.
/// </summary>
public sealed class GeminiFunctionInvokingChatClient : FunctionInvokingChatClient
{
    /// <summary>
    /// Wraps a chat client using standard MEAI invocation and disposal semantics.
    /// </summary>
    public GeminiFunctionInvokingChatClient(IChatClient innerClient,
        ILoggerFactory? loggerFactory = null, IServiceProvider? services = null)
        : base(innerClient, loggerFactory, services)
    {
    }

    /// <inheritdoc />
    protected override IList<ChatMessage> CreateResponseMessages(ReadOnlySpan<FunctionInvocationResult> results)
    {
        var messages = base.CreateResponseMessages(results);
        foreach (var message in messages)
        {
            foreach (var content in message.Contents.OfType<FunctionResultContent>())
            {
                foreach (var result in results)
                {
                    if (content.CallId != result.CallContent.CallId) continue;
                    // Clone metadata rather than mutating a dictionary owned by an invoked tool.
                    var metadata = content.AdditionalProperties?.Clone() ?? new AdditionalPropertiesDictionary();
                    metadata["name"] = result.CallContent.Name;
                    content.AdditionalProperties = metadata;
                    break;
                }
            }
        }
        return messages;
    }
}
