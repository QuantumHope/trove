using System.Text.Json;

namespace Trove.UI;

/// <summary>Reading the problems CORA and the module answer with.</summary>
public static class CoraProblems
{
    /// <summary>
    /// What a 502 is about, in the words to show. A 502 has two senders. CORA sends one when it can't reach the module,
    /// titled "The Trove module …", and that is said as it always has been. The module sends one when it can't reach
    /// CORA's own services for a person's request, and its detail already says what went wrong and what to try, so that
    /// is shown as written. Null for the first, or for a body that says nothing usable.
    /// </summary>
    public static string? GatewayReason(string body)
    {
        try
        {
            using var problem = JsonDocument.Parse(body);
            var root = problem.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String
                && title.GetString()!.StartsWith("The Trove module", StringComparison.Ordinal))
            {
                return null;
            }

            return Detail(root);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// What went wrong, in words to show a person. .NET's own message for an answer that wasn't a success reads
    /// "Response status code does not indicate success: 500 (Internal Server Error)."; that becomes a plain sentence with
    /// the code kept for whoever looks into it. Every other message is Trove's own and is shown as written.
    /// </summary>
    public static string Plain(this Exception ex) => PlainText(ex.Message);

    /// <summary>The same for a message that came as text, such as the last error the module kept from Open Library.</summary>
    public static string PlainText(string message)
    {
        const string Raw = "Response status code does not indicate success: ";
        if (!message.StartsWith(Raw, StringComparison.Ordinal))
        {
            return message;
        }

        var code = new string(message[Raw.Length..].TakeWhile(char.IsAsciiDigit).ToArray());
        return code switch
        {
            "401" or "403" => "The server turned the request down (error " + code + ").",
            "404" => "The server couldn't find it (error 404).",
            "429" => "The server is getting too many requests just now (error 429). Try again in a minute.",
            { Length: > 0 } when code[0] == '5' => "Something went wrong on the server (error " + code + "). Try again in a moment.",
            { Length: > 0 } => "The server couldn't do that (error " + code + ").",
            _ => "The server couldn't do that.",
        };
    }

    /// <summary>A problem's detail, when it is a non-empty string.</summary>
    public static string? Detail(JsonElement problem) =>
        problem.ValueKind == JsonValueKind.Object
        && problem.TryGetProperty("detail", out var detail)
        && detail.ValueKind == JsonValueKind.String
        && detail.GetString() is { Length: > 0 } text
            ? text
            : null;
}
