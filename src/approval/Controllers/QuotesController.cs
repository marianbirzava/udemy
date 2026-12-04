using System.Security.Claims;
using ApprovalWorkflow.Database;
using ApprovalWorkflow.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalWorkflow.Controllers;

[ApiController]
[Authorize]
[Route("api/quotes")]
public sealed class QuotesController(SqliteQuoteRepository quotes) : ControllerBase
{
    [HttpGet]
    public IActionResult GetQuotes() =>
        Ok(new { success = true, data = quotes.GetAll(), message = "Quotes retrieved successfully" });

    [HttpGet("{id:guid}")]
    public IActionResult GetQuote(Guid id)
    {
        var quote = quotes.GetById(id);
        return quote is null
            ? NotFound(new { success = false, error = "Not found", message = $"Quote '{id}' was not found" })
            : Ok(new { success = true, data = quote, message = "Quote retrieved successfully" });
    }

    [HttpPost]
    public IActionResult CreateQuote([FromBody] Quote quote)
    {
        if (string.IsNullOrWhiteSpace(quote.Reference))
        {
            return BadRequest(new { success = false, error = "Bad request", message = "Quote reference is required" });
        }

        var requesterId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (requesterId is null)
        {
            return Unauthorized(new { success = false, error = "Unauthorized", message = "Authenticated user identity is required" });
        }

        var now = DateTimeOffset.UtcNow;
        quote.Id = Guid.NewGuid();
        quote.State = QuoteState.Draft;
        quote.RequesterId = requesterId;
        quote.CreatedAt = now;
        quote.UpdatedAt = now;
        quote.SubmittedAt = null;
        quote.ApprovalChainRoleCodes = [];
        quote.ProcessDefinitionVersionId = null;
        quote.AuthorityMatrixVersionId = null;
        quotes.Create(quote);

        return CreatedAtAction(
            nameof(GetQuote),
            new { id = quote.Id },
            new { success = true, data = quote, message = "Quote created successfully" });
    }

    [HttpPut("{id:guid}")]
    public IActionResult UpdateQuote(Guid id, [FromBody] Quote quote)
    {
        if (string.IsNullOrWhiteSpace(quote.Reference))
        {
            return BadRequest(new { success = false, error = "Bad request", message = "Quote reference is required" });
        }

        var existingQuote = quotes.GetById(id);
        if (existingQuote is null)
        {
            return NotFound(new { success = false, error = "Not found", message = $"Quote '{id}' was not found" });
        }

        quote.Id = existingQuote.Id;
        quote.State = existingQuote.State;
        quote.RequesterId = existingQuote.RequesterId;
        quote.CreatedAt = existingQuote.CreatedAt;
        quote.SubmittedAt = existingQuote.SubmittedAt;
        quote.UpdatedAt = DateTimeOffset.UtcNow;
        quote.ApprovalChainRoleCodes = existingQuote.ApprovalChainRoleCodes;
        quote.ProcessDefinitionVersionId = existingQuote.ProcessDefinitionVersionId;
        quote.AuthorityMatrixVersionId = existingQuote.AuthorityMatrixVersionId;

        if (!quotes.Update(quote))
        {
            return NotFound(new { success = false, error = "Not found", message = $"Quote '{id}' was not found" });
        }

        return Ok(new { success = true, data = quote, message = "Quote updated successfully" });
    }

    [HttpDelete("{id:guid}")]
    public IActionResult DeleteQuote(Guid id) =>
        quotes.Delete(id)
            ? Ok(new { success = true, message = "Quote deleted successfully" })
            : NotFound(new { success = false, error = "Not found", message = $"Quote '{id}' was not found" });
}
