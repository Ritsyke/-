using Core.Models;
using Core.Services;
using Data;

namespace Tests;

public class FinanceTests : IDisposable
{
    private readonly SqliteStore store = new(null);
    private readonly DateOnly today = new(2026, 10, 31);
    private readonly FinanceService service;
    private Filter Filter => new(Period.Month(today));

    public FinanceTests()
    {
        service = new(store);
        Demo.Fill(service, today);
    }

    [Fact]
    public void DemoMatchesSlides()
    {
        var balances = service.Balances();
        Assert.Equal(1_600_000, balances[1]);
        Assert.Equal(100_000, balances[2]);
        var totals = service.Totals(Filter.Period);
        Assert.Equal(1_700_000, FinanceService.Summarize(totals).Net);
        var slices = service.Distribution(totals, Kind.Expense);
        Assert.Equal(66.7m, Math.Round(slices[0].Percent, 1));
        Assert.Equal(33.3m, Math.Round(slices[1].Percent, 1));
        Assert.Equal(Level.Exceeded, service.Spending(service.Budgets.Single(), totals).Level);
        service.Save(new Entry(today, Kind.Saving, 250_000, 1, GoalId: 1));
        Assert.Equal(1_450_000, service.Balances().Values.Sum());
        Assert.Equal(250_000, service.Savings()[1]);
        Assert.Equal(1_700_000, FinanceService.Summarize(service.Totals(Filter.Period)).Net);
    }

    [Fact]
    public void JournalFindsRussianSubstringAndBothTransferSides()
    {
        Assert.Single(service.Journal(Filter with { Search = "МаРКеТ" }).Items);
        Assert.Equal(4, service.Journal(Filter with { AccountId = 1 }).Items.Count);
        Assert.Equal(Kind.Transfer, service.Journal(Filter with { AccountId = 2 }).Items.Single().Kind);
        Assert.Empty(service.Journal(new Filter(Period.Month(today.AddDays(1)))).Items);
    }

    [Fact]
    public void RemovingReferencesPreservesHistory()
    {
        service.Save(service.Categories[1] with { Deleted = true });
        service.Save(service.Accounts[0] with { Deleted = true });
        Assert.Equal(4, service.Journal(Filter).Items.Count);
        Assert.Equal("Без категории", service.CategoryName(2));
        Assert.Single(service.Journal(Filter with { CategoryId = 0 }).Items);
        Assert.Throws<RuleError>(() => service.Save(new Entry(today, Kind.Income, 1, 1, 1)));
    }

    [Fact]
    public void TransferCanBeCorrectedAndReversed()
    {
        var transfer = service.Journal(Filter).Items.First();
        Assert.Throws<RuleError>(() => service.Save(transfer with { DestinationId = 1 }));
        service.Save(transfer with { Amount = 75_000 });
        Assert.Equal(75_000, service.Balances()[2]);
        Assert.Equal(1_700_000, service.Balances().Values.Sum());
        service.Delete(transfer);
        Assert.Equal(0, service.Balances()[2]);
        Assert.Equal(1_700_000, service.Balances()[1]);
    }

    public void Dispose() => store.Dispose();
}
