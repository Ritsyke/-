using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Services;

namespace Core.ViewModels;

public record PlanRow(IEntity Item, string Name, Progress Progress, bool IsGoal)
{
    public bool IsBudget => !IsGoal;
    public string Description => $"{Money.Show(Progress.Value)} из {Money.Show(Progress.Target)}";
    public string Percent => $"{Progress.Percent:0.##}%";
    public string Status => Progress.Remaining switch
    {
        <= 0 when IsGoal => "Цель достигнута",
        < 0 => "Превышение на " + Money.Show(-Progress.Remaining),
        0 => "Лимит исчерпан",
        _ => "Осталось " + Money.Show(Progress.Remaining)
    };
    public string Color => IsGoal ? "#5064CF" : Progress.Level switch
    {
        Level.Exceeded => "#C1324E", Level.Warning => "#D4851A", _ => "#088876"
    };
}

public partial class PlansViewModel(FinanceService finance, IDialogs dialogs) : PageViewModel(finance, dialogs)
{
    private DateOnly month = Period.Month(Today).Start;
    public string Month => month.ToString("MMMM yyyy");
    [ObservableProperty] private List<PlanRow> budgets = [];
    [ObservableProperty] private List<PlanRow> goals = [];

    public override void Refresh()
    {
        var totals = Finance.Totals(Period.Month(month));
        var savings = Finance.Savings();
        Budgets = Finance.Budgets.Where(b => b.Month == month)
            .Select(b => new PlanRow(b, b.CategoryId == null ? "Все расходы" : Finance.CategoryName(b.CategoryId),
                Finance.Spending(b, totals), false)).ToList();
        Goals = Finance.Goals.Select(g => new PlanRow(g, $"{g.Name} · до {g.Deadline:dd.MM.yyyy}",
            new(savings.GetValueOrDefault(g.Id), g.Target), true)).ToList();
    }

    private void Shift(int delta)
    {
        if (delta < 0 && month == DateOnly.MinValue || delta > 0 && month == new DateOnly(9999, 12, 1)) return;
        month = month.AddMonths(delta);
        OnPropertyChanged(nameof(Month));
        Refresh();
    }

    [RelayCommand] private void Previous() => Shift(-1);
    [RelayCommand] private void Next() => Shift(1);
    [RelayCommand] private void NewBudget() => Edit(new Budget(month, 0, null));
    [RelayCommand] private void NewGoal() => Edit(new Goal("", 0, Today.AddMonths(6)));
    private static bool CanContribute(IEntity? item) => item is Goal;

    [RelayCommand(CanExecute = nameof(CanContribute))]
    private void Contribute(IEntity? item)
    {
        if (item is Goal goal) Edit(new Entry(Today, Kind.Saving, 0, 0, GoalId: goal.Id));
    }
}

public record SliceRow(Slice Data)
{
    public string Caption => $"{Money.Show(Data.Value)}   ·   {Data.Percent:0.0}%";
}

public partial class StatisticsViewModel : PageViewModel
{
    public PeriodViewModel Dates { get; } = new();
    public string[] Types { get; } = ["Расходы", "Доходы"];
    [ObservableProperty] private int type;
    [ObservableProperty] private SummaryRow? summary;
    [ObservableProperty] private List<SliceRow> slices = [];

    public StatisticsViewModel(FinanceService finance, IDialogs dialogs) : base(finance, dialogs)
    {
        Dates.Changed += Refresh;
    }

    partial void OnTypeChanged(int value) => Refresh();

    public override void Refresh()
    {
        var totals = Finance.Totals(Dates.Range);
        Summary = new(FinanceService.Summarize(totals));
        Slices = Finance.Distribution(totals, (Kind)Type).Select(x => new SliceRow(x)).ToList();
    }
}
