using Trove.Core.Resume;

namespace Trove.Tests;

public sealed class ResumeRuleTests
{
    private static readonly DateTimeOffset Noon = DateTimeOffset.Parse("2026-12-05T12:00:00Z");

    private static ResumePoint Point(decimal value, DateTimeOffset at, string? device = "phone") =>
        new(ResumeKind.Playthrough, "a", ResumeUnit.Seconds, value, at, device);

    [Fact]
    public void The_newest_point_wins_and_a_tie_keeps_the_first()
    {
        var older = Point(10, Noon);
        var newer = Point(20, Noon.AddMinutes(1));

        Assert.Same(newer, ResumeRules.Newest(older, newer));
        Assert.Same(newer, ResumeRules.Newest(newer, older));
        Assert.Same(older, ResumeRules.Newest(older, Point(30, Noon)));
        Assert.Same(older, ResumeRules.Newest(older, null));
        Assert.Null(ResumeRules.Newest(null, null));
    }

    [Fact]
    public void A_newer_server_point_beats_this_browsers_own()
    {
        var choice = ResumeRules.Choose(Point(3_730, Noon.AddMinutes(5), "phone"), new LocalSpot(600, Noon));

        Assert.Equal(new ResumeChoice(3_730, Noon.AddMinutes(5), "phone", FromServer: true, PushLocal: false), choice);
    }

    [Fact]
    public void A_newer_local_spot_wins_and_is_pushed_to_cora()
    {
        // The save that should have carried it failed; the next open sends it.
        var choice = ResumeRules.Choose(Point(600, Noon), new LocalSpot(900, Noon.AddMinutes(2)));

        Assert.Equal(new ResumeChoice(900, Noon.AddMinutes(2), null, FromServer: false, PushLocal: true), choice);
    }

    [Fact]
    public void A_spot_saved_before_spots_had_a_time_loses_to_any_server_point_but_is_pushed_when_there_is_none()
    {
        var old = new LocalSpot(1_200, DateTimeOffset.UnixEpoch);

        Assert.True(ResumeRules.Choose(Point(60, Noon), old)!.FromServer);
        Assert.True(ResumeRules.Choose(null, old)!.PushLocal);
        Assert.Null(ResumeRules.Choose(null, null));
        Assert.Null(ResumeRules.Choose(null, new LocalSpot(0, Noon)));
    }

    [Fact]
    public void A_local_spot_cora_took_and_no_longer_has_was_cleared_on_purpose()
    {
        // Finished on another device: CORA dropped the spot this browser had sent, so it isn't offered or sent back.
        Assert.Null(ResumeRules.Choose(null, new LocalSpot(2_400, Noon, Saved: true)));

        // CORA still having one, newest wins as usual.
        Assert.True(ResumeRules.Choose(Point(60, Noon.AddMinutes(-5)), new LocalSpot(2_400, Noon, Saved: true))!.PushLocal);
    }

    [Fact]
    public void On_a_tie_cora_stands()
    {
        var choice = ResumeRules.Choose(Point(100, Noon), new LocalSpot(200, Noon));

        Assert.Equal(100, choice!.Value);
        Assert.False(choice.PushLocal);
    }

    [Theory]
    [InlineData(true, true, true, "desktop window")]
    [InlineData(false, true, false, "phone")]
    [InlineData(false, false, true, "phone")]
    [InlineData(false, false, false, "browser")]
    public void The_device_label_says_window_phone_or_browser(bool window, bool mobile, bool narrowTouch, string expected) =>
        Assert.Equal(expected, ResumeRules.DeviceLabel(window, mobile, narrowTouch));

    [Theory]
    [InlineData(ResumeUnit.Page, 112, 380, "Page 112 of 380")]
    [InlineData(ResumeUnit.Page, 112, null, "Page 112")]
    [InlineData(ResumeUnit.Page, 400, 380, "Page 400")]
    [InlineData(ResumeUnit.Page, 1204, 1500, "Page 1,204 of 1,500")]
    [InlineData(ResumeUnit.Percent, 38, null, "38%")]
    [InlineData(ResumeUnit.Percent, 37.5, 300, "37.5%")]
    [InlineData(ResumeUnit.Seconds, 15_120, null, "4:12 in")]
    [InlineData(ResumeUnit.Seconds, 2_700, null, "0:45 in")]
    public void A_books_spot_reads_naturally(ResumeUnit unit, double value, int? pages, string expected) =>
        Assert.Equal(expected, ResumeFormat.Book(unit, (decimal)value, pages));

    [Fact]
    public void Articles_and_videos_read_naturally()
    {
        Assert.Equal("45% read", ResumeFormat.Article(45));
        Assert.Equal("1:02:10", ResumeFormat.Clock(3_730));
        Assert.Equal("4:05", ResumeFormat.Clock(245.9m));
    }

    [Theory]
    [InlineData("phone", "browser", "from your phone")]
    [InlineData("desktop window", "phone", "from the desktop window")]
    [InlineData("browser", "phone", "from a browser")]
    [InlineData("phone", "phone", null)]
    [InlineData(null, "phone", null)]
    public void Where_a_point_came_from_is_said_only_when_it_was_another_kind_of_device(string? device, string here, string? expected) =>
        Assert.Equal(expected, ResumeFormat.From(device, here));

    [Theory]
    [InlineData("4:12", 15_120)]
    [InlineData(" 0:45 ", 2_700)]
    [InlineData("12:00", 43_200)]
    public void Audiobook_time_reads_as_hours_and_minutes(string text, int seconds) =>
        Assert.Equal(seconds, ResumeRules.ParseHoursMinutes(text));

    [Theory]
    [InlineData("4")]
    [InlineData("4:7")]
    [InlineData("4:75")]
    [InlineData("-1:00")]
    [InlineData("")]
    [InlineData("four:twelve")]
    public void Anything_else_isnt_a_time(string text) => Assert.Null(ResumeRules.ParseHoursMinutes(text));

    [Theory]
    [InlineData(ResumeUnit.Percent, 101)]
    [InlineData(ResumeUnit.Percent, -1)]
    [InlineData(ResumeUnit.Page, 0)]
    [InlineData(ResumeUnit.Page, 100_001)]
    [InlineData(ResumeUnit.Seconds, 17_280_001)]
    [InlineData(ResumeUnit.Percent, 12.345)]
    public void Values_out_of_the_modules_range_are_refused(ResumeUnit unit, double value) =>
        Assert.NotNull(ResumeRules.Problem(unit, (decimal)value));

    [Theory]
    [InlineData(ResumeUnit.Percent, 100)]
    [InlineData(ResumeUnit.Page, 1)]
    [InlineData(ResumeUnit.Seconds, 0)]
    [InlineData(ResumeUnit.Percent, 12.5)]
    public void Values_in_range_are_fine(ResumeUnit unit, double value) =>
        Assert.Null(ResumeRules.Problem(unit, (decimal)value));
}
