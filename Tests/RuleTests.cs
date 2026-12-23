using Core.Models;
using Core.Services;

namespace Tests;

public class RuleTests
{
    [Theory]
    [InlineData("100,25", 10025)]
    [InlineData("1.2", 120)]
    [InlineData("0,01", 1)]
    public void RublesToKopecks(string input, long expected) => Assert.Equal(expected, Money.Parse(input));

    [Theory]
    [InlineData("ABC")]
    [InlineData("")]
    [InlineData("-100")]
    [InlineData("0")]
    [InlineData("1,001")]
    [InlineData("100000000000")]
    public void RejectsInvalidAmounts(string input) => Assert.Throws<RuleError>(() => Money.Parse(input));

    [Theory]
    [InlineData(80, Level.Normal)]
    [InlineData(81, Level.Warning)]
    [InlineData(100, Level.Warning)]
    [InlineData(101, Level.Exceeded)]
    public void ThresholdsAreStrict(int value, Level expected) => Assert.Equal(expected, new Progress(value, 100).Level);

    [Fact]
    public void WeekStartsMondayAndCanSpanYears()
    {
        Assert.Equal(new Period(new(2025, 12, 29), new(2026, 1, 4)), Period.Week(new(2026, 1, 1)));
    }
}
