namespace Brain.Application.Conversations;

public sealed class ConversationService(IConversationStore store)
{
    public async Task<ConversationTopic> AddUserMessageAsync(string conversationId, Guid workspaceId, string projectId, string content, string taskId, CancellationToken ct = default)
    {
        ValidateScope(workspaceId, projectId);
        if (string.IsNullOrWhiteSpace(conversationId) || string.IsNullOrWhiteSpace(content)) throw new ArgumentException("conversationId and content are required.");
        var topic = await store.EnsureTopicAsync(conversationId.Trim(), workspaceId, projectId.Trim(), content.Trim(), ct);
        await store.AppendMessageAsync(topic.Id, workspaceId, projectId.Trim(), "user", content.Trim(), taskId, ct);
        return topic;
    }

    public async Task AddAssistantMessageAsync(string conversationId, Guid workspaceId, string projectId, string content, string taskId, CancellationToken ct = default)
    {
        ValidateScope(workspaceId, projectId);
        if (string.IsNullOrWhiteSpace(content)) return;
        await store.AppendMessageAsync(conversationId, workspaceId, projectId.Trim(), "assistant", content.Trim(), taskId, ct);
    }

    public Task<IReadOnlyList<ConversationTopic>> ListAsync(Guid workspaceId, string projectId, bool includeArchived = false, string? query = null, CancellationToken ct = default)
    { ValidateScope(workspaceId, projectId); return store.ListTopicsAsync(workspaceId, projectId.Trim(), includeArchived, query, ct); }

    public Task<IReadOnlyList<ConversationMessage>> MessagesAsync(string id, Guid workspaceId, string projectId, CancellationToken ct = default)
    { ValidateScope(workspaceId, projectId); return store.ListMessagesAsync(id, workspaceId, projectId.Trim(), ct); }

    public Task<ConversationTopic?> UpdateAsync(string id, Guid workspaceId, string projectId, string? title, bool? archived, CancellationToken ct = default)
    { ValidateScope(workspaceId, projectId); return store.UpdateTopicAsync(id, workspaceId, projectId.Trim(), title?.Trim(), archived, ct); }

    public static string AutoTitle(string content)
    {
        var line = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "Cuộc hội thoại mới";
        return line.Length <= 72 ? line : $"{line[..69]}...";
    }

    private static void ValidateScope(Guid workspaceId, string projectId)
    { if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId)) throw new ArgumentException("workspaceId and projectId are required."); }
}
