using Core.Models;
using Core.Services;
using Core.ViewModels;
using Data;

namespace Tests;

public sealed class ViewModelTests : IDisposable
{
    private sealed class DialogStub : IDialogs
    {
        public bool Confirm(string message) => true;
        public void Inform(string message) => throw new InvalidOperationException(message);
        public bool Edit(EditorViewModel editor) => false;
    }

    private readonly SqliteStore store = new(null);
    private readonly FinanceService service;
    private readonly DateOnly today = DateOnly.FromDateTime(DateTime.Today);

    public ViewModelTests()
    {
        service = new(store);
        Demo.Fill(service, today);
    }

    [Fact]
    public void ValidationKeepsEditorOpenUntilEntryIsValid()
    {
        var editor = new EditorViewModel(service, new Entry(today, Kind.Expense, 0, 1, 2));
        bool saved = false;
        editor.Saved += () => saved = true;
        editor.Amount = "-100";
        editor.SaveCommand.Execute(null);
        Assert.NotEmpty(editor["Amount"]);
        editor.Amount = "100,25";
        editor.Date = "";
        editor.SaveCommand.Execute(null);
        Assert.NotEmpty(editor["Date"]);
        editor.Date = EditorViewModel.Format(today);
        editor.Comment = new string('я', 251);
        editor.SaveCommand.Execute(null);
        Assert.NotEmpty(editor["Comment"]);
        Assert.False(saved);
        Assert.Equal(1_600_000, service.Balances()[1]);
        editor.Comment = "Ужин";
        editor.SaveCommand.Execute(null);
        Assert.True(saved);
        Assert.Equal(1_589_975, service.Balances()[1]);
    }

    [Fact]
    public void NavigationRefreshesFiveScreens()
    {
        var shell = new ShellViewModel(service, new DialogStub(), true);
        Assert.Equal(Money.Show(1700000), Assert.IsType<OverviewViewModel>(shell.Current).Available);
        shell.Index = 1;
        var journal = Assert.IsType<JournalViewModel>(shell.Current);
        journal.Search = "ПРОЕЗД";
        Assert.Single(journal.Rows);
        journal.DeleteCommand.Execute(journal.Rows[0].Item);
        Assert.Empty(journal.Rows);
        shell.Index = 2;
        var plans = Assert.IsType<PlansViewModel>(shell.Current);
        System.Windows.Input.ICommand contribute = plans.ContributeCommand;
        Assert.False(contribute.CanExecute(plans.Budgets.Single().Item));
        Assert.True(contribute.CanExecute(plans.Goals.Single().Item));
        shell.Index = 3;
        Assert.Single(Assert.IsType<StatisticsViewModel>(shell.Current).Slices);
        shell.Index = 4;
        var directory = Assert.IsType<DirectoryViewModel>(shell.Current);
        directory.ArchiveCommand.Execute(directory.Accounts.First().Item);
        shell.Index = 0;
        Assert.Equal(Money.Show(100000), Assert.IsType<OverviewViewModel>(shell.Current).Available);
    }

    [Fact]
    public void ParentBudgetIncludesChildrenAndCannotNestFurther()
    {
        var child = new Category("Овощи", Kind.Expense, "#5064CF", 2);
        service.Save(child);
        service.Save(new Entry(today, Kind.Expense, 900, 1, child.Id));
        var range = Period.Month(today);
        Assert.Equal(200900, service.Spending(service.Budgets[0], service.Totals(range)).Value);
        Assert.Equal(2, service.Journal(new Filter(range, CategoryId: 2)).Items.Count);
        Assert.Throws<RuleError>(() => service.Save(child with { Id = 0, Name = "Лук", ParentId = child.Id }));
        Assert.Throws<RuleError>(() => service.Save(service.Categories[1] with { Deleted = true }));
    }

    [Fact]
    public void GlobalLimitIsUniqueForEachMonth()
    {
        var limit = new Budget(Period.Month(today).Start, 400000, null);
        service.Save(limit);
        Assert.Equal(75, service.Spending(limit, service.Totals(Period.Month(today))).Percent);
        Assert.Throws<RuleError>(() => service.Save(limit with { Id = 0 }));
        service.Save(limit with { Id = 0, Month = limit.Month.AddMonths(1) });
        Assert.Equal(3, service.Budgets.Count);
    }

    [Fact]
    public void InvalidIntervalDoesNotReplaceLastAppliedRange()
    {
        var picker = new PeriodViewModel { Mode = 3, Start = "01.03.2026", End = "28.02.2026" };
        var original = picker.Range;
        picker.ApplyCommand.Execute(null);
        Assert.NotEmpty(picker.Error);
        Assert.Equal(original, picker.Range);
        picker.Start = "01.02.2026";
        picker.ApplyCommand.Execute(null);
        Assert.Equal(new Period(new(2026, 2, 1), new(2026, 2, 28)), picker.Range);
    }

    public void Dispose() => store.Dispose();
}
