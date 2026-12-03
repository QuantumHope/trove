namespace Trove.Core.Books;

/// <summary>Where a yearly goal stands on a given day.</summary>
/// <param name="Expected">Books you'd have finished by today reading at an even pace through the year.</param>
/// <param name="Ahead">Finished minus expected, to the nearest book: positive is ahead, negative is behind.</param>
/// <param name="YearFraction">How far through the year today is, 0 to 1.</param>
public sealed record GoalPace(int Finished, int Target, double Expected, int Ahead, double YearFraction)
{
    public bool Reached => Finished >= Target;

    public double Fraction => Target == 0 ? 0 : Math.Min(1, (double)Finished / Target);

    /// <summary>
    /// The pace for <paramref name="year"/> on <paramref name="today"/>. A past year is all the way through, a future
    /// one not started.
    /// </summary>
    public static GoalPace For(int year, int target, int finished, DateOnly today)
    {
        var first = new DateOnly(year, 1, 1);
        var days = DateTime.IsLeapYear(year) ? 366 : 365;
        var fraction = today.Year < year ? 0 : today.Year > year ? 1 : (today.DayNumber - first.DayNumber + 1) / (double)days;
        var expected = target * fraction;
        return new GoalPace(finished, target, expected, (int)Math.Round(finished - expected, MidpointRounding.AwayFromZero), fraction);
    }

    /// <summary>"On pace", "2 books ahead", "1 book behind", or "Goal reached".</summary>
    public string Line => Reached
        ? "Goal reached"
        : Ahead switch
        {
            0 => "On pace",
            1 => "1 book ahead",
            -1 => "1 book behind",
            > 0 => $"{Ahead} books ahead",
            _ => $"{-Ahead} books behind",
        };
}
