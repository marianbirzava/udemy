using ApprovalWorkflow.Database;

namespace ApprovalWorkflow.Tests;

public class DatabaseTypeForwardersTests
{
    [Fact]
    public void ExistingAssemblyNameResolvesMovedQuoteRepository()
    {
        var forwardedType = Type.GetType(
            "ApprovalWorkflow.Database.SqliteQuoteRepository, approval-workflow",
            throwOnError: true);

        Assert.Equal(typeof(SqliteQuoteRepository).Assembly, forwardedType!.Assembly);
    }
}
