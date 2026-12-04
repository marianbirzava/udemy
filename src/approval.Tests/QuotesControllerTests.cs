using System.Security.Claims;
using ApprovalWorkflow.Controllers;
using ApprovalWorkflow.Database;
using ApprovalWorkflow.Data.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalWorkflow.Tests;

public class QuotesControllerTests
{
    [Fact]
    public void CreateQuoteUsesAuthenticatedIdentityAndServerManagedWorkflowFields()
    {
        var directory = CreateTemporaryDirectory();

        try
        {
            var repository = new SqliteQuoteRepository(Path.Combine(directory, "quotes.db"));
            var controller = CreateController(repository);
            var quote = new Quote
            {
                Id = Guid.NewGuid(),
                Reference = "Q-100",
                State = QuoteState.Approved,
                RequesterId = "spoofed-user",
                ApprovalChainRoleCodes = ["Approver"],
                ProcessDefinitionVersionId = "spoofed-process",
                AuthorityMatrixVersionId = "spoofed-matrix",
            };
            var requestedId = quote.Id;

            var result = controller.CreateQuote(quote);

            Assert.IsType<CreatedAtActionResult>(result);
            var storedQuote = Assert.Single(repository.GetAll());
            Assert.NotEqual(requestedId, storedQuote.Id);
            Assert.Equal(QuoteState.Draft, storedQuote.State);
            Assert.Equal("user", storedQuote.RequesterId);
            Assert.Empty(storedQuote.ApprovalChainRoleCodes);
            Assert.Null(storedQuote.ProcessDefinitionVersionId);
            Assert.Null(storedQuote.AuthorityMatrixVersionId);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void UpdateQuotePreservesServerManagedWorkflowFields()
    {
        var directory = CreateTemporaryDirectory();

        try
        {
            var repository = new SqliteQuoteRepository(Path.Combine(directory, "quotes.db"));
            var existingQuote = new Quote
            {
                Reference = "Q-200",
                State = QuoteState.InReview,
                RequesterId = "user",
                ApprovalChainRoleCodes = ["Reviewer", "Approver"],
                ProcessDefinitionVersionId = "process-v1",
                AuthorityMatrixVersionId = "matrix-v1",
                SubmittedAt = DateTimeOffset.UtcNow,
            };
            repository.Create(existingQuote);
            var controller = CreateController(repository);
            var update = new Quote
            {
                Reference = "Q-200",
                State = QuoteState.Approved,
                RequesterId = "spoofed-user",
                ApprovalChainRoleCodes = ["Spoofed"],
                ProcessDefinitionVersionId = "spoofed-process",
                AuthorityMatrixVersionId = "spoofed-matrix",
                Title = "Updated quote",
            };

            var result = controller.UpdateQuote(existingQuote.Id, update);

            Assert.IsType<OkObjectResult>(result);
            var storedQuote = Assert.IsType<Quote>(repository.GetById(existingQuote.Id));
            Assert.Equal(QuoteState.InReview, storedQuote.State);
            Assert.Equal("user", storedQuote.RequesterId);
            Assert.Equal(["Reviewer", "Approver"], storedQuote.ApprovalChainRoleCodes);
            Assert.Equal("process-v1", storedQuote.ProcessDefinitionVersionId);
            Assert.Equal("matrix-v1", storedQuote.AuthorityMatrixVersionId);
            Assert.Equal(existingQuote.SubmittedAt, storedQuote.SubmittedAt);
            Assert.Equal("Updated quote", storedQuote.Title);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static QuotesController CreateController(SqliteQuoteRepository repository)
    {
        var controller = new QuotesController(repository);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, "user")],
                        "test")),
            },
        };
        return controller;
    }

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"approval-workflow-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
