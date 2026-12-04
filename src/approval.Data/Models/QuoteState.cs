namespace ApprovalWorkflow.Data.Models;

public enum QuoteState
{
    Draft,
    InReview,
    SentBack,
    AwaitingApprover,
    Approved,
    Rejected,
    Cancelled
}
