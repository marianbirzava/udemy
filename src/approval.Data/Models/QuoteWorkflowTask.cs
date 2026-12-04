namespace ApprovalWorkflow.Data.Models;

public enum QuoteWorkflowTaskStatus
{
    Open,
    Completed
}

public sealed record QuoteWorkflowTask(
    Guid Id,
    Guid QuoteId,
    string RoleCode,
    int Sequence,
    QuoteWorkflowTaskStatus Status,
    string? AssignedTo,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);
