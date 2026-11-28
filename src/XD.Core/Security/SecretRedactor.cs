using System.Text.RegularExpressions;

namespace XdLauncher.Core;

public static partial class SecretRedactor
{
    public static string Scrub(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var result = BearerPattern().Replace(text, "Bearer <redacted>");
        result = JwtPattern().Replace(result, "<jwt>");
        result = TokenParameterPattern().Replace(result, "$1=<redacted>");
        result = PrivateKeyPattern().Replace(result, "<private-key>");
        return result;
    }

    public static IReadOnlyDictionary<string, object?> ScrubFields(IReadOnlyDictionary<string, object?>? fields)
    {
        if (fields is null)
            return new Dictionary<string, object?>();

        var result = new Dictionary<string, object?>(fields.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var pair in fields)
            result[pair.Key] = SensitiveKeyPattern().IsMatch(pair.Key)
                ? "<redacted>"
                : pair.Value is string text ? Scrub(text) : pair.Value;
        return result;
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9._\-]+", RegexOptions.IgnoreCase)]
    private static partial Regex BearerPattern();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+")]
    private static partial Regex JwtPattern();

    [GeneratedRegex(@"(?i)(access_token|id_token|refresh_token|auth_access_token|auth_session|code_verifier)=([^&\s]+)")]
    private static partial Regex TokenParameterPattern();

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z ]*PRIVATE KEY-----")]
    private static partial Regex PrivateKeyPattern();

    [GeneratedRegex(@"^(access_token|id_token|refresh_token|auth_access_token|auth_session|code_verifier|password|secret|token)$", RegexOptions.IgnoreCase)]
    private static partial Regex SensitiveKeyPattern();
}
