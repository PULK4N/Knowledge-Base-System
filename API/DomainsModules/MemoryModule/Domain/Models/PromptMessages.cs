namespace MemoryModule.Domain.Models;

/// <summary>
/// The readable text of one hook record of a prompt. Role is
/// <see cref="PromptHookMessageRoles.Hook"/> with empty text when the hook
/// carries no conversation text and no attachments.
/// </summary>
public sealed record PromptHookText(
    int HookIndex,
    PromptHookRecord Hook,
    string Role,
    string Text
);

/// <summary>
/// Builds the conversation text of a prompt, one entry per hook record, with
/// attachment links placed in the user text. Shared by the conversation
/// projection and the queries that read the aggregate state, so both show the
/// same text.
/// </summary>
public static class PromptMessages
{
    private const string UserPromptSubmit = "UserPromptSubmit";

    public static List<PromptHookText> Build(ChatPrompt prompt)
    {
        var messages = prompt.PromptHookRecords
            .Select(hook => PromptHookPayload.Find(hook.Payload)
                ?? (prompt.Attachments.Count > 0
                    && hook.HookEventName == UserPromptSubmit
                    ? new PromptHookMessage(PromptHookMessageRoles.User, string.Empty)
                    : null))
            .ToList();
        var firstUserMessageIndex = messages.FindIndex(
            message => message?.Role == PromptHookMessageRoles.User
        );

        var texts = new List<PromptHookText>(prompt.PromptHookRecords.Count);
        var userMessageIndex = -1;
        for (var hookIndex = 0; hookIndex < prompt.PromptHookRecords.Count; hookIndex++)
        {
            var hook = prompt.PromptHookRecords[hookIndex];
            if (hook.HookEventName == UserPromptSubmit)
                userMessageIndex++;

            var message = messages[hookIndex];
            texts.Add(
                new PromptHookText(
                    hookIndex,
                    hook,
                    message?.Role ?? PromptHookMessageRoles.Hook,
                    ToText(
                        prompt,
                        message,
                        hookIndex == firstUserMessageIndex,
                        userMessageIndex
                    )
                )
            );
        }

        return texts;
    }

    private static string ToText(
        ChatPrompt prompt,
        PromptHookMessage? message,
        bool isFirstUserMessage,
        int userMessageIndex
    )
    {
        var text = message?.Text ?? string.Empty;
        if (message?.Role != PromptHookMessageRoles.User)
            return text;

        text = MemoryAttachmentLinks.Apply(
            text,
            prompt.Attachments.Where(attachment => attachment.UserMessageIndex is null).ToList(),
            isFirstUserMessage
        );

        return MemoryAttachmentLinks.Apply(
            text,
            prompt.Attachments.Where(attachment => attachment.UserMessageIndex == userMessageIndex).ToList(),
            true
        );
    }
}
