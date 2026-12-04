using System.Text.Json;
using System.Text.Json.Serialization;
using ApprovalWorkflow.Database;
using ApprovalWorkflow.Data.Models;
using Microsoft.Data.Sqlite;

namespace ApprovalWorkflow.Tests;

public class SqliteQuoteRepositoryTests
{
    [Fact]
    public void QuotesCanBeCreatedReadUpdatedAndDeletedAcrossDatabaseInstances()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"approval-workflow-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "quotes.db");

        try
        {
            var repository = new SqliteQuoteRepository(databasePath);
            var createdAt = new DateTimeOffset(2026, 12, 3, 10, 30, 0, TimeSpan.FromHours(2)).AddTicks(1234567);
            var quote = new Quote
            {
                Reference = "Q-100",
                State = QuoteState.InReview,
                RequesterId = "user",
                ReportingOrganizationId = "org-1",
                Title = "Initial title",
                Description = "Quote description",
                BusinessJustification = "Business justification",
                CategoryId = "software",
                CategoryFields = new Dictionary<string, JsonElement>
                {
                    ["region"] = JsonSerializer.SerializeToElement("EMEA"),
                },
                TotalAmount = 125.50m,
                CurrencyCode = "EUR",
                EuroAmount = 125.50m,
                ExchangeRateToEuro = 1.0m,
                ExchangeRateDate = new DateOnly(2026, 12, 2),
                WatcherIds = ["watcher-1"],
                AttachmentIds = ["attachment-1"],
                ApprovalChainRoleCodes = ["manager", "finance"],
                ProcessDefinitionVersionId = "process-v1",
                AuthorityMatrixVersionId = "authority-v1",
                OriginalQuoteReference = "Q-099",
                CreatedAt = createdAt,
                UpdatedAt = createdAt.AddMinutes(2),
                SubmittedAt = createdAt.AddMinutes(1),
            };

            repository.Create(quote);
            var storedQuote = Assert.IsType<Quote>(repository.GetById(quote.Id));
            Assert.Equal(quote.Reference, storedQuote.Reference);
            Assert.Equal(quote.State, storedQuote.State);
            Assert.Equal(quote.RequesterId, storedQuote.RequesterId);
            Assert.Equal(quote.ReportingOrganizationId, storedQuote.ReportingOrganizationId);
            Assert.Equal(quote.Description, storedQuote.Description);
            Assert.Equal(quote.BusinessJustification, storedQuote.BusinessJustification);
            Assert.Equal(quote.CategoryId, storedQuote.CategoryId);
            Assert.Equal("EMEA", storedQuote.CategoryFields["region"].GetString());
            Assert.Equal(quote.TotalAmount, storedQuote.TotalAmount);
            Assert.Equal(quote.CurrencyCode, storedQuote.CurrencyCode);
            Assert.Equal(quote.EuroAmount, storedQuote.EuroAmount);
            Assert.Equal(quote.ExchangeRateToEuro, storedQuote.ExchangeRateToEuro);
            Assert.Equal(quote.ExchangeRateDate, storedQuote.ExchangeRateDate);
            Assert.Equal(quote.WatcherIds, storedQuote.WatcherIds);
            Assert.Equal(quote.AttachmentIds, storedQuote.AttachmentIds);
            Assert.Equal(quote.ApprovalChainRoleCodes, storedQuote.ApprovalChainRoleCodes);
            Assert.Equal(quote.ProcessDefinitionVersionId, storedQuote.ProcessDefinitionVersionId);
            Assert.Equal(quote.AuthorityMatrixVersionId, storedQuote.AuthorityMatrixVersionId);
            Assert.Equal(quote.OriginalQuoteReference, storedQuote.OriginalQuoteReference);
            Assert.Equal(quote.CreatedAt, storedQuote.CreatedAt);
            Assert.Equal(quote.UpdatedAt, storedQuote.UpdatedAt);
            Assert.Equal(quote.SubmittedAt, storedQuote.SubmittedAt);

            storedQuote.Title = "Updated title";
            Assert.True(repository.Update(storedQuote));

            var reopenedRepository = new SqliteQuoteRepository(databasePath);
            var updatedQuote = Assert.IsType<Quote>(reopenedRepository.GetById(quote.Id));
            Assert.Equal("Updated title", updatedQuote.Title);
            Assert.Single(reopenedRepository.GetAll());

            Assert.True(reopenedRepository.Delete(quote.Id));
            Assert.Null(reopenedRepository.GetById(quote.Id));
            Assert.False(reopenedRepository.Delete(quote.Id));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void InitializationCreatesColumnsForQuoteProperties()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"approval-workflow-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "quotes.db");

        try
        {
            _ = new SqliteQuoteRepository(databasePath);
            using var connection = OpenConnection(databasePath);
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_info(quotes);";
            using var reader = command.ExecuteReader();

            var columnNames = new List<string>();
            while (reader.Read())
            {
                columnNames.Add(reader.GetString(1));
            }

            Assert.Equal(
                [
                    "id",
                    "reference",
                    "state",
                    "requester_id",
                    "reporting_organization_id",
                    "title",
                    "description",
                    "business_justification",
                    "category_id",
                    "category_fields",
                    "total_amount",
                    "currency_code",
                    "euro_amount",
                    "exchange_rate_to_euro",
                    "exchange_rate_date",
                    "watcher_ids",
                    "attachment_ids",
                    "approval_chain_role_codes",
                    "process_definition_version_id",
                    "authority_matrix_version_id",
                    "original_quote_reference",
                    "created_at",
                    "updated_at",
                    "submitted_at",
                ],
                columnNames);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void InitializationMigratesQuotesFromPayloadSchema()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"approval-workflow-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "quotes.db");
        var quote = new Quote
        {
            Reference = "Q-legacy",
            State = QuoteState.Approved,
            RequesterId = "legacy-user",
            Title = "Legacy quote",
            WatcherIds = ["watcher-legacy"],
        };

        try
        {
            using (var connection = OpenConnection(databasePath))
            {
                using var createCommand = connection.CreateCommand();
                createCommand.CommandText = """
                    CREATE TABLE quotes (
                        id TEXT PRIMARY KEY NOT NULL,
                        payload TEXT NOT NULL
                    );
                    """;
                createCommand.ExecuteNonQuery();

                using var insertCommand = connection.CreateCommand();
                insertCommand.CommandText = "INSERT INTO quotes (id, payload) VALUES ($id, $payload);";
                insertCommand.Parameters.AddWithValue("$id", quote.Id.ToString("D"));
                insertCommand.Parameters.AddWithValue(
                    "$payload",
                    JsonSerializer.Serialize(quote, new JsonSerializerOptions
                    {
                        Converters = { new JsonStringEnumConverter() },
                    }));
                insertCommand.ExecuteNonQuery();
            }

            var repository = new SqliteQuoteRepository(databasePath);
            var migratedQuote = Assert.IsType<Quote>(repository.GetById(quote.Id));

            Assert.Equal("Q-legacy", migratedQuote.Reference);
            Assert.Equal(QuoteState.Approved, migratedQuote.State);
            Assert.Equal("legacy-user", migratedQuote.RequesterId);
            Assert.Equal("Legacy quote", migratedQuote.Title);
            Assert.Equal(["watcher-legacy"], migratedQuote.WatcherIds);

            using var migratedConnection = OpenConnection(databasePath);
            using var schemaCommand = migratedConnection.CreateCommand();
            schemaCommand.CommandText = "PRAGMA table_info(quotes);";
            using var schemaReader = schemaCommand.ExecuteReader();
            var migratedColumnNames = new List<string>();
            while (schemaReader.Read())
            {
                migratedColumnNames.Add(schemaReader.GetString(1));
            }

            Assert.Contains("reference", migratedColumnNames);
            Assert.DoesNotContain("payload", migratedColumnNames);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SqliteConnection OpenConnection(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
        }.ToString());
        connection.Open();
        return connection;
    }
}
