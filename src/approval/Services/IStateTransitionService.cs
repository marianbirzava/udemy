using ApprovalWorkflow.Models;

namespace ApprovalWorkflow.Services;

public interface IStateTransitionService<TState>
    where TState : struct, Enum
{
    int MaximumCommentLength { get; }

    IReadOnlyList<ConfiguredStateTransition<TState>> GetPossibleTransitions(TState currentState);
}
