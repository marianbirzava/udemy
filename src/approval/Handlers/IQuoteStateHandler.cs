

using ApprovalWorkflow.Data.Models;

namespace ApprovalWorkflow.Services;

public interface IQuoteStateHandler
{
    QuoteState State { get; }

    QuoteState? GetTargetState(Quote quote, QuoteAction action, QuoteWorkflowTask? openTask);
}

public interface IQuoteStateHandlerResolver
{
    IQuoteStateHandler Resolve(QuoteState state);
}
