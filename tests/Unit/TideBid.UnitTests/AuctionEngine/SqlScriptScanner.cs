using System.Text;
using System.Text.RegularExpressions;

namespace TideBid.UnitTests.AuctionEngine;

internal static class SqlScriptScanner
{
    private static readonly Regex _createTablePattern = new(
        @"\bCREATE\s+TABLE\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _nonIdempotentTablePattern = new(
        @"\bCREATE\s+TABLE\s+(?!IF\s+NOT\s+EXISTS\b)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _createIndexPattern = new(
        @"\bCREATE\s+(?:UNIQUE\s+)?INDEX\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _nonIdempotentIndexPattern = new(
        @"\bCREATE\s+(?:UNIQUE\s+)?INDEX\s+(?!IF\s+NOT\s+EXISTS\b)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _createFunctionPattern = new(
        @"\bCREATE\s+(?:OR\s+REPLACE\s+)?FUNCTION\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _queryInsertPattern = new(
        @"\bINSERT\s+INTO\s+OrleansQuery\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _queryConflictPattern = new(
        @"\bON\s+CONFLICT\s*\(\s*QueryKey\s*\)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _dropPattern = new(
        @"\bDROP\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _truncatePattern = new(
        @"\bTRUNCATE\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _deleteFromPattern = new(
        @"\bDELETE\s+FROM\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex _alterDropPattern = new(
        @"\bALTER\s+TABLE\b[^;]*\bDROP\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    internal static (string MaskedSql, IReadOnlyList<string> Comments) Scan(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        var masked = new StringBuilder(sql.Length);
        var comments = new List<string>();
        int index = 0;
        while (index < sql.Length)
        {
            char current = sql[index];
            if (current == '\'')
            {
                index = MaskQuoted(sql, index, '\'', masked);
                continue;
            }

            if (current == '"')
            {
                index = MaskQuoted(sql, index, '"', masked);
                continue;
            }

            if (current == '$' && TryReadDollarDelimiter(sql, index, out string delimiter))
            {
                index = MaskDollarQuoted(sql, index, delimiter, masked);
                continue;
            }

            if (current == '-' && index + 1 < sql.Length && sql[index + 1] == '-')
            {
                comments.Add(DescribePosition(sql, index, "Line comment"));
                index = MaskUntilNewline(sql, index, masked);
                continue;
            }

            if (current == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            {
                comments.Add(DescribePosition(sql, index, "Block comment"));
                index = MaskBlockComment(sql, index, masked);
                continue;
            }

            masked.Append(current);
            index++;
        }

        return (masked.ToString(), comments);
    }

    internal static IReadOnlyList<string> FindIdempotencyViolations(string maskedSql)
    {
        ArgumentNullException.ThrowIfNull(maskedSql);

        var violations = new List<string>();
        foreach (Match match in _nonIdempotentTablePattern.Matches(maskedSql))
        {
            violations.Add($"CREATE TABLE without IF NOT EXISTS at offset {match.Index}.");
        }

        foreach (Match match in _nonIdempotentIndexPattern.Matches(maskedSql))
        {
            violations.Add($"CREATE INDEX without IF NOT EXISTS at offset {match.Index}.");
        }

        foreach (Match match in _createFunctionPattern.Matches(maskedSql))
        {
            if (!match.Value.Contains("OR REPLACE", StringComparison.OrdinalIgnoreCase))
            {
                violations.Add($"CREATE FUNCTION without OR REPLACE at offset {match.Index}.");
            }
        }

        foreach (string statement in maskedSql.Split(';'))
        {
            if (_queryInsertPattern.IsMatch(statement) && !_queryConflictPattern.IsMatch(statement))
            {
                violations.Add(
                    "INSERT INTO OrleansQuery without ON CONFLICT (QueryKey) in statement: " + Summarize(statement));
            }
        }

        return violations;
    }

    internal static IReadOnlyList<string> FindDestructiveViolations(string maskedSql)
    {
        ArgumentNullException.ThrowIfNull(maskedSql);

        var violations = new List<string>();
        AddMatches(violations, _dropPattern, maskedSql, "DROP statement");
        AddMatches(violations, _truncatePattern, maskedSql, "TRUNCATE statement");
        AddMatches(violations, _deleteFromPattern, maskedSql, "DELETE FROM statement");
        AddMatches(violations, _alterDropPattern, maskedSql, "ALTER TABLE DROP statement");
        return violations;
    }

    internal static (int Tables, int Indexes, int Functions, int QueryInserts) CountStatements(string maskedSql)
    {
        ArgumentNullException.ThrowIfNull(maskedSql);

        int queryInserts = 0;
        foreach (string statement in maskedSql.Split(';'))
        {
            if (_queryInsertPattern.IsMatch(statement))
            {
                queryInserts++;
            }
        }

        return (
            _createTablePattern.Count(maskedSql),
            _createIndexPattern.Count(maskedSql),
            _createFunctionPattern.Count(maskedSql),
            queryInserts);
    }

    private static void AddMatches(List<string> violations, Regex pattern, string maskedSql, string label)
    {
        foreach (Match match in pattern.Matches(maskedSql))
        {
            violations.Add($"{label} at offset {match.Index}.");
        }
    }

    private static string Summarize(string statement)
    {
        string trimmed = statement.Trim();
        return trimmed.Length <= 80 ? trimmed : trimmed[..80];
    }

    private static string DescribePosition(string sql, int position, string kind)
    {
        int line = 1;
        int column = 1;
        for (int i = 0; i < position; i++)
        {
            if (sql[i] == '\n')
            {
                line++;
                column = 1;
            } else
            {
                column++;
            }
        }

        return $"{kind} at line {line}, column {column}.";
    }

    private static int MaskQuoted(string sql, int start, char quote, StringBuilder masked)
    {
        masked.Append(' ');
        int index = start + 1;
        while (index < sql.Length)
        {
            char current = sql[index];
            if (current == quote && index + 1 < sql.Length && sql[index + 1] == quote)
            {
                masked.Append("  ");
                index += 2;
                continue;
            }

            masked.Append(current == '\n' ? '\n' : ' ');
            index++;
            if (current == quote)
            {
                break;
            }
        }

        return index;
    }

    private static bool TryReadDollarDelimiter(string sql, int start, out string delimiter)
    {
        delimiter = string.Empty;
        int cursor = start + 1;
        if (cursor < sql.Length && sql[cursor] == '$')
        {
            delimiter = "$$";
            return true;
        }

        if (cursor >= sql.Length || (!char.IsAsciiLetter(sql[cursor]) && sql[cursor] != '_'))
        {
            return false;
        }

        cursor++;
        while (cursor < sql.Length && (char.IsAsciiLetterOrDigit(sql[cursor]) || sql[cursor] == '_'))
        {
            cursor++;
        }

        if (cursor < sql.Length && sql[cursor] == '$')
        {
            delimiter = sql.Substring(start, cursor - start + 1);
            return true;
        }

        return false;
    }

    private static int MaskDollarQuoted(string sql, int start, string delimiter, StringBuilder masked)
    {
        for (int i = 0; i < delimiter.Length; i++)
        {
            masked.Append(' ');
        }

        int index = start + delimiter.Length;
        while (index < sql.Length)
        {
            if (sql.AsSpan(index).StartsWith(delimiter.AsSpan()))
            {
                for (int i = 0; i < delimiter.Length; i++)
                {
                    masked.Append(' ');
                }

                return index + delimiter.Length;
            }

            masked.Append(sql[index] == '\n' ? '\n' : ' ');
            index++;
        }

        return index;
    }

    private static int MaskUntilNewline(string sql, int start, StringBuilder masked)
    {
        int index = start;
        while (index < sql.Length && sql[index] != '\n')
        {
            masked.Append(' ');
            index++;
        }

        return index;
    }

    private static int MaskBlockComment(string sql, int start, StringBuilder masked)
    {
        int depth = 0;
        int index = start;
        while (index < sql.Length)
        {
            if (sql[index] == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            {
                depth++;
                masked.Append("  ");
                index += 2;
                continue;
            }

            if (sql[index] == '*' && index + 1 < sql.Length && sql[index + 1] == '/')
            {
                masked.Append("  ");
                index += 2;
                depth--;
                if (depth == 0)
                {
                    break;
                }

                continue;
            }

            masked.Append(sql[index] == '\n' ? '\n' : ' ');
            index++;
        }

        return index;
    }
}
