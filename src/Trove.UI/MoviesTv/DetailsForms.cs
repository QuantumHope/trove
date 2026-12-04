using Trove.Core.MoviesTv;

namespace Trove.UI.MoviesTv;

/// <summary>What the typed-in and edit forms hold for a movie, before it goes to the module as a request.</summary>
public sealed class MovieDetailsForm
{
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public string Directors { get; set; } = "";
    public int? RuntimeMinutes { get; set; }
    public string ImageUrl { get; set; } = "";
    public bool Owned { get; set; }

    public static MovieDetailsForm From(Movie movie) => new()
    {
        Title = movie.Title,
        Year = movie.Year,
        Directors = movie.Directors ?? "",
        RuntimeMinutes = movie.RuntimeMinutes,
        ImageUrl = movie.ImageUrl ?? "",
        Owned = movie.Owned,
    };

    public AddMovieRequest ToAdd() => new(Title.Trim(), Year, Blank(Directors), RuntimeMinutes, Blank(ImageUrl), Owned);

    public UpdateMovieRequest ToUpdate() => new(Title.Trim(), Year, Blank(Directors), RuntimeMinutes, Blank(ImageUrl), Owned);

    internal static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>What the typed-in and edit forms hold for a show.</summary>
public sealed class ShowDetailsForm
{
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public string Network { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public bool Owned { get; set; }

    public static ShowDetailsForm From(Show show) => new()
    {
        Title = show.Title,
        Year = show.Year,
        Network = show.Network ?? "",
        ImageUrl = show.ImageUrl ?? "",
        Owned = show.Owned,
    };

    public AddShowRequest ToAdd() => new(Title.Trim(), Year, MovieDetailsForm.Blank(Network), MovieDetailsForm.Blank(ImageUrl), Owned);

    public UpdateShowRequest ToUpdate() => new(Title.Trim(), Year, MovieDetailsForm.Blank(Network), MovieDetailsForm.Blank(ImageUrl), Owned);
}
