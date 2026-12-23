using System.Runtime.CompilerServices;

using Microsoft.Extensions.AI;

using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Guardrails.Resolvers;
using Umbraco.AI.Core.RuntimeContext;

namespace Umbraco.AI.Agent.Conversations.Core.Conversations;

/// <summary>
/// Feeds a conversation run's <see cref="AIRunRecorder"/> with what the model and its tools produce. It sits
/// outside the guardrails, so it sees only what they let through, and notes each tool call as it finishes.
/// Calls with no recorder in their runtime context pass straight through, nested AI calls included.
/// </summary>
internal sealed class AIRunRecorderChatMiddleware : IAIChatMiddleware
{
    private readonly IAIRuntimeContextAccessor _runtimeContextAccessor;
    private readonly IAIGuardrailResolutionService _guardrails;

    public AIRunRecorderChatMiddleware(
        IAIRuntimeContextAccessor runtimeContextAccessor,
        IAIGuardrailResolutionService guardrails)
    {
        _runtimeContextAccessor = runtimeContextAccessor;
        _guardrails = guardrails;
    }

    public IChatClient Apply(IChatClient client)
    {
        // The tool loop is further in, and built anew for each client.
        if (client.GetService<FunctionInvokingChatClient>() is { } toolLoop)
        {
            RecordFinishedCalls(toolLoop);
        }

        return new RecordingChatClient(client, _runtimeContextAccessor, _guardrails);
    }

    // Returns and throws exactly what the invoker does; only notes what the tool loop will make of it.
    private void RecordFinishedCalls(FunctionInvokingChatClient toolLoop)
    {
        var invoke = toolLoop.FunctionInvoker
            ?? ((context, cancellationToken) => context.Function.InvokeAsync(context.Arguments, cancellationToken));

        toolLoop.FunctionInvoker = async (context, cancellationToken) =>
        {
            var recorder = _runtimeContextAccessor.Context?.GetValue<AIRunRecorder>(AIRunRecorder.ContextKey);
            object? result;
            try
            {
                if (recorder?.ToolStarting is { } starting
                    && context.Function.GetService<ApprovalRequiredAIFunction>() is not null)
                {
                    await starting(context.CallContent, cancellationToken);
                }

                result = await invoke(context, cancellationToken);
            }
            catch (Exception ex) when (recorder is not null && !cancellationToken.IsCancellationRequested)
            {
                // The tool loop's own wording for a failed call.
                recorder.Finished(
                    context.CallContent,
                    toolLoop.IncludeDetailedErrors
                        ? $"Error: Function failed. Exception: {ex.Message}"
                        : "Error: Function failed.");
                throw;
            }

            recorder?.Finished(context.CallContent, result ?? "Success: Function completed.");
            return result;
        };
    }

    private sealed class RecordingChatClient(
        IChatClient innerClient,
        IAIRuntimeContextAccessor runtimeContextAccessor,
        IAIGuardrailResolutionService guardrails) : DelegatingChatClient(innerClient)
    {
        public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (runtimeContextAccessor.Context?.GetValue<AIRunRecorder>(AIRunRecorder.ContextKey) is not { } recorder)
            {
                await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
                {
                    yield return update;
                }

                yield break;
            }

            var resolved = await guardrails.ResolveGuardrailsAsync(cancellationToken);
            recorder.GuardrailsResolved(resolved.PreGenerateRules.Count > 0, resolved.PostGenerateRules.Count > 0);

            await using var updates = base.GetStreamingResponseAsync(messages, options, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            while (true)
            {
                try
                {
                    if (!await updates.MoveNextAsync())
                    {
                        break;
                    }
                }
                catch (AIGuardrailBlockedException)
                {
                    recorder.Blocked();
                    throw;
                }

                recorder.Add(updates.Current);
                yield return updates.Current;
            }
        }
    }
}
