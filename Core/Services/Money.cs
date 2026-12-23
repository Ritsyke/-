using System.Globalization;

namespace Core.Services;

public static class Money
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    public const long Max = 9_999_999_999_999L;

    public static long Parse(string text, bool opening = false)
    {
        var input = text.Trim().Replace(',', '.');
        var style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
        if (!decimal.TryParse(input, style, CultureInfo.InvariantCulture, out var value)
            || (input.Contains('.') && input.Split('.').Last().Length > 2)
            || value > Max / 100m || value < -Max / 100m)
            throw new RuleError("Amount", "Введите число до 99 999 999 999,99 ₽, максимум две цифры после запятой.");
        if (!opening && value <= 0)
            throw new RuleError("Amount", "Сумма должна быть больше нуля.");
        return (long)(value * 100);
    }

    public static string Edit(long value) => (value / 100m).ToString("0.##", Russian);
    public static string Show(long value) => (value / 100m).ToString(value % 100 == 0 ? "N0" : "N2", Russian) + " ₽";
}

public class RuleError(string field, string message) : Exception(message)
{
    public string Field => field;
}
