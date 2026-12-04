namespace ApprovalWorkflow.Data.Models;

public sealed record QuoteAuditEvent(
    Guid Id,
    Guid QuoteId,
    string Action,
    QuoteState FromState,
    QuoteState? ToState,
    string ActorId,
    IReadOnlyList<string> ActorRoles,
    string? Comment,
    bool Succeeded,
    string? FailureReason,
    DateTimeOffset CreatedAt);
