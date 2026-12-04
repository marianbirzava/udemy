using ApprovalWorkflow.Data.Models;

namespace ApprovalWorkflow.Models;

public sealed class StateTransitionOptions
{
    public int MaximumCommentLength { get; set; } = 2000;
    public List<StateTransitionDefinition> Transitions { get; set; } = [];
}

public sealed class StateTransitionDefinition
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public QuoteAction Action { get; set; }
    public List<string> AllowedRoles { get; set; } = [];
    public bool RequiresComment { get; set; }
}

public sealed record ConfiguredStateTransition<TState>(
    TState From,
    TState To,
    QuoteAction Action,
    IReadOnlyList<string> AllowedRoles,
    bool RequiresComment)
    where TState : struct, Enum;
