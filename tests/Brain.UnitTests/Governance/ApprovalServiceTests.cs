using Brain.Application.Governance;
using Xunit;

namespace Brain.UnitTests.Governance;

public sealed class ApprovalServiceTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private const string ProjectId = "agentai";
    private const string NonCanonicalHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static string Hash(ApprovalActionType actionType, string target) => ApprovalActionHash.Compute(WorkspaceId, ProjectId, actionType, target);

    [Fact]
    public async Task Create_fails_closed_when_scope_or_action_hash_is_missing()
    {
        var service = new ApprovalService(new MemoryApprovalStore());

        var missingScope = await service.CreateAsync(new(
            Guid.Empty, ProjectId, "trace-1", "corr-1", ApprovalActionType.Skill,
            Hash(ApprovalActionType.Skill, "nanobot-skill"), "nanobot-skill", "human-owner", "Needs review", null, "request-1"));
        var missingHash = await service.CreateAsync(new(
            WorkspaceId, ProjectId, "trace-1", "corr-1", ApprovalActionType.Skill,
            "", "nanobot-skill", "human-owner", "Needs review", null, "request-2"));
        var unknownType = await service.CreateAsync(new(
            WorkspaceId, ProjectId, "trace-1", "corr-1", (ApprovalActionType)999,
            NonCanonicalHash, "nanobot-skill", "human-owner", "Needs review", null, "request-3"));

        Assert.False(missingScope.IsSuccess);
        Assert.Equal("approval_scope_required", missingScope.Error?.Code);
        Assert.False(missingHash.IsSuccess);
        Assert.Equal("approval_action_hash_required", missingHash.Error?.Code);
        Assert.False(unknownType.IsSuccess);
        Assert.Equal("approval_request_invalid", unknownType.Error?.Code);
    }

    [Fact]
    public async Task Create_is_idempotent_for_the_same_scoped_key()
    {
        var service = new ApprovalService(new MemoryApprovalStore());
        var command = new CreateApprovalRequest(
            WorkspaceId, ProjectId, "trace-1", "corr-1", ApprovalActionType.Mcp,
            Hash(ApprovalActionType.Mcp, "nanobot-mcp"), "nanobot-mcp", "human-owner", "Needs review", null, "request-1");

        var first = await service.CreateAsync(command);
        var duplicate = await service.CreateAsync(command);

        Assert.True(first.IsSuccess);
        Assert.True(duplicate.IsSuccess);
        Assert.Equal(first.Value!.Id, duplicate.Value!.Id);
        Assert.Equal(ApprovalStatus.Pending, duplicate.Value.Status);
    }

    [Fact]
    public async Task Create_rejects_a_client_hash_that_does_not_match_the_canonical_action()
    {
        var service = new ApprovalService(new MemoryApprovalStore());

        var result = await service.CreateAsync(new(
            WorkspaceId, ProjectId, "trace-canonical", null, ApprovalActionType.Skill,
            NonCanonicalHash, "nanobot-skill", "human-owner", "Needs review", null, "canonical-1"));

        Assert.False(result.IsSuccess);
        Assert.Equal("approval_action_hash_mismatch", result.Error?.Code);
    }

    [Fact]
    public async Task Create_rejects_reusing_an_idempotency_key_with_changed_audit_payload()
    {
        var service = new ApprovalService(new MemoryApprovalStore());
        var command = new CreateApprovalRequest(
            WorkspaceId, ProjectId, "trace-full", "corr-full", ApprovalActionType.Mcp,
            Hash(ApprovalActionType.Mcp, "nanobot-mcp"), "nanobot-mcp", "human-owner", "Needs review", "rollback-1", "request-full");

        var first = await service.CreateAsync(command);
        var conflict = await service.CreateAsync(command with { Actor = "other-actor" });

        Assert.True(first.IsSuccess);
        Assert.False(conflict.IsSuccess);
        Assert.Equal("approval_idempotency_conflict", conflict.Error?.Code);
    }

    [Fact]
    public async Task Decision_requires_the_matching_action_hash_and_valid_transition()
    {
        var service = new ApprovalService(new MemoryApprovalStore());
        var actionHash = Hash(ApprovalActionType.Code, "src/Brain.Api/Program.cs");
        var created = (await service.CreateAsync(new(
            WorkspaceId, ProjectId, "trace-2", "corr-2", ApprovalActionType.Code,
            actionHash, "src/Brain.Api/Program.cs", "astra", "Code mutation", "git:rollback-1", "request-2"))).Value!;

        var mismatch = await service.DecideAsync(new(
            created.Id, WorkspaceId, ProjectId, ApprovalStatus.Approved,
            "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
            "human-owner", "Reviewed", "git:rollback-1", "decision-1"));
        var approved = await service.DecideAsync(new(
            created.Id, WorkspaceId, ProjectId, ApprovalStatus.Approved,
            actionHash, "human-owner", "Reviewed", "git:rollback-1", "decision-2"));
        var secondDecision = await service.DecideAsync(new(
            created.Id, WorkspaceId, ProjectId, ApprovalStatus.Rejected,
            actionHash, "human-owner", "Changed mind", null, "decision-3"));

        Assert.False(mismatch.IsSuccess);
        Assert.Equal("approval_action_hash_mismatch", mismatch.Error?.Code);
        Assert.True(approved.IsSuccess);
        Assert.Equal(ApprovalStatus.Approved, approved.Value!.Status);
        Assert.False(secondDecision.IsSuccess);
        Assert.Equal("approval_invalid_transition", secondDecision.Error?.Code);
    }

    [Fact]
    public async Task Approved_request_can_only_be_revoked_with_an_append_only_decision()
    {
        var store = new MemoryApprovalStore();
        var service = new ApprovalService(store);
        var actionHash = Hash(ApprovalActionType.Deploy, "production");
        var created = (await service.CreateAsync(new(
            WorkspaceId, ProjectId, "trace-3", "corr-3", ApprovalActionType.Deploy,
            actionHash, "production", "astra", "Deployment", "release:42", "request-3"))).Value!;
        await service.DecideAsync(new(created.Id, WorkspaceId, ProjectId, ApprovalStatus.Approved, actionHash, "owner", "Approved", "release:42", "decision-4"));

        var revoked = await service.DecideAsync(new(created.Id, WorkspaceId, ProjectId, ApprovalStatus.Revoked, actionHash, "owner", "Rollback required", "release:42", "decision-5"));
        var detail = await service.GetAsync(WorkspaceId, ProjectId, created.Id);

        Assert.True(revoked.IsSuccess);
        Assert.Equal(ApprovalStatus.Revoked, revoked.Value!.Status);
        Assert.Equal(2, detail.Value!.Decisions.Count);
        Assert.Equal([ApprovalStatus.Approved, ApprovalStatus.Revoked], detail.Value.Decisions.Select(x => x.Status));
    }

    [Fact]
    public async Task Decision_rejects_reusing_an_idempotency_key_with_changed_audit_payload()
    {
        var service = new ApprovalService(new MemoryApprovalStore());
        var actionHash = Hash(ApprovalActionType.Code, "src/Brain.Api/Program.cs");
        var created = (await service.CreateAsync(new(
            WorkspaceId, ProjectId, "trace-decision", null, ApprovalActionType.Code,
            actionHash, "src/Brain.Api/Program.cs", "astra", "Code mutation", null, "request-decision"))).Value!;
        var command = new DecideApprovalRequest(
            created.Id, WorkspaceId, ProjectId, ApprovalStatus.Approved, actionHash,
            "human-owner", "Reviewed", "git:rollback-1", "decision-full");

        var first = await service.DecideAsync(command);
        var conflict = await service.DecideAsync(command with { Reason = "Changed reason" });

        Assert.True(first.IsSuccess);
        Assert.False(conflict.IsSuccess);
        Assert.Equal("approval_idempotency_conflict", conflict.Error?.Code);
    }

    [Theory]
    [InlineData(ApprovalActionType.Permission)]
    [InlineData(ApprovalActionType.Skill)]
    [InlineData(ApprovalActionType.Mcp)]
    [InlineData(ApprovalActionType.Dependency)]
    [InlineData(ApprovalActionType.Code)]
    [InlineData(ApprovalActionType.Deploy)]
    public async Task Sensitive_action_is_authorized_only_by_an_approved_matching_hash(ApprovalActionType actionType)
    {
        var service = new ApprovalService(new MemoryApprovalStore());
        var actionHash = Hash(actionType, "sensitive-target");
        var created = (await service.CreateAsync(new(
            WorkspaceId, ProjectId, "trace-auth", null, actionType, actionHash,
            "sensitive-target", "astra", "Approval gate", null, $"request-{actionType}"))).Value!;

        Assert.False(await service.IsApprovedAsync(WorkspaceId, ProjectId, actionType, "sensitive-target", actionHash));
        Assert.False(await service.IsApprovedAsync(WorkspaceId, ProjectId, actionType, "different-target", actionHash));

        await service.DecideAsync(new(created.Id, WorkspaceId, ProjectId, ApprovalStatus.Approved, actionHash, "owner", "Approved", null, $"decision-{actionType}"));

        Assert.True(await service.IsApprovedAsync(WorkspaceId, ProjectId, actionType, "sensitive-target", actionHash));
    }

    private sealed class MemoryApprovalStore : IApprovalStore
    {
        private readonly List<ApprovalRequest> requests = [];
        private readonly List<ApprovalDecision> decisions = [];

        public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<ApprovalRequest> CreateAsync(ApprovalRequestDraft draft, CancellationToken ct = default)
        {
            var existing = requests.SingleOrDefault(x => x.WorkspaceId == draft.WorkspaceId && x.ProjectId == draft.ProjectId && x.IdempotencyKey == draft.IdempotencyKey);
            if (existing is not null) return Task.FromResult(existing);
            var created = ApprovalRequest.Create(draft);
            requests.Add(created);
            return Task.FromResult(created);
        }

        public Task<ApprovalRequest?> GetAsync(Guid workspaceId, string projectId, string id, CancellationToken ct = default) =>
            Task.FromResult(requests.SingleOrDefault(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId && x.Id == id));

        public Task<IReadOnlyList<ApprovalRequest>> ListAsync(Guid workspaceId, string projectId, ApprovalStatus? status = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ApprovalRequest>>(requests.Where(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId && (!status.HasValue || x.Status == status)).ToList());

        public Task<ApprovalDecisionResult> DecideAsync(ApprovalDecisionDraft draft, CancellationToken ct = default)
        {
            var request = requests.Single(x => x.Id == draft.ApprovalRequestId && x.WorkspaceId == draft.WorkspaceId && x.ProjectId == draft.ProjectId);
            var duplicate = decisions.SingleOrDefault(x => x.ApprovalRequestId == request.Id && x.IdempotencyKey == draft.IdempotencyKey);
            if (duplicate is not null) return Task.FromResult(new ApprovalDecisionResult(request, duplicate));
            var decision = ApprovalDecision.Create(draft);
            decisions.Add(decision);
            var updated = request with { Status = draft.Status, UpdatedAt = decision.DecidedAt };
            requests[requests.IndexOf(request)] = updated;
            return Task.FromResult(new ApprovalDecisionResult(updated, decision));
        }

        public Task<IReadOnlyList<ApprovalDecision>> ListDecisionsAsync(Guid workspaceId, string projectId, string approvalRequestId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ApprovalDecision>>(decisions.Where(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId && x.ApprovalRequestId == approvalRequestId).ToList());
    }
}
