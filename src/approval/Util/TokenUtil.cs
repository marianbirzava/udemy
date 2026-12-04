namespace ApprovalWorkflow.Util;

public static class TokenUtil
{
    public const string DemoToken = "eyJyb2xlIjoiYWRtaW4ifQ==";

    public static string? ExtractBearerToken(HttpRequest request)
    {
        var authHeader = request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authHeader) ||
            !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return authHeader[7..].Trim();
    }

    public static bool IsValidDemoToken(string token) => token == DemoToken;
}
