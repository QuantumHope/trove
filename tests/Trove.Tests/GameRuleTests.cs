using System.Text.Json;
using Trove.Core.Games;
using Trove.UI.Games;

namespace Trove.Tests;

public sealed class GameRuleTests
{
    [Theory]
    [InlineData(0, "Not played yet")]
    [InlineData(45, "45 min played")]
    [InlineData(60, "1 h played")]
    [InlineData(750, "12.5 h played")]
    [InlineData(754, "12.6 h played")]
    [InlineData(5_994, "99.9 h played")]
    [InlineData(6_000, "100 h played")]
    [InlineData(72_240, "1,204 h played")]
    public void Hours_played_read_naturally(int minutes, string expected) =>
        Assert.Equal(expected, VideoGameStates.Playtime(minutes));

    [Fact]
    public void The_board_uses_the_same_five_words_as_every_kind()
    {
        Assert.Equal(["Backlog", "Up next", "In progress", "Done", "Skipped"], VideoGameStates.All.Select(s => s.Label()));
        Assert.Equal((VideoGameState.InProgress, "Start"), VideoGameState.UpNext.Forward());
        Assert.Equal((VideoGameState.Done, "Mark done"), VideoGameState.InProgress.Forward());
        Assert.Null(VideoGameState.Done.Forward());
    }

    [Fact]
    public void Only_a_game_in_progress_or_done_takes_a_rating()
    {
        Assert.True(((VideoGameState?)VideoGameState.InProgress).CanRate());
        Assert.True(((VideoGameState?)VideoGameState.Done).CanRate());
        Assert.False(((VideoGameState?)VideoGameState.Backlog).CanRate());
        Assert.False(((VideoGameState?)null).CanRate());
    }

    [Fact]
    public void A_typed_game_you_dont_own_is_on_the_wishlist_until_you_start_it()
    {
        var game = GameBoardTests.Typed("t", "Hades II", VideoGameState.Backlog, owned: false);

        Assert.True(game.OnWishlist());
        Assert.False((game with { State = VideoGameState.InProgress }).OnWishlist());
        Assert.False((game with { Owned = true }).OnWishlist());
    }

    [Fact]
    public void A_typed_game_says_nothing_about_hours_and_a_steam_game_always_does()
    {
        var now = DateTimeOffset.Parse("2026-12-05T12:00:00Z");
        var typed = GameBoardTests.Typed("t", "Hades II", VideoGameState.Backlog);
        var steam = GameBoardTests.Steam("s", "Celeste", 620, null, minutes: 0) with { LastPlayedAt = now.AddDays(-3) };

        Assert.Equal("", VideoGameFormat.Facts(typed, now));
        Assert.Equal("Not played yet · Played 3 days ago", VideoGameFormat.Facts(steam, now));
    }

    [Theory]
    [InlineData(0.5, "Synced just now")]
    [InlineData(5, "Synced 5 min ago")]
    [InlineData(90, "Synced 1 hour ago")]
    [InlineData(185, "Synced 3 hours ago")]
    [InlineData(2 * 24 * 60, "Synced 2 days ago")]
    public void When_steam_was_last_read_reads_naturally(double minutesAgo, string expected)
    {
        var now = DateTimeOffset.Parse("2026-12-05T12:00:00Z");
        Assert.Equal(expected, VideoGameFormat.Synced(now.AddMinutes(-minutesAgo), now));
        Assert.Equal("Not synced yet", VideoGameFormat.Synced(null, now));
    }

    [Fact]
    public void Initials_stand_in_for_missing_art()
    {
        Assert.Equal("WO", VideoGameFormat.Initials("The Witness Outer"));
        Assert.Equal("HI", VideoGameFormat.Initials("Hades II"));
        Assert.Equal("LZ", VideoGameFormat.Initials("The Legend of Zelda: Tears of the Kingdom"));
        Assert.Equal("?", VideoGameFormat.Initials("!!"));
    }

    [Fact]
    public void A_game_reads_from_the_modules_json_with_its_state_as_a_word_and_null_for_the_shelf()
    {
        const string json = """
            {"id":"0123456789abcdef","name":"Celeste","steamAppId":504230,
             "imageUrl":"https://cdn.akamai.steamstatic.com/steam/apps/504230/header.jpg","owned":true,"state":null,
             "rating":null,"finishedOn":null,"playtimeMinutes":754,"recentMinutes":0,"lastPlayedAt":"2026-11-30T20:15:00+00:00",
             "pulledInBySteam":false,"addedAt":"2026-12-05T10:00:00+00:00","onSteam":true}
            """;
        var game = JsonSerializer.Deserialize<VideoGame>(json, JsonSerializerOptions.Web)!;

        Assert.Null(game.State);
        Assert.Equal(504230, game.SteamAppId);
        Assert.Equal("https://store.steampowered.com/app/504230/", game.SteamStoreUrl);

        var moved = JsonSerializer.Serialize(new MoveVideoGameRequest(VideoGameState.UpNext, new DateOnly(2026, 12, 5)), JsonSerializerOptions.Web);
        Assert.Equal("""{"state":"UpNext","today":"2026-12-05"}""", moved);

        // The computed helpers stay off the wire.
        var written = JsonSerializer.Serialize(game, JsonSerializerOptions.Web);
        Assert.DoesNotContain("isSteam", written, StringComparison.Ordinal);
        Assert.DoesNotContain("steamStoreUrl", written, StringComparison.Ordinal);
    }
}
