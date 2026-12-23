namespace Core.Models;

public readonly record struct Period(DateOnly Start, DateOnly End)
{
    public static Period Month(DateOnly day)
    {
        var first = new DateOnly(day.Year, day.Month, 1);
        return new(first, first.AddDays(DateTime.DaysInMonth(day.Year, day.Month) - 1));
    }

    public static Period Week(DateOnly day)
    {
        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        return new(monday, monday.AddDays(Math.Min(6, DateOnly.MaxValue.DayNumber - monday.DayNumber)));
    }
}

public record Filter(Period Period, string Search = "", int? AccountId = null, int? CategoryId = null);
public record Page(IReadOnlyList<Entry> Items, int Number, int Pages);
public record Total(Kind Kind, int? CategoryId, long Amount);
public record Slice(string Name, string Color, long Value, decimal Percent);
public record Summary(long Income, long Expense)
{
    public long Net => Income - Expense;
}
public enum Level { Normal, Warning, Exceeded }

public record Progress(long Value, long Target)
{
    public decimal Percent => Value * 100m / Target;
    public Level Level => Percent > 100 ? Level.Exceeded : Percent > 80 ? Level.Warning : Level.Normal;
    public long Remaining => Target - Value;
}
