using System.Globalization;

namespace Trove.Core.Books;

/// <summary>Which layout a file turned out to be in.</summary>
public enum ExportLayout
{
    /// <summary>Goodreads' "Export library" CSV, or a file in the same layout (Audible Library Extractor can write one).</summary>
    Goodreads,

    /// <summary>Audible Library Extractor's own CSV.</summary>
    AudibleLibraryExtractor,
}

/// <summary>A file read into rows: what it was, the books, and how many rows had no title.</summary>
public sealed record BookExport(ExportLayout Layout, IReadOnlyList<ImportBookRow> Rows, int RowsWithoutTitle);

/// <summary>
/// Turns an exported library into <see cref="ImportBookRow"/>s, here in the app, so CORA only ever gets the rows. Columns
/// are found by name, so a column added or moved in a later export doesn't break the import.
/// </summary>
public static class BookExports
{
    /// <exception cref="FormatException">The file isn't a library export this knows; the message says what it expected.</exception>
    public static BookExport Read(string text, BookSource source)
    {
        using var rows = Csv.Rows(text).GetEnumerator();
        if (!rows.MoveNext())
        {
            throw new FormatException("That file is empty.");
        }

        var header = Header.Of(rows.Current);
        ExportLayout layout;
        // Audible Library Extractor's Goodreads-style file has Bookshelves but no Exclusive Shelf.
        if (header.Has("Title") && (header.Has("Exclusive Shelf") || header.Has("Bookshelves")))
        {
            layout = ExportLayout.Goodreads;
        }
        else if (source == BookSource.Audible && header.Has("Title") && header.Has("ASIN"))
        {
            layout = ExportLayout.AudibleLibraryExtractor;
        }
        else
        {
            throw new FormatException(source == BookSource.Goodreads
                ? "That doesn't look like a Goodreads export. Use My Books → Import and export → Export library on goodreads.com, then pick the CSV it makes."
                : "That doesn't look like an Audible Library Extractor CSV. Export your library as CSV from the extension, then pick that file.");
        }

        var books = new List<ImportBookRow>();
        var untitled = 0;
        while (rows.MoveNext())
        {
            var row = new Row(header, rows.Current);
            var book = layout == ExportLayout.Goodreads ? Goodreads(row, source) : Audible(row);
            if (string.IsNullOrWhiteSpace(book.Title))
            {
                untitled++;
                continue;
            }

            books.Add(book);
        }

        return new BookExport(layout, books, untitled);
    }

    private static ImportBookRow Goodreads(Row row, BookSource source)
    {
        // Goodreads' own file says the shelf in Exclusive Shelf. The extractor's puts it first in Bookshelves, followed by
        // other shelves, space-separated: "read audible audiobook science-fiction".
        var shelf = row["Exclusive Shelf"] is { Length: > 0 } exclusive
            ? exclusive
            : (row["Bookshelves"] ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        var state = shelf?.Trim().ToLowerInvariant() switch
        {
            "read" => BookState.Done,
            "currently-reading" => BookState.Reading,
            _ => BookState.New,
        };

        var authors = new List<string>();
        if (row["Author"] is { Length: > 0 } author)
        {
            authors.Add(author.Trim());
        }

        authors.AddRange(Split(row["Additional Authors"]));

        // A Goodreads row is the edition you shelved, not one you own; Owned Copies says whether you own it. A file from
        // Audible is your Audible library, so every book in it is an audiobook you own.
        IReadOnlyList<BookFormat>? owned = source == BookSource.Audible
            ? [BookFormat.Audiobook]
            : Number(row["Owned Copies"]) is > 0 ? [Binding(row["Binding"])] : null;

        var rating = Number(row["My Rating"]);
        return new ImportBookRow(
            Title: row["Title"]?.Trim(),
            Authors: authors,
            State: state,
            Isbn: Isbn(row["ISBN13"]) ?? Isbn(row["ISBN"]),
            Asin: row["ASIN"]?.Trim() is { Length: > 0 } asin ? asin : null,
            GoodreadsId: row["Book Id"]?.Trim() is { Length: > 0 } id ? id : null,
            Rating: rating is >= 1 and <= 5 ? rating : null,
            Finished: Date(row["Date Read"]),
            Added: Date(row["Date Added"]),
            Owned: owned,
            Pages: Number(row["Number of Pages"]) is { } pages and > 0 ? (int)pages : null,
            FirstPublishYear: Year(row["Original Publication Year"]) ?? Year(row["Year Published"]));
    }

    private static ImportBookRow Audible(Row row)
    {
        var progress = (row["Progress", "Status", "Listening status"] ?? "").Trim().ToLowerInvariant();
        // The extractor itself treats any progress that says "finished" as finished.
        var state = progress switch
        {
            "" or "not started" or "0%" or "unstarted" => BookState.New,
            _ when progress.Contains("finished", StringComparison.Ordinal)
                || progress is "100%" or "done" or "completed" => BookState.Done,
            _ => BookState.Reading,
        };

        var rating = Number(row["My rating", "My Rating", "Rating (mine)"]);
        return new ImportBookRow(
            Title: row["Title"]?.Trim(),
            Authors: Split(row["Authors", "Author"]),
            State: state,
            Isbn: Isbn(row["ISBN 13", "ISBN-13", "ISBN13"]) ?? Isbn(row["ISBN 10", "ISBN-10", "ISBN10", "ISBN"]),
            Asin: row["ASIN"]?.Trim() is { Length: > 0 } asin ? asin : null,
            Rating: rating is >= 1 and <= 5 ? rating : null,
            Added: Date(row["Added", "Date added", "Purchase date"]),
            Owned: [BookFormat.Audiobook],
            FirstPublishYear: Date(row["Release date", "Released"])?.Year ?? Year(row["Release date", "Released"]));
    }

    private static BookFormat Binding(string? binding)
    {
        var text = binding?.ToLowerInvariant() ?? "";
        if (text.Contains("audio", StringComparison.Ordinal))
        {
            return BookFormat.Audiobook;
        }

        return text.Contains("kindle", StringComparison.Ordinal) || text.Contains("ebook", StringComparison.Ordinal)
            || text.Contains("nook", StringComparison.Ordinal) || text.Contains("kobo", StringComparison.Ordinal)
            ? BookFormat.Ebook
            : BookFormat.Print;
    }

    private static List<string> Split(string? names) =>
        (names ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static string? Isbn(string? value)
    {
        var text = value?.Trim().TrimStart('=').Trim('"').Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static decimal? Number(string? value) =>
        decimal.TryParse(value?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static int? Year(string? value) =>
        int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is > 0 and < 3000 ? year : null;

    private static readonly string[] DateFormats = ["yyyy/MM/dd", "yyyy-MM-dd", "yyyy/M/d", "yyyy-M-d", "MM-dd-yy", "MM-dd-yyyy", "M/d/yyyy", "dd-MM-yyyy"];

    private static DateOnly? Date(string? value)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return day;
        }

        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
            ? DateOnly.FromDateTime(moment.Date)
            : null;
    }

    private sealed class Header
    {
        private readonly Dictionary<string, int> columns = new(StringComparer.OrdinalIgnoreCase);

        public static Header Of(IReadOnlyList<string> names)
        {
            var header = new Header();
            for (var i = 0; i < names.Count; i++)
            {
                header.columns.TryAdd(names[i].Trim(), i);
            }

            return header;
        }

        public bool Has(string name) => columns.ContainsKey(name);

        public int? IndexOf(string name) => columns.TryGetValue(name, out var index) ? index : null;
    }

    private readonly struct Row(Header header, IReadOnlyList<string> fields)
    {
        /// <summary>The first of <paramref name="names"/> the file has, or null.</summary>
        public string? this[params string[] names]
        {
            get
            {
                foreach (var name in names)
                {
                    if (header.IndexOf(name) is { } index)
                    {
                        return index < fields.Count ? fields[index] : null;
                    }
                }

                return null;
            }
        }
    }
}
