using ApprovalWorkflow.Data.Models;
using ApprovalWorkflow.Database;

namespace ApprovalWorkflow.Services;

public sealed class QuoteWorkflowService(
    SqliteQuoteRepository quotes,
    IStateTransitionService<QuoteState> transitions,
    IQuoteStateHandlerResolver stateHandlers) : IQuoteWorkflowService
{
    public QuoteTransitionResult ApplyAction(
        Guid quoteId,
        QuoteAction action,
        string actorId,
        IReadOnlyList<string> actorRoles,
        string? comment)
    {
        ArgumentNullException.ThrowIfNull(actorRoles);

        var quote = quotes.GetById(quoteId);
        if (quote is null)
        {
            return Failure(QuoteTransitionFailure.NotFound, "Quote was not found");
        }

        var roles = actorRoles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (string.Equals(quote.RequesterId, actorId, StringComparison.Ordinal))
        {
            AddRole(roles, "Requester");
        }

        var actionName = Enum.IsDefined(action) ? action.ToString() : ((int)action).ToString();
        if (!Enum.IsDefined(action))
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.InvalidRequest,
                "Unknown quote action");
        }

        var openTask = quotes.GetOpenTask(quote.Id);
        if (action is QuoteAction.Agree or QuoteAction.Disagree &&
            (openTask is null ||
             openTask.Sequence < 0 ||
             openTask.Sequence >= quote.ApprovalChainRoleCodes.Count ||
             !string.Equals(
                 quote.ApprovalChainRoleCodes[openTask.Sequence],
                 openTask.RoleCode,
                 StringComparison.OrdinalIgnoreCase)))
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.Conflict,
                "The quote's active reviewer task does not match its approval route");
        }

        var target = stateHandlers.Resolve(quote.State).GetTargetState(quote, action, openTask);
        var configuredTransitions = transitions.GetPossibleTransitions(quote.State)
            .Where(transition => transition.Action == action)
            .ToArray();
        var selectedTransition = target is null
            ? null
            : configuredTransitions.FirstOrDefault(transition => transition.To == target);

        if (selectedTransition is null)
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.Conflict,
                $"Action '{actionName}' is not valid from state '{quote.State}'");
        }

        if (!selectedTransition.AllowedRoles.Any(role => roles.Contains(role, StringComparer.OrdinalIgnoreCase)))
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.Forbidden,
                "The actor is not authorized to perform this action");
        }

        if (RequiresOpenTask(action) && openTask is null)
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.Conflict,
                "There is no open workflow task for this action");
        }

        if (openTask is not null &&
            RequiresOpenTask(action) &&
            !roles.Contains(openTask.RoleCode, StringComparer.OrdinalIgnoreCase))
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.Forbidden,
                "The actor does not hold the role for the open workflow task");
        }

        if (selectedTransition.RequiresComment && string.IsNullOrWhiteSpace(comment))
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.InvalidRequest,
                "A comment is required for this action");
        }

        if (comment is { Length: var commentLength } && commentLength > transitions.MaximumCommentLength)
        {
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.InvalidRequest,
                $"Comments cannot exceed {transitions.MaximumCommentLength} characters");
        }

        var fromState = quote.State;
        var originalUpdatedAt = quote.UpdatedAt;
        var originalSubmittedAt = quote.SubmittedAt;
        var targetState = selectedTransition.To;
        quote.State = targetState;
        var now = DateTimeOffset.UtcNow;
        quote.UpdatedAt = now > originalUpdatedAt ? now : originalUpdatedAt.AddTicks(1);
        if (action is QuoteAction.Submit or QuoteAction.Resubmit)
        {
            quote.SubmittedAt = quote.UpdatedAt;
        }

        var nextTask = CreateNextTask(quote, action, openTask, targetState, quote.UpdatedAt);
        if (!quotes.ApplyTransition(
                quote,
                fromState,
                originalUpdatedAt,
                actionName,
                actorId,
                roles,
                comment,
                nextTask))
        {
            quote.State = fromState;
            quote.UpdatedAt = originalUpdatedAt;
            quote.SubmittedAt = originalSubmittedAt;
            return Reject(
                quote,
                actionName,
                actorId,
                roles,
                comment,
                QuoteTransitionFailure.Conflict,
                "Quote changed while the action was being processed; reload and retry");
        }

        return new QuoteTransitionResult(quote, null, $"Quote action '{actionName}' applied successfully");
    }

    private QuoteTransitionResult Reject(
        Quote quote,
        string action,
        string actorId,
        IReadOnlyList<string> roles,
        string? comment,
        QuoteTransitionFailure failure,
        string message)
    {
        quotes.RecordRejectedAction(quote, action, actorId, roles, comment, message);
        return Failure(failure, message);
    }

    private static QuoteWorkflowTask? CreateNextTask(
        Quote quote,
        QuoteAction action,
        QuoteWorkflowTask? openTask,
        QuoteState target,
        DateTimeOffset now)
    {
        if (target == QuoteState.InReview)
        {
            var sequence = action == QuoteAction.Agree
                ? openTask!.Sequence + 1
                : 0;
            return new QuoteWorkflowTask(
                Guid.NewGuid(),
                quote.Id,
                quote.ApprovalChainRoleCodes[sequence],
                sequence,
                QuoteWorkflowTaskStatus.Open,
                null,
                now,
                null);
        }

        if (target == QuoteState.AwaitingApprover)
        {
            return new QuoteWorkflowTask(
                Guid.NewGuid(),
                quote.Id,
                "Approver",
                quote.ApprovalChainRoleCodes.Count,
                QuoteWorkflowTaskStatus.Open,
                null,
                now,
                null);
        }

        return null;
    }

    private static bool RequiresOpenTask(QuoteAction action) =>
        action is QuoteAction.Agree or QuoteAction.Disagree or QuoteAction.Approve or QuoteAction.Reject;

    private static void AddRole(List<string> roles, string role)
    {
        if (!roles.Contains(role, StringComparer.OrdinalIgnoreCase))
        {
            roles.Add(role);
        }
    }

    private static QuoteTransitionResult Failure(QuoteTransitionFailure failure, string message) =>
        new(null, failure, message);
}
