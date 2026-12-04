using ApprovalWorkflow.Data.Models;

namespace ApprovalWorkflow.Services;

public sealed class QuoteStateHandlerResolver : IQuoteStateHandlerResolver
{
    private readonly IReadOnlyDictionary<QuoteState, IQuoteStateHandler> _handlers =
        new IQuoteStateHandler[]
        {
            new DraftQuoteStateHandler(),
            new InReviewQuoteStateHandler(),
            new SentBackQuoteStateHandler(),
            new AwaitingApproverQuoteStateHandler(),
            new TerminalQuoteStateHandler(QuoteState.Approved),
            new TerminalQuoteStateHandler(QuoteState.Rejected),
            new TerminalQuoteStateHandler(QuoteState.Cancelled),
        }.ToDictionary(handler => handler.State);

    public IQuoteStateHandler Resolve(QuoteState state) =>
        _handlers.TryGetValue(state, out var handler)
            ? handler
            : throw new InvalidOperationException($"No quote state handler is registered for '{state}'.");
}

internal sealed class DraftQuoteStateHandler : IQuoteStateHandler
{
    public QuoteState State => QuoteState.Draft;

    public QuoteState? GetTargetState(Quote quote, QuoteAction action, QuoteWorkflowTask? openTask) =>
        action switch
        {
            QuoteAction.Submit => quote.ApprovalChainRoleCodes.Count > 0
                ? QuoteState.InReview
                : QuoteState.AwaitingApprover,
            QuoteAction.Cancel => QuoteState.Cancelled,
            _ => null,
        };
}

internal sealed class InReviewQuoteStateHandler : IQuoteStateHandler
{
    public QuoteState State => QuoteState.InReview;

    public QuoteState? GetTargetState(Quote quote, QuoteAction action, QuoteWorkflowTask? openTask) =>
        action switch
        {
            QuoteAction.Agree when openTask is not null =>
                openTask.Sequence + 1 < quote.ApprovalChainRoleCodes.Count
                    ? QuoteState.InReview
                    : QuoteState.AwaitingApprover,
            QuoteAction.Disagree => QuoteState.SentBack,
            QuoteAction.Recall => QuoteState.Draft,
            QuoteAction.Cancel => QuoteState.Cancelled,
            _ => null,
        };
}

internal sealed class SentBackQuoteStateHandler : IQuoteStateHandler
{
    public QuoteState State => QuoteState.SentBack;

    public QuoteState? GetTargetState(Quote quote, QuoteAction action, QuoteWorkflowTask? openTask) =>
        action switch
        {
            QuoteAction.Resubmit => quote.ApprovalChainRoleCodes.Count > 0
                ? QuoteState.InReview
                : QuoteState.AwaitingApprover,
            QuoteAction.Recall => QuoteState.Draft,
            QuoteAction.Cancel => QuoteState.Cancelled,
            _ => null,
        };
}

internal sealed class AwaitingApproverQuoteStateHandler : IQuoteStateHandler
{
    public QuoteState State => QuoteState.AwaitingApprover;

    public QuoteState? GetTargetState(Quote quote, QuoteAction action, QuoteWorkflowTask? openTask) =>
        action switch
        {
            QuoteAction.Approve => QuoteState.Approved,
            QuoteAction.Reject => QuoteState.Rejected,
            QuoteAction.Recall => QuoteState.Draft,
            QuoteAction.Cancel => QuoteState.Cancelled,
            _ => null,
        };
}

internal sealed class TerminalQuoteStateHandler(QuoteState state) : IQuoteStateHandler
{
    public QuoteState State { get; } = state;

    public QuoteState? GetTargetState(Quote quote, QuoteAction action, QuoteWorkflowTask? openTask) => null;
}
