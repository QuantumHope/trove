using Trove.Core.BoardGames;

namespace Trove.UI.BoardGames;

/// <summary>What the typed-in form and the edit form hold, before it goes to the module as a request.</summary>
public sealed class GameDetailsForm
{
    public string Name { get; set; } = "";
    public int? Year { get; set; }
    public int? MinPlayers { get; set; }
    public int? MaxPlayers { get; set; }
    public int? PlayMinutes { get; set; }
    public string Designers { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public bool Owned { get; set; }

    public static GameDetailsForm From(BoardGame game) => new()
    {
        Name = game.Name,
        Year = game.Year,
        MinPlayers = game.MinPlayers,
        MaxPlayers = game.MaxPlayers,
        PlayMinutes = game.PlayMinutes,
        Designers = game.Designers ?? "",
        ImageUrl = game.ImageUrl ?? "",
        Owned = game.Owned,
    };

    public AddBoardGameRequest ToAdd() =>
        new(Name.Trim(), Year, MinPlayers, MaxPlayers, PlayMinutes, Blank(Designers), Blank(ImageUrl), Owned);

    public UpdateBoardGameRequest ToUpdate() =>
        new(Name.Trim(), Year, MinPlayers, MaxPlayers, PlayMinutes, Blank(Designers), Blank(ImageUrl), Owned);

    private static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
