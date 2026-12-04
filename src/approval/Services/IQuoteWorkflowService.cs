using ApprovalWorkflow.Data.Models;

namespace ApprovalWorkflow.Services;

public interface IQuoteWorkflowService
{
    QuoteTransitionResult ApplyAction(
        Guid quoteId,
        QuoteAction action,
        string actorId,
        IReadOnlyList<string> actorRoles,
        string? comment);
}

public enum QuoteTransitionFailure
{
    NotFound,
    InvalidAction,
    Forbidden,
    InvalidRequest,
    Conflict
}

public sealed record QuoteTransitionResult(
    Quote? Quote,
    QuoteTransitionFailure? Failure,
    string Message)
{
    public bool Succeeded => Failure is null;
}
