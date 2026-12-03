using System.Text;

namespace Trove.Core.Books;

/// <summary>
/// Reads comma-separated text as RFC 4180 has it: fields in double quotes may hold commas, line breaks and doubled
/// quotes. Goodreads puts whole reviews in a field, line breaks and all, so a line isn't a row.
/// </summary>
public static class Csv
{
    public static IEnumerable<IReadOnlyList<string>> Rows(string text)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var start = text.Length > 0 && text[0] == '﻿' ? 1 : 0;

        for (var i = start; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"' when field.Length == 0 || IsFormulaOpening(field):
                    quoted = true;
                    break;
                case ',':
                    row.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    row.Add(field.ToString());
                    field.Clear();
                    if (row.Count > 1 || row[0].Length > 0)
                    {
                        yield return row;
                    }

                    row = [];
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            if (row.Count > 1 || row[0].Length > 0)
            {
                yield return row;
            }
        }
    }

    // Goodreads writes ISBNs as ="0441172717" so spreadsheets keep the leading zero; the quote after = opens a value.
    private static bool IsFormulaOpening(StringBuilder field) => field.Length == 1 && field[0] == '=';
}
