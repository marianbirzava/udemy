using ApprovalWorkflow.Database;
using ApprovalWorkflow.Data.Models;
using ApprovalWorkflow.Models;
using ApprovalWorkflow.Services;

namespace ApprovalWorkflow.Tests;

public class QuoteWorkflowServiceTests
{
    [Fact]
    public void ReviewerActionsAdvanceThroughConfiguredStateHandlersAndPersistTasksAndAudit()
    {
        using var database = new TemporaryQuoteDatabase();
        var quote = new Quote
        {
            Reference = "Q-300",
            RequesterId = "requester",
            ApprovalChainRoleCodes = ["Reviewer", "Reviewer"],
        };
        database.Repository.Create(quote);
        var workflow = CreateWorkflow(database.Repository);

        var submitted = workflow.ApplyAction(quote.Id, QuoteAction.Submit, "requester", [], null);
        Assert.True(submitted.Succeeded);
        Assert.Equal(QuoteState.InReview, submitted.Quote!.State);
        Assert.Equal(0, database.Repository.GetOpenTask(quote.Id)!.Sequence);

        var firstReview = workflow.ApplyAction(quote.Id, QuoteAction.Agree, "reviewer-1", ["Reviewer"], null);
        Assert.True(firstReview.Succeeded);
        Assert.Equal(QuoteState.InReview, firstReview.Quote!.State);
        Assert.Equal(1, database.Repository.GetOpenTask(quote.Id)!.Sequence);

        var finalReview = workflow.ApplyAction(quote.Id, QuoteAction.Agree, "reviewer-2", ["Reviewer"], null);
        Assert.True(finalReview.Succeeded);
        Assert.Equal(QuoteState.AwaitingApprover, finalReview.Quote!.State);
        Assert.Equal("Approver", database.Repository.GetOpenTask(quote.Id)!.RoleCode);
        Assert.Equal(3, database.Repository.GetAuditEvents(quote.Id).Count);
        Assert.All(database.Repository.GetAuditEvents(quote.Id), auditEvent => Assert.True(auditEvent.Succeeded));
    }

    [Fact]
    public void ApprovalCompletesCurrentTaskAndTerminalStatesRejectActions()
    {
        using var database = new TemporaryQuoteDatabase();
        var quote = new Quote
        {
            Reference = "Q-301",
            RequesterId = "requester",
        };
        database.Repository.Create(quote);
        var workflow = CreateWorkflow(database.Repository);

        var submitted = workflow.ApplyAction(quote.Id, QuoteAction.Submit, "requester", [], null);
        Assert.True(submitted.Succeeded);
        Assert.Equal(QuoteState.AwaitingApprover, submitted.Quote!.State);

        var approved = workflow.ApplyAction(quote.Id, QuoteAction.Approve, "approver", ["Approver"], null);
        Assert.True(approved.Succeeded);
        Assert.Equal(QuoteState.Approved, approved.Quote!.State);
        Assert.Null(database.Repository.GetOpenTask(quote.Id));

        var cancellation = workflow.ApplyAction(quote.Id, QuoteAction.Cancel, "requester", [], null);
        Assert.Equal(QuoteTransitionFailure.Conflict, cancellation.Failure);
        Assert.Equal(QuoteState.Approved, database.Repository.GetById(quote.Id)!.State);
        Assert.False(database.Repository.GetAuditEvents(quote.Id).Last().Succeeded);
    }

    [Fact]
    public void MissingRequiredCommentLeavesStateUnchangedAndWritesRejectedAuditEvent()
    {
        using var database = new TemporaryQuoteDatabase();
        var quote = new Quote
        {
            Reference = "Q-302",
            RequesterId = "requester",
        };
        database.Repository.Create(quote);
        var workflow = CreateWorkflow(database.Repository);

        var result = workflow.ApplyAction(quote.Id, QuoteAction.Cancel, "requester", [], "  ");

        Assert.Equal(QuoteTransitionFailure.InvalidRequest, result.Failure);
        Assert.Equal(QuoteState.Draft, database.Repository.GetById(quote.Id)!.State);
        var auditEvent = Assert.Single(database.Repository.GetAuditEvents(quote.Id));
        Assert.False(auditEvent.Succeeded);
        Assert.Equal(QuoteState.Draft, auditEvent.FromState);
        Assert.Null(auditEvent.ToState);
    }

    private static QuoteWorkflowService CreateWorkflow(SqliteQuoteRepository repository) =>
        new(repository, new StateTransitionService<QuoteState>(CreateTransitionOptions()), new QuoteStateHandlerResolver());

    private static StateTransitionOptions CreateTransitionOptions() =>
        new()
        {
            Transitions =
            [
                Transition(QuoteState.Draft, QuoteState.InReview, QuoteAction.Submit, "Requester"),
                Transition(QuoteState.Draft, QuoteState.AwaitingApprover, QuoteAction.Submit, "Requester"),
                Transition(QuoteState.Draft, QuoteState.Cancelled, QuoteAction.Cancel, "Requester", "Administrator", true),
                Transition(QuoteState.InReview, QuoteState.InReview, QuoteAction.Agree, "Reviewer"),
                Transition(QuoteState.InReview, QuoteState.AwaitingApprover, QuoteAction.Agree, "Reviewer"),
                Transition(QuoteState.InReview, QuoteState.SentBack, QuoteAction.Disagree, "Reviewer", requiresComment: true),
                Transition(QuoteState.InReview, QuoteState.Draft, QuoteAction.Recall, "Requester"),
                Transition(QuoteState.InReview, QuoteState.Cancelled, QuoteAction.Cancel, "Requester", "Administrator", true),
                Transition(QuoteState.SentBack, QuoteState.InReview, QuoteAction.Resubmit, "Requester"),
                Transition(QuoteState.SentBack, QuoteState.AwaitingApprover, QuoteAction.Resubmit, "Requester"),
                Transition(QuoteState.SentBack, QuoteState.Draft, QuoteAction.Recall, "Requester"),
                Transition(QuoteState.SentBack, QuoteState.Cancelled, QuoteAction.Cancel, "Requester", "Administrator", true),
                Transition(QuoteState.AwaitingApprover, QuoteState.Approved, QuoteAction.Approve, "Approver"),
                Transition(QuoteState.AwaitingApprover, QuoteState.Rejected, QuoteAction.Reject, "Approver", requiresComment: true),
                Transition(QuoteState.AwaitingApprover, QuoteState.Draft, QuoteAction.Recall, "Requester"),
                Transition(QuoteState.AwaitingApprover, QuoteState.Cancelled, QuoteAction.Cancel, "Requester", "Administrator", true),
            ],
        };

    private static StateTransitionDefinition Transition(
        QuoteState from,
        QuoteState to,
        QuoteAction action,
        string firstRole,
        string? secondRole = null,
        bool requiresComment = false) =>
        new()
        {
            From = from.ToString(),
            To = to.ToString(),
            Action = action,
            AllowedRoles = secondRole is null ? [firstRole] : [firstRole, secondRole],
            RequiresComment = requiresComment,
        };

    private sealed class TemporaryQuoteDatabase : IDisposable
    {
        private readonly string _directory;

        public TemporaryQuoteDatabase()
        {
            _directory = CreateDirectoryPath();
            Directory.CreateDirectory(_directory);
            Repository = new SqliteQuoteRepository(Path.Combine(_directory, "quotes.db"));
        }

        public SqliteQuoteRepository Repository { get; }

        public void Dispose()
        {
            Directory.Delete(_directory, recursive: true);
        }

        private static string CreateDirectoryPath() =>
            Path.Combine(Path.GetTempPath(), $"approval-workflow-tests-{Guid.NewGuid():N}");
    }
}
