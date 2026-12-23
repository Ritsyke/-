using Core.Models;

namespace Core.Services;

public static class Demo
{
    public static void Fill(FinanceService finance, DateOnly today)
    {
        var card = new Account("Карта", 0);
        var cash = new Account("Наличные", 0);
        finance.Save(card);
        finance.Save(cash);
        var salary = new Category("Зарплата", Kind.Income, "#088876");
        var food = new Category("Продукты", Kind.Expense, "#5064CF");
        var transport = new Category("Транспорт", Kind.Expense, "#E19A37");
        finance.Save(salary);
        finance.Save(food);
        finance.Save(transport);
        finance.Save(new Entry(today, Kind.Income, 2_000_000, card.Id, salary.Id, Comment: "Зарплата за месяц"));
        finance.Save(new Entry(today, Kind.Expense, 200_000, card.Id, food.Id, Comment: "Супермаркет"));
        finance.Save(new Entry(today, Kind.Expense, 100_000, card.Id, transport.Id, Comment: "Проездной"));
        finance.Save(new Entry(today, Kind.Transfer, 100_000, card.Id, DestinationId: cash.Id));
        finance.Save(new Budget(Period.Month(today).Start, 180_000, food.Id));
        finance.Save(new Goal("Новый ноутбук", 1_000_000, today.AddMonths(6)));
    }
}
