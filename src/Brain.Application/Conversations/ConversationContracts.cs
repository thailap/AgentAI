namespace Brain.Application.Conversations;

public sealed record ConversationTopic(string Id, Guid WorkspaceId, string ProjectId, string Title, bool Archived, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record ConversationMessage(string Id, string ConversationId, string Role, string Content, string? TaskId, long Sequence, DateTimeOffset CreatedAt);

public interface IConversationStore
{
    Task InitializeAsync(CancellationToken ct = default);
    Task<ConversationTopic> EnsureTopicAsync(string id, Guid workspaceId, string projectId, string firstMessage, CancellationToken ct = default);
    Task<IReadOnlyList<ConversationTopic>> ListTopicsAsync(Guid workspaceId, string projectId, bool includeArchived, string? query, CancellationToken ct = default);
    Task<ConversationTopic?> UpdateTopicAsync(string id, Guid workspaceId, string projectId, string? title, bool? archived, CancellationToken ct = default);
    Task<ConversationMessage> AppendMessageAsync(string conversationId, Guid workspaceId, string projectId, string role, string content, string? taskId, CancellationToken ct = default);
    Task<IReadOnlyList<ConversationMessage>> ListMessagesAsync(string conversationId, Guid workspaceId, string projectId, CancellationToken ct = default);
}
