using ApprovalWorkflow.Services;
using ApprovalWorkflow.Data.Models;
using ApprovalWorkflow.Models;

namespace ApprovalWorkflow.Tests;

public class StateTransitionServiceTests
{
    [Fact]
    public void GetPossibleTransitionsReturnsConfiguredActionsForCurrentState()
    {
        var service = new StateTransitionService<QuoteState>(new StateTransitionOptions
        {
            Transitions =
            [
                new StateTransitionDefinition
                {
                    From = nameof(QuoteState.Draft),
                    To = nameof(QuoteState.InReview),
                    Action = QuoteAction.Submit,
                    AllowedRoles = ["Requester"],
                },
                new StateTransitionDefinition
                {
                    From = nameof(QuoteState.Draft),
                    To = nameof(QuoteState.AwaitingApprover),
                    Action = QuoteAction.Submit,
                    AllowedRoles = ["Requester"],
                },
                new StateTransitionDefinition
                {
                    From = nameof(QuoteState.Draft),
                    To = nameof(QuoteState.Cancelled),
                    Action = QuoteAction.Cancel,
                    AllowedRoles = ["Requester", "Administrator"],
                    RequiresComment = true,
                },
            ],
        });

        var transitions = service.GetPossibleTransitions(QuoteState.Draft);

        Assert.Equal(3, transitions.Count);
        Assert.Equal(QuoteState.InReview, transitions[0].To);
        Assert.Equal(QuoteAction.Submit, transitions[0].Action);
        Assert.Equal(QuoteState.AwaitingApprover, transitions[1].To);
        Assert.Equal(["Requester", "Administrator"], transitions[2].AllowedRoles);
        Assert.True(transitions[2].RequiresComment);
        Assert.Equal(2000, service.MaximumCommentLength);
    }

    [Fact]
    public void ConstructorRejectsUnknownStateNames()
    {
        var options = new StateTransitionOptions
        {
            Transitions =
            [
                new StateTransitionDefinition
                {
                    From = "Submitted",
                    To = nameof(QuoteState.InReview),
                    Action = QuoteAction.Submit,
                    AllowedRoles = ["Requester"],
                },
            ],
        };

        Assert.Throws<InvalidOperationException>(() => new StateTransitionService<QuoteState>(options));
    }
}
