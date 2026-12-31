using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ClipboardManager.Services;

public static partial class TextTransformService
{
    public enum TransformType { PlainText, Uppercase, Lowercase, TitleCase, CamelCase, PascalCase, SnakeCase,
        KebabCase, TrimWhitespace, RemoveEmptyLines, SingleLine, SqlFormat, JsonFormat, XmlFormat, UrlEncode, UrlDecode, HtmlEncode, HtmlDecode }
    public static string Transform(string text, TransformType type) => type switch
    {
        TransformType.Uppercase => text.ToUpper(CultureInfo.CurrentCulture),
        TransformType.Lowercase => text.ToLower(CultureInfo.CurrentCulture),
        TransformType.TitleCase => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(text.ToLower(CultureInfo.CurrentCulture)),
        TransformType.PascalCase => Pascal(text),
        TransformType.CamelCase => Camel(text),
        TransformType.SnakeCase => string.Join('_', Words(text).Select(w => w.ToLowerInvariant())),
        TransformType.KebabCase => string.Join('-', Words(text).Select(w => w.ToLowerInvariant())),
        TransformType.TrimWhitespace => string.Join('\n', text.Split('\n').Select(l => l.Trim())),
        TransformType.RemoveEmptyLines => string.Join('\n', text.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l))),
        TransformType.SingleLine => Whitespace().Replace(text, " ").Trim(),
        TransformType.SqlFormat => FormatSql(text),
        TransformType.JsonFormat => FormatJson(text),
        TransformType.XmlFormat => FormatXml(text),
        TransformType.UrlEncode => Uri.EscapeDataString(text),
        TransformType.UrlDecode => Uri.UnescapeDataString(text),
        TransformType.HtmlEncode => WebUtility.HtmlEncode(text),
        TransformType.HtmlDecode => WebUtility.HtmlDecode(text),
        _ => text
    };
    public static string GetDisplayName(TransformType type) => type switch
    {
        TransformType.PlainText => "Testo semplice", TransformType.Uppercase => "MAIUSCOLO", TransformType.Lowercase => "minuscolo",
        TransformType.TitleCase => "Iniziali maiuscole", TransformType.CamelCase => "camelCase", TransformType.PascalCase => "PascalCase",
        TransformType.SnakeCase => "snake_case", TransformType.KebabCase => "kebab-case", TransformType.TrimWhitespace => "Rimuovi spazi ai bordi",
        TransformType.RemoveEmptyLines => "Rimuovi righe vuote", TransformType.SingleLine => "Riga singola", TransformType.SqlFormat => "Formatta SQL",
        TransformType.JsonFormat => "Formatta JSON", TransformType.XmlFormat => "Formatta XML", TransformType.UrlEncode => "Codifica URL",
        TransformType.UrlDecode => "Decodifica URL", TransformType.HtmlEncode => "Codifica HTML", TransformType.HtmlDecode => "Decodifica HTML", _ => type.ToString()
    };
    private static string[] Words(string text) => WordBoundary().Split(CamelBoundary().Replace(text, " ")).Where(w => w.Length > 0).ToArray();
    private static string Pascal(string text) => string.Concat(Words(text).Select(w => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    private static string Camel(string text) { var p = Pascal(text); return p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]; }
    private static string FormatJson(string text)
    {
        using var document = JsonDocument.Parse(text);
        return JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
    }
    private static string FormatXml(string text)
    {
        using var input = new System.IO.StringReader(text);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16777216 });
        return XDocument.Load(reader).ToString();
    }

    // Only insert whitespace outside literals, identifiers and comments. Never rewrite clauses, schemas or predicates.
    private static string FormatSql(string text)
    {
        var output = new StringBuilder(text.Length + 64);
        var clauses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "FROM", "WHERE", "JOIN", "HAVING", "ORDER", "GROUP", "UNION", "LIMIT", "OFFSET", "VALUES", "SET", "RETURNING" };
        int i = 0;
        while (i < text.Length)
        {
            var start = i;
            if (i + 1 < text.Length && text[i] == '-' && text[i + 1] == '-')
            {
                i += 2; while (i < text.Length && text[i] is not ('\r' or '\n')) i++;
            }
            else if (i + 1 < text.Length && text[i] == '/' && text[i + 1] == '*')
            {
                i += 2; int depth = 1;
                while (i < text.Length && depth > 0)
                {
                    if (i + 1 < text.Length && text[i] == '/' && text[i + 1] == '*') { depth++; i += 2; }
                    else if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '/') { depth--; i += 2; }
                    else i++;
                }
            }
            else if (text[i] is '\'' or '"' or '`' or '[')
            {
                var close = text[i] == '[' ? ']' : text[i]; i++;
                while (i < text.Length)
                {
                    // Escape conventions differ by SQL dialect; leave ambiguous statements unchanged.
                    if (text[i] == '\\' && close is '\'' or '"') return text;
                    if (text[i++] != close) continue;
                    if (i < text.Length && text[i] == close) { i++; continue; }
                    break;
                }
            }
            else if (text[i] == '$' && DollarQuote().Match(text, i) is { Success: true } dollar && dollar.Index == i)
            {
                var end = text.IndexOf(dollar.Value, i + dollar.Length, StringComparison.Ordinal);
                i = end < 0 ? text.Length : end + dollar.Length;
            }
            else if (char.IsLetter(text[i]) || text[i] == '_')
            {
                i++; while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '$' or '#')) i++;
                if (clauses.Contains(text[start..i]) && start > 0 && char.IsWhiteSpace(text[start - 1]))
                {
                    while (output.Length > 0 && output[^1] is ' ' or '\t') output.Length--;
                    if (output.Length > 0 && output[^1] is not ('\r' or '\n')) output.AppendLine();
                }
            }
            else i++;
            output.Append(text, start, i - start);
        }
        return output.ToString();
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
    [GeneratedRegex(@"(?<=\p{Ll})(?=\p{Lu})|(?<=\p{Lu})(?=\p{Lu}\p{Ll})")] private static partial Regex CamelBoundary();
    [GeneratedRegex(@"[^\p{L}\p{N}\p{M}]+")] private static partial Regex WordBoundary();
    [GeneratedRegex(@"\$(?:[A-Za-z_][A-Za-z_0-9]*)?\$")] private static partial Regex DollarQuote();
}
