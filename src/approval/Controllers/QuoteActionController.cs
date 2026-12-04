using System.Security.Claims;
using ApprovalWorkflow.Services;
using ApprovalWorkflow.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalWorkflow.Controllers;

[ApiController]
[Authorize]
[Route("api/quotes")]
public sealed class QuoteActionController(IQuoteWorkflowService workflow) : ControllerBase
{
    [HttpPost("{id:guid}/actions/submit")]
    public IActionResult Submit(Guid id) => ApplyAction(id, QuoteAction.Submit);

    [HttpPost("{id:guid}/actions/agree")]
    public IActionResult Agree(Guid id) => ApplyAction(id, QuoteAction.Agree);

    [HttpPost("{id:guid}/actions/disagree")]
    public IActionResult Disagree(Guid id) => ApplyAction(id, QuoteAction.Disagree);

    [HttpPost("{id:guid}/actions/resubmit")]
    public IActionResult Resubmit(Guid id) => ApplyAction(id, QuoteAction.Resubmit);

    [HttpPost("{id:guid}/actions/recall")]
    public IActionResult Recall(Guid id) => ApplyAction(id, QuoteAction.Recall);

    [HttpPost("{id:guid}/actions/cancel")]
    public IActionResult Cancel(Guid id) => ApplyAction(id, QuoteAction.Cancel);

    [HttpPost("{id:guid}/actions/approve")]
    public IActionResult Approve(Guid id) => ApplyAction(id, QuoteAction.Approve);

    [HttpPost("{id:guid}/actions/reject")]
    public IActionResult Reject(Guid id) => ApplyAction(id, QuoteAction.Reject);

    private IActionResult ApplyAction(Guid id, QuoteAction action)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actorId is null)
        {
            return Unauthorized(new
            {
                success = false,
                error = "Unauthorized",
                message = "Authenticated user identity is required",
            });
        }

        var actorRoles = User.FindAll(ClaimTypes.Role)
            .Select(claim => string.Equals(claim.Value, "admin", StringComparison.OrdinalIgnoreCase)
                ? "Administrator"
                : claim.Value)
            .ToArray();
        var result = workflow.ApplyAction(id, action, actorId, actorRoles, comment: null);

        if (result.Succeeded)
        {
            return Ok(new { success = true, data = result.Quote, message = result.Message });
        }

        var statusCode = result.Failure switch
        {
            QuoteTransitionFailure.NotFound => StatusCodes.Status404NotFound,
            QuoteTransitionFailure.Forbidden => StatusCodes.Status403Forbidden,
            QuoteTransitionFailure.InvalidAction or QuoteTransitionFailure.InvalidRequest => StatusCodes.Status400BadRequest,
            QuoteTransitionFailure.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };

        return StatusCode(statusCode, new
        {
            success = false,
            error = result.Failure.ToString(),
            message = result.Message,
        });
    }
}
