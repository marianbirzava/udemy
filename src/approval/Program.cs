using System.Text.Json.Serialization;
using ApprovalWorkflow.Database;
using ApprovalWorkflow.Services;
using ApprovalWorkflow.Util;
using ApprovalWorkflow.Data.Models;
using Microsoft.AspNetCore.Authentication;
using ApprovalWorkflow.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("quote-state-transitions.json", optional: false, reloadOnChange: false);

var port = Environment.GetEnvironmentVariable("PORT") ?? "3000";
builder.WebHost.UseUrls($"http://localhost:{port}");

builder.Services.AddOptions<StateTransitionOptions>()
    .Bind(builder.Configuration.GetSection("QuoteStateTransitions"))
    .Validate(
        options => options.MaximumCommentLength is > 0 and <= 2000,
        "MaximumCommentLength must be between 1 and 2000.")
    .Validate(options => options.Transitions is { Count: > 0 }, "At least one transition must be configured.")
    .ValidateOnStart();
builder.Services.AddSingleton<StateTransitionOptions>(serviceProvider =>
    serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<StateTransitionOptions>>().Value);
builder.Services.AddSingleton<IStateTransitionService<QuoteState>, StateTransitionService<QuoteState>>();
builder.Services.AddSingleton<IQuoteStateHandlerResolver, QuoteStateHandlerResolver>();

var configuredDatabasePath = builder.Configuration["Database:Path"] ?? "../approval.Data/App_Data/approval.db";
var databasePath = Path.IsPathRooted(configuredDatabasePath)
    ? configuredDatabasePath
    : Path.Combine(builder.Environment.ContentRootPath, configuredDatabasePath);
builder.Services.AddSingleton(new SqliteQuoteRepository(databasePath));
builder.Services.AddSingleton<IQuoteWorkflowService, QuoteWorkflowService>();

builder.Services.AddAuthentication(DemoBearerAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, DemoBearerAuthenticationHandler>(
        DemoBearerAuthenticationHandler.SchemeName,
        _ => { });
builder.Services.AddAuthorization();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

const string corsPolicy = "ApprovalWorkflowCors";
builder.Services.AddCors(options =>
{
    options.AddPolicy(corsPolicy, policy =>
    {
        policy.AllowAnyOrigin()
              .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
              .WithHeaders("Origin", "X-Requested-With", "Content-Type", "Accept", "Authorization");
    });
});

var app = builder.Build();
_ = app.Services.GetRequiredService<IStateTransitionService<QuoteState>>();

app.UseCors(corsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
