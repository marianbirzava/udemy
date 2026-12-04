using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApprovalWorkflow.Data.Models;
using Microsoft.Data.Sqlite;

namespace ApprovalWorkflow.Database;

public sealed class SqliteQuoteRepository
{
    private static readonly string[] QuoteColumns =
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
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _connectionString;

    public SqliteQuoteRepository(string databasePath)
    {
        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            ForeignKeys = true,
        }.ToString();

        using var connection = OpenConnection();
        InitializeDatabase(connection);
    }

    public IReadOnlyList<Quote> GetAll()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {string.Join(", ", QuoteColumns)} FROM quotes ORDER BY rowid;";

        using var reader = command.ExecuteReader();
        var quotes = new List<Quote>();
        while (reader.Read())
        {
            quotes.Add(ReadQuote(reader));
        }

        return quotes;
    }

    public Quote? GetById(Guid id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {string.Join(", ", QuoteColumns)} FROM quotes WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString("D"));

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadQuote(reader) : null;
    }

    public void Create(Quote quote)
    {
        ArgumentNullException.ThrowIfNull(quote);

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            INSERT INTO quotes ({string.Join(", ", QuoteColumns)})
            VALUES (
                $id, $reference, $state, $requester_id, $reporting_organization_id,
                $title, $description, $business_justification, $category_id, $category_fields,
                $total_amount, $currency_code, $euro_amount, $exchange_rate_to_euro,
                $exchange_rate_date, $watcher_ids, $attachment_ids, $approval_chain_role_codes,
                $process_definition_version_id, $authority_matrix_version_id, $original_quote_reference,
                $created_at, $updated_at, $submitted_at
            );
            """;
        AddQuoteParameters(command, quote);
        command.ExecuteNonQuery();
    }

    public bool Update(Quote quote)
    {
        ArgumentNullException.ThrowIfNull(quote);

        using var connection = OpenConnection();
        using var command = CreateUpdateCommand(connection, null, quote, null, null);
        return command.ExecuteNonQuery() > 0;
    }

    public QuoteWorkflowTask? GetOpenTask(Guid quoteId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, quote_id, role_code, sequence, status, assigned_to, created_at, completed_at
            FROM quote_workflow_tasks
            WHERE quote_id = $quote_id AND status = 'Open';
            """;
        command.Parameters.AddWithValue("$quote_id", quoteId.ToString("D"));

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public IReadOnlyList<QuoteWorkflowTask> GetTasks(Guid quoteId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, quote_id, role_code, sequence, status, assigned_to, created_at, completed_at
            FROM quote_workflow_tasks
            WHERE quote_id = $quote_id
            ORDER BY sequence, created_at;
            """;
        command.Parameters.AddWithValue("$quote_id", quoteId.ToString("D"));

        using var reader = command.ExecuteReader();
        var tasks = new List<QuoteWorkflowTask>();
        while (reader.Read())
        {
            tasks.Add(ReadTask(reader));
        }

        return tasks;
    }

    public IReadOnlyList<QuoteAuditEvent> GetAuditEvents(Guid quoteId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, quote_id, action, from_state, to_state, actor_id, actor_roles,
                   comment, succeeded, failure_reason, created_at
            FROM quote_audit_events
            WHERE quote_id = $quote_id
            ORDER BY created_at, rowid;
            """;
        command.Parameters.AddWithValue("$quote_id", quoteId.ToString("D"));

        using var reader = command.ExecuteReader();
        var events = new List<QuoteAuditEvent>();
        while (reader.Read())
        {
            events.Add(ReadAuditEvent(reader));
        }

        return events;
    }

    public bool ApplyTransition(
        Quote quote,
        QuoteState expectedState,
        DateTimeOffset expectedUpdatedAt,
        string action,
        string actorId,
        IReadOnlyList<string> actorRoles,
        string? comment,
        QuoteWorkflowTask? nextTask)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(actorRoles);

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using (var command = CreateUpdateCommand(
                   connection,
                   transaction,
                   quote,
                   expectedState,
                   expectedUpdatedAt))
        {
            if (command.ExecuteNonQuery() == 0)
            {
                return false;
            }
        }

        using (var closeTasks = connection.CreateCommand())
        {
            closeTasks.Transaction = transaction;
            closeTasks.CommandText = """
                UPDATE quote_workflow_tasks
                SET status = 'Completed', completed_at = $completed_at
                WHERE quote_id = $quote_id AND status = 'Open';
                """;
            closeTasks.Parameters.AddWithValue("$quote_id", quote.Id.ToString("D"));
            closeTasks.Parameters.AddWithValue("$completed_at", Format(quote.UpdatedAt)!);
            closeTasks.ExecuteNonQuery();
        }

        if (nextTask is not null)
        {
            InsertTask(connection, transaction, nextTask);
        }

        InsertAuditEvent(
            connection,
            transaction,
            new QuoteAuditEvent(
                Guid.NewGuid(),
                quote.Id,
                action,
                expectedState,
                quote.State,
                actorId,
                actorRoles,
                comment,
                true,
                null,
                quote.UpdatedAt));
        transaction.Commit();
        return true;
    }

    public void RecordRejectedAction(
        Quote quote,
        string action,
        string actorId,
        IReadOnlyList<string> actorRoles,
        string? comment,
        string failureReason)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(actorRoles);

        using var connection = OpenConnection();
        InsertAuditEvent(
            connection,
            null,
            new QuoteAuditEvent(
                Guid.NewGuid(),
                quote.Id,
                action,
                quote.State,
                null,
                actorId,
                actorRoles,
                comment,
                false,
                failureReason,
                DateTimeOffset.UtcNow));
    }

    public bool Delete(Guid id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM quotes WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        return command.ExecuteNonQuery() > 0;
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static void InitializeDatabase(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        var existingColumns = GetColumnNames(connection, transaction);

        if (existingColumns.Count == 0)
        {
            CreateQuotesTable(connection, transaction);
        }
        else if (existingColumns.Contains("payload", StringComparer.OrdinalIgnoreCase))
        {
            MigratePayloadSchema(connection, transaction);
        }
        else if (!new HashSet<string>(existingColumns, StringComparer.OrdinalIgnoreCase)
            .SetEquals(QuoteColumns))
        {
            throw new InvalidOperationException("The existing quotes table has an unsupported schema.");
        }

        CreateWorkflowTables(connection, transaction);
        transaction.Commit();
    }

    private static void CreateWorkflowTables(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS quote_workflow_tasks (
                id TEXT PRIMARY KEY NOT NULL,
                quote_id TEXT NOT NULL REFERENCES quotes(id) ON DELETE CASCADE,
                role_code TEXT NOT NULL,
                sequence INTEGER NOT NULL,
                status TEXT NOT NULL CHECK (status IN ('Open', 'Completed')),
                assigned_to TEXT,
                created_at TEXT NOT NULL,
                completed_at TEXT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS one_open_workflow_task_per_quote
                ON quote_workflow_tasks(quote_id) WHERE status = 'Open';
            CREATE TABLE IF NOT EXISTS quote_audit_events (
                id TEXT PRIMARY KEY NOT NULL,
                quote_id TEXT NOT NULL,
                action TEXT NOT NULL,
                from_state TEXT NOT NULL,
                to_state TEXT,
                actor_id TEXT NOT NULL,
                actor_roles TEXT NOT NULL,
                comment TEXT,
                succeeded INTEGER NOT NULL,
                failure_reason TEXT,
                created_at TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    private static List<string> GetColumnNames(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA table_info(quotes);";

        using var reader = command.ExecuteReader();
        var columnNames = new List<string>();
        while (reader.Read())
        {
            columnNames.Add(reader.GetString(1));
        }

        return columnNames;
    }

    private static void CreateQuotesTable(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE quotes (
                id TEXT PRIMARY KEY NOT NULL,
                reference TEXT NOT NULL,
                state TEXT NOT NULL CHECK (state IN (
                    'Draft', 'InReview', 'SentBack', 'AwaitingApprover',
                    'Approved', 'Rejected', 'Cancelled'
                )),
                requester_id TEXT NOT NULL,
                reporting_organization_id TEXT,
                title TEXT,
                description TEXT,
                business_justification TEXT,
                category_id TEXT,
                category_fields TEXT NOT NULL DEFAULT '{}',
                total_amount TEXT,
                currency_code TEXT,
                euro_amount TEXT,
                exchange_rate_to_euro TEXT,
                exchange_rate_date TEXT,
                watcher_ids TEXT NOT NULL DEFAULT '[]',
                attachment_ids TEXT NOT NULL DEFAULT '[]',
                approval_chain_role_codes TEXT NOT NULL DEFAULT '[]',
                process_definition_version_id TEXT,
                authority_matrix_version_id TEXT,
                original_quote_reference TEXT,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                submitted_at TEXT
            );
            """;
        command.ExecuteNonQuery();
    }

    private static void MigratePayloadSchema(SqliteConnection connection, SqliteTransaction transaction)
    {
        var quotes = new List<Quote>();
        using (var readCommand = connection.CreateCommand())
        {
            readCommand.Transaction = transaction;
            readCommand.CommandText = "SELECT id, payload FROM quotes ORDER BY rowid;";

            using var reader = readCommand.ExecuteReader();
            while (reader.Read())
            {
                var quote = Deserialize(reader.GetString(1));
                quote.Id = Guid.Parse(reader.GetString(0));
                quotes.Add(quote);
            }
        }

        using (var renameCommand = connection.CreateCommand())
        {
            renameCommand.Transaction = transaction;
            renameCommand.CommandText = "ALTER TABLE quotes RENAME TO quotes_payload_legacy;";
            renameCommand.ExecuteNonQuery();
        }

        CreateQuotesTable(connection, transaction);
        foreach (var quote in quotes)
        {
            InsertQuote(connection, transaction, quote);
        }

        using var dropCommand = connection.CreateCommand();
        dropCommand.Transaction = transaction;
        dropCommand.CommandText = "DROP TABLE quotes_payload_legacy;";
        dropCommand.ExecuteNonQuery();
    }

    private static void InsertQuote(SqliteConnection connection, SqliteTransaction transaction, Quote quote)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT INTO quotes ({string.Join(", ", QuoteColumns)})
            VALUES (
                $id, $reference, $state, $requester_id, $reporting_organization_id,
                $title, $description, $business_justification, $category_id, $category_fields,
                $total_amount, $currency_code, $euro_amount, $exchange_rate_to_euro,
                $exchange_rate_date, $watcher_ids, $attachment_ids, $approval_chain_role_codes,
                $process_definition_version_id, $authority_matrix_version_id, $original_quote_reference,
                $created_at, $updated_at, $submitted_at
            );
            """;
        AddQuoteParameters(command, quote);
        command.ExecuteNonQuery();
    }

    private static void AddQuoteParameters(SqliteCommand command, Quote quote)
    {
        command.Parameters.AddWithValue("$id", quote.Id.ToString("D"));
        command.Parameters.AddWithValue("$reference", quote.Reference);
        command.Parameters.AddWithValue("$state", quote.State.ToString());
        command.Parameters.AddWithValue("$requester_id", quote.RequesterId);
        AddNullableParameter(command, "$reporting_organization_id", quote.ReportingOrganizationId);
        AddNullableParameter(command, "$title", quote.Title);
        AddNullableParameter(command, "$description", quote.Description);
        AddNullableParameter(command, "$business_justification", quote.BusinessJustification);
        AddNullableParameter(command, "$category_id", quote.CategoryId);
        command.Parameters.AddWithValue("$category_fields", Serialize(quote.CategoryFields));
        AddNullableParameter(command, "$total_amount", Format(quote.TotalAmount));
        AddNullableParameter(command, "$currency_code", quote.CurrencyCode);
        AddNullableParameter(command, "$euro_amount", Format(quote.EuroAmount));
        AddNullableParameter(command, "$exchange_rate_to_euro", Format(quote.ExchangeRateToEuro));
        AddNullableParameter(command, "$exchange_rate_date", Format(quote.ExchangeRateDate));
        command.Parameters.AddWithValue("$watcher_ids", Serialize(quote.WatcherIds));
        command.Parameters.AddWithValue("$attachment_ids", Serialize(quote.AttachmentIds));
        command.Parameters.AddWithValue("$approval_chain_role_codes", Serialize(quote.ApprovalChainRoleCodes));
        AddNullableParameter(command, "$process_definition_version_id", quote.ProcessDefinitionVersionId);
        AddNullableParameter(command, "$authority_matrix_version_id", quote.AuthorityMatrixVersionId);
        AddNullableParameter(command, "$original_quote_reference", quote.OriginalQuoteReference);
        command.Parameters.AddWithValue("$created_at", quote.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$updated_at", quote.UpdatedAt.ToString("O", CultureInfo.InvariantCulture));
        AddNullableParameter(
            command,
            "$submitted_at",
            quote.SubmittedAt?.ToString("O", CultureInfo.InvariantCulture));
    }

    private static SqliteCommand CreateUpdateCommand(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        Quote quote,
        QuoteState? expectedState,
        DateTimeOffset? expectedUpdatedAt)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE quotes
            SET reference = $reference,
                state = $state,
                requester_id = $requester_id,
                reporting_organization_id = $reporting_organization_id,
                title = $title,
                description = $description,
                business_justification = $business_justification,
                category_id = $category_id,
                category_fields = $category_fields,
                total_amount = $total_amount,
                currency_code = $currency_code,
                euro_amount = $euro_amount,
                exchange_rate_to_euro = $exchange_rate_to_euro,
                exchange_rate_date = $exchange_rate_date,
                watcher_ids = $watcher_ids,
                attachment_ids = $attachment_ids,
                approval_chain_role_codes = $approval_chain_role_codes,
                process_definition_version_id = $process_definition_version_id,
                authority_matrix_version_id = $authority_matrix_version_id,
                original_quote_reference = $original_quote_reference,
                created_at = $created_at,
                updated_at = $updated_at,
                submitted_at = $submitted_at
            WHERE id = $id
                AND ($expected_state IS NULL OR state = $expected_state)
                AND ($expected_updated_at IS NULL OR updated_at = $expected_updated_at);
            """;
        AddQuoteParameters(command, quote);
        command.Parameters.AddWithValue(
            "$expected_state",
            expectedState is null ? (object)DBNull.Value : expectedState.Value.ToString());
        command.Parameters.AddWithValue(
            "$expected_updated_at",
            expectedUpdatedAt is null ? DBNull.Value : Format(expectedUpdatedAt.Value)!);
        return command;
    }

    private static void InsertTask(
        SqliteConnection connection,
        SqliteTransaction transaction,
        QuoteWorkflowTask task)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO quote_workflow_tasks (
                id, quote_id, role_code, sequence, status, assigned_to, created_at, completed_at
            )
            VALUES (
                $id, $quote_id, $role_code, $sequence, $status, $assigned_to, $created_at, $completed_at
            );
            """;
        command.Parameters.AddWithValue("$id", task.Id.ToString("D"));
        command.Parameters.AddWithValue("$quote_id", task.QuoteId.ToString("D"));
        command.Parameters.AddWithValue("$role_code", task.RoleCode);
        command.Parameters.AddWithValue("$sequence", task.Sequence);
        command.Parameters.AddWithValue("$status", task.Status.ToString());
        AddNullableParameter(command, "$assigned_to", task.AssignedTo);
        command.Parameters.AddWithValue("$created_at", Format(task.CreatedAt)!);
        AddNullableParameter(
            command,
            "$completed_at",
            task.CompletedAt is null ? null : Format(task.CompletedAt.Value));
        command.ExecuteNonQuery();
    }

    private static void InsertAuditEvent(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        QuoteAuditEvent auditEvent)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO quote_audit_events (
                id, quote_id, action, from_state, to_state, actor_id, actor_roles,
                comment, succeeded, failure_reason, created_at
            )
            VALUES (
                $id, $quote_id, $action, $from_state, $to_state, $actor_id, $actor_roles,
                $comment, $succeeded, $failure_reason, $created_at
            );
            """;
        command.Parameters.AddWithValue("$id", auditEvent.Id.ToString("D"));
        command.Parameters.AddWithValue("$quote_id", auditEvent.QuoteId.ToString("D"));
        command.Parameters.AddWithValue("$action", auditEvent.Action);
        command.Parameters.AddWithValue("$from_state", auditEvent.FromState.ToString());
        AddNullableParameter(command, "$to_state", auditEvent.ToState?.ToString());
        command.Parameters.AddWithValue("$actor_id", auditEvent.ActorId);
        command.Parameters.AddWithValue("$actor_roles", Serialize(auditEvent.ActorRoles));
        AddNullableParameter(command, "$comment", auditEvent.Comment);
        command.Parameters.AddWithValue("$succeeded", auditEvent.Succeeded);
        AddNullableParameter(command, "$failure_reason", auditEvent.FailureReason);
        command.Parameters.AddWithValue("$created_at", Format(auditEvent.CreatedAt)!);
        command.ExecuteNonQuery();
    }

    private static QuoteWorkflowTask ReadTask(SqliteDataReader reader) =>
        new(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            reader.GetString(2),
            reader.GetInt32(3),
            Enum.Parse<QuoteWorkflowTaskStatus>(reader.GetString(4)),
            ReadNullableString(reader, 5),
            DateTimeOffset.ParseExact(reader.GetString(6), "O", CultureInfo.InvariantCulture, DateTimeStyles.None),
            ReadNullableDateTimeOffset(reader, 7));

    private static QuoteAuditEvent ReadAuditEvent(SqliteDataReader reader) =>
        new(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            reader.GetString(2),
            Enum.Parse<QuoteState>(reader.GetString(3)),
            ReadNullableString(reader, 4) is { } toState ? Enum.Parse<QuoteState>(toState) : null,
            reader.GetString(5),
            DeserializeRequired<List<string>>(reader.GetString(6), "actor_roles"),
            ReadNullableString(reader, 7),
            reader.GetBoolean(8),
            ReadNullableString(reader, 9),
            DateTimeOffset.ParseExact(reader.GetString(10), "O", CultureInfo.InvariantCulture, DateTimeStyles.None));

    private static Quote ReadQuote(SqliteDataReader reader) =>
        new()
        {
            Id = Guid.Parse(reader.GetString(0)),
            Reference = reader.GetString(1),
            State = Enum.Parse<QuoteState>(reader.GetString(2)),
            RequesterId = reader.GetString(3),
            ReportingOrganizationId = ReadNullableString(reader, 4),
            Title = ReadNullableString(reader, 5),
            Description = ReadNullableString(reader, 6),
            BusinessJustification = ReadNullableString(reader, 7),
            CategoryId = ReadNullableString(reader, 8),
            CategoryFields = DeserializeRequired<Dictionary<string, JsonElement>>(reader.GetString(9), "category_fields"),
            TotalAmount = ReadNullableDecimal(reader, 10),
            CurrencyCode = ReadNullableString(reader, 11),
            EuroAmount = ReadNullableDecimal(reader, 12),
            ExchangeRateToEuro = ReadNullableDecimal(reader, 13),
            ExchangeRateDate = ReadNullableDateOnly(reader, 14),
            WatcherIds = DeserializeRequired<List<string>>(reader.GetString(15), "watcher_ids"),
            AttachmentIds = DeserializeRequired<List<string>>(reader.GetString(16), "attachment_ids"),
            ApprovalChainRoleCodes = DeserializeRequired<List<string>>(reader.GetString(17), "approval_chain_role_codes"),
            ProcessDefinitionVersionId = ReadNullableString(reader, 18),
            AuthorityMatrixVersionId = ReadNullableString(reader, 19),
            OriginalQuoteReference = ReadNullableString(reader, 20),
            CreatedAt = DateTimeOffset.ParseExact(
                reader.GetString(21),
                "O",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None),
            UpdatedAt = DateTimeOffset.ParseExact(
                reader.GetString(22),
                "O",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None),
            SubmittedAt = ReadNullableDateTimeOffset(reader, 23),
        };

    private static string? ReadNullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static decimal? ReadNullableDecimal(SqliteDataReader reader, int ordinal)
    {
        var value = ReadNullableString(reader, ordinal);
        return value is null ? null : decimal.Parse(value, CultureInfo.InvariantCulture);
    }

    private static DateOnly? ReadNullableDateOnly(SqliteDataReader reader, int ordinal)
    {
        var value = ReadNullableString(reader, ordinal);
        return value is null
            ? null
            : DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static DateTimeOffset? ReadNullableDateTimeOffset(SqliteDataReader reader, int ordinal)
    {
        var value = ReadNullableString(reader, ordinal);
        return value is null
            ? null
            : DateTimeOffset.ParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.None);
    }

    private static string? Format(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string? Format(DateOnly? value) =>
        value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? Format(DateTimeOffset value) =>
        value.ToString("O", CultureInfo.InvariantCulture);

    private static void AddNullableParameter(SqliteCommand command, string name, object? value) =>
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, JsonOptions);

    private static T DeserializeRequired<T>(string payload, string columnName)
        where T : class =>
        JsonSerializer.Deserialize<T>(payload, JsonOptions)
        ?? throw new InvalidOperationException($"Stored quote column '{columnName}' was empty or invalid.");

    private static Quote Deserialize(string payload) =>
        JsonSerializer.Deserialize<Quote>(payload, JsonOptions)
        ?? throw new InvalidOperationException("Stored quote payload was empty or invalid.");
}
