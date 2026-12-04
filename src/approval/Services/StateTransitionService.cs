using System.Collections.ObjectModel;
using ApprovalWorkflow.Data.Models;
using ApprovalWorkflow.Models;

namespace ApprovalWorkflow.Services;

public sealed class StateTransitionService<TState> : IStateTransitionService<TState>
    where TState : struct, Enum
{
    private readonly IReadOnlyDictionary<TState, IReadOnlyList<ConfiguredStateTransition<TState>>> _transitionsByState;

    public StateTransitionService(StateTransitionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.MaximumCommentLength is < 1 or > 2000)
        {
            throw new InvalidOperationException("MaximumCommentLength must be between 1 and 2000.");
        }

        MaximumCommentLength = options.MaximumCommentLength;
        if (options.Transitions is not { Count: > 0 })
        {
            throw new InvalidOperationException("At least one transition must be configured.");
        }

        var transitionsByState = new Dictionary<TState, List<ConfiguredStateTransition<TState>>>();

        foreach (var definition in options.Transitions)
        {
            if (definition is null)
            {
                throw new InvalidOperationException("State transition definitions cannot be null.");
            }

            var from = ParseState(definition.From, nameof(definition.From));
            var to = ParseState(definition.To, nameof(definition.To));

            if (!Enum.IsDefined(definition.Action))
            {
                throw new InvalidOperationException(
                    $"Transition action value '{definition.Action}' is not a named {nameof(QuoteAction)} value.");
            }

            if (definition.AllowedRoles is null ||
                definition.AllowedRoles.Count == 0 ||
                definition.AllowedRoles.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidOperationException(
                    $"Transition '{definition.Action}' must define at least one allowed role.");
            }

            if (!transitionsByState.TryGetValue(from, out var stateTransitions))
            {
                stateTransitions = [];
                transitionsByState.Add(from, stateTransitions);
            }

            if (stateTransitions.Any(transition =>
                    transition.Action == definition.Action &&
                    transition.To.Equals(to)))
            {
                throw new InvalidOperationException(
                    $"Duplicate transition for state '{definition.From}', action '{definition.Action}', and target '{definition.To}'.");
            }

            stateTransitions.Add(new ConfiguredStateTransition<TState>(
                from,
                to,
                definition.Action,
                Array.AsReadOnly(definition.AllowedRoles.ToArray()),
                definition.RequiresComment));
        }

        _transitionsByState = new ReadOnlyDictionary<TState, IReadOnlyList<ConfiguredStateTransition<TState>>>(
            transitionsByState.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyList<ConfiguredStateTransition<TState>>)
                    Array.AsReadOnly(pair.Value.ToArray())));
    }

    public int MaximumCommentLength { get; }

    public IReadOnlyList<ConfiguredStateTransition<TState>> GetPossibleTransitions(TState currentState) =>
        _transitionsByState.TryGetValue(currentState, out var transitions)
            ? transitions
            : Array.Empty<ConfiguredStateTransition<TState>>();

    private static TState ParseState(string value, string propertyName)
    {
        if (!Enum.TryParse<TState>(value, ignoreCase: false, out var state) ||
            !Enum.IsDefined(state) ||
            Enum.GetName(state) != value)
        {
            throw new InvalidOperationException(
                $"Transition {propertyName} value '{value}' is not a named {typeof(TState).Name} value.");
        }

        return state;
    }
}
