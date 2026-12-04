using System.Text.Json;

namespace ApprovalWorkflow.Data.Models;

public class Quote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Reference { get; set; } = string.Empty;
    public QuoteState State { get; set; } = QuoteState.Draft;

    public string RequesterId { get; set; } = string.Empty;
    public string? ReportingOrganizationId { get; set; }

    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? BusinessJustification { get; set; }
    public string? CategoryId { get; set; }
    public Dictionary<string, JsonElement> CategoryFields { get; set; } = [];

    public decimal? TotalAmount { get; set; }
    public string? CurrencyCode { get; set; }
    public decimal? EuroAmount { get; set; }
    public decimal? ExchangeRateToEuro { get; set; }
    public DateOnly? ExchangeRateDate { get; set; }

    public List<string> WatcherIds { get; set; } = [];
    public List<string> AttachmentIds { get; set; } = [];
    public List<string> ApprovalChainRoleCodes { get; set; } = [];

    public string? ProcessDefinitionVersionId { get; set; }
    public string? AuthorityMatrixVersionId { get; set; }
    public string? OriginalQuoteReference { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? SubmittedAt { get; set; }
}
