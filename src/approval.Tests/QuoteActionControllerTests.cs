using System.Security.Claims;
using ApprovalWorkflow.Controllers;
using ApprovalWorkflow.Database;
using ApprovalWorkflow.Data.Models;
using ApprovalWorkflow.Models;
using ApprovalWorkflow.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalWorkflow.Tests;

public class QuoteActionControllerTests
{
    [Fact]
    public void SubmitAcceptsOnlyQuoteIdAndUsesWorkflowValidation()
    {
        using var database = new TemporaryQuoteDatabase();
        var quote = new Quote
        {
            Reference = "Q-400",
            RequesterId = "requester",
        };
        database.Repository.Create(quote);
        var controller = CreateController(database.Repository, "requester");

        var result = controller.Submit(quote.Id);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(QuoteState.AwaitingApprover, database.Repository.GetById(quote.Id)!.State);
    }

    [Fact]
    public void CancelWithoutCommentIsRejectedAndAudited()
    {
        using var database = new TemporaryQuoteDatabase();
        var quote = new Quote
        {
            Reference = "Q-401",
            RequesterId = "requester",
        };
        database.Repository.Create(quote);
        var controller = CreateController(database.Repository, "requester");

        var result = controller.Cancel(quote.Id);

        var badRequest = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
        Assert.Equal(QuoteState.Draft, database.Repository.GetById(quote.Id)!.State);
        Assert.False(database.Repository.GetAuditEvents(quote.Id).Last().Succeeded);
    }

    private static QuoteActionController CreateController(SqliteQuoteRepository repository, string actorId)
    {
        var transitions = new StateTransitionService<QuoteState>(new StateTransitionOptions
        {
            Transitions =
            [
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
        var workflow = new QuoteWorkflowService(
            repository,
            transitions,
            new QuoteStateHandlerResolver());
        var controller = new QuoteActionController(workflow)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            [new Claim(ClaimTypes.NameIdentifier, actorId)],
                            "test")),
                },
            },
        };
        return controller;
    }

    private sealed class TemporaryQuoteDatabase : IDisposable
    {
        private readonly string _directory =
            Path.Combine(Path.GetTempPath(), $"approval-workflow-tests-{Guid.NewGuid():N}");

        public TemporaryQuoteDatabase()
        {
            Directory.CreateDirectory(_directory);
            Repository = new SqliteQuoteRepository(Path.Combine(_directory, "quotes.db"));
        }

        public SqliteQuoteRepository Repository { get; }

        public void Dispose() => Directory.Delete(_directory, recursive: true);
    }
}
