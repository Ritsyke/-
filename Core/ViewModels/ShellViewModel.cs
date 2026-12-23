using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Services;

namespace Core.ViewModels;

public interface IDialogs
{
    bool Edit(EditorViewModel editor);
    bool Confirm(string message);
    void Inform(string message);
}

public partial class ShellViewModel : ObservableObject
{
    public string[] Sections { get; } = ["Обзор", "Журнал операций", "Бюджеты и цели", "Статистика", "Справочники"];
    private readonly PageViewModel[] pages;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Current), nameof(Heading))]
    private int index;
    public string Heading => Sections[Math.Max(0, Index)];
    public PageViewModel Current => pages[Math.Max(0, Index)];
    public string Mode { get; }

    public ShellViewModel(FinanceService finance, IDialogs dialogs, bool demo)
    {
        Mode = demo ? "Деморежим • до закрытия" : "Личная база • RUB";
        pages = [new OverviewViewModel(finance, dialogs), new JournalViewModel(finance, dialogs),
            new PlansViewModel(finance, dialogs), new StatisticsViewModel(finance, dialogs),
            new DirectoryViewModel(finance, dialogs)];
        Current.Refresh();
    }

    partial void OnIndexChanged(int value) => Current.Refresh();
}

public abstract partial class PageViewModel(FinanceService finance, IDialogs dialogs) : ObservableObject
{
    protected FinanceService Finance { get; } = finance;
    protected IDialogs Dialogs { get; } = dialogs;
    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    public abstract void Refresh();

    [RelayCommand]
    protected void Edit(IEntity row)
    {
        if (Dialogs.Edit(new EditorViewModel(Finance, row))) Refresh();
    }

    [RelayCommand]
    private void NewEntry()
    {
        if (!Finance.Accounts.Any(a => !a.Deleted && !a.Archived))
        {
            Dialogs.Inform("Сначала добавьте счёт и категории в разделе «Справочники».");
            return;
        }
        Edit(new Entry(Today, Kind.Expense, 0, 0));
    }

    [RelayCommand]
    private void Delete(IEntity row)
    {
        var question = row switch
        {
            Account a => $"Удалить счёт «{a.Name}»? Операции останутся в журнале.",
            Category c => $"Удалить «{c.Name}»? Операции станут «Без категории».",
            Budget => "Удалить выбранный лимит?",
            _ => "Удалить операцию и пересчитать остатки?"
        };
        if (!Dialogs.Confirm(question)) return;
        try
        {
            switch (row)
            {
                case Entry e: Finance.Delete(e); break;
                case Budget b: Finance.Delete(b); break;
                case Account a: Finance.Save(a with { Deleted = true }); break;
                case Category c: Finance.Save(c with { Deleted = true }); break;
            }
            Refresh();
        }
        catch (RuleError e) { Dialogs.Inform(e.Message); }
    }
}

public record SummaryRow(Summary Data)
{
    public string Income => Money.Show(Data.Income);
    public string Expense => Money.Show(Data.Expense);
    public string Net => Money.Show(Data.Net);
}
public record AccountRow(Account Item, string Balance)
{
    public string Action => Item.Archived ? "Вернуть" : "В архив";
    public string Status => Item.Archived ? "Архив" : "Активен";
}
public record CategoryRow(Category Item, string Name)
{
    public string Type => EditorViewModel.Kinds[(int)Item.Kind];
}

public partial class OverviewViewModel(FinanceService finance, IDialogs dialogs) : PageViewModel(finance, dialogs)
{
    [ObservableProperty] private SummaryRow? summary;
    [ObservableProperty] private List<AccountRow> accounts = [];
    [ObservableProperty] private string available = "";
    public string Month => Today.ToString("MMMM yyyy");
    [RelayCommand] private void NewAccount() => Edit(new Account("", 0));

    public override void Refresh()
    {
        Summary = new(FinanceService.Summarize(Finance.Totals(Period.Month(Today))));
        var balances = Finance.Balances();
        var active = Finance.Accounts.Where(a => !a.Deleted && !a.Archived).ToList();
        Accounts = active.Select(a => new AccountRow(a, Money.Show(balances[a.Id]))).ToList();
        Available = Money.Show(active.Sum(a => balances[a.Id]));
    }
}

public partial class DirectoryViewModel(FinanceService finance, IDialogs dialogs) : PageViewModel(finance, dialogs)
{
    [ObservableProperty] private List<AccountRow> accounts = [];
    [ObservableProperty] private List<CategoryRow> categories = [];

    public override void Refresh()
    {
        var balances = Finance.Balances();
        Accounts = Finance.Accounts.Where(a => !a.Deleted)
            .Select(a => new AccountRow(a, Money.Show(balances[a.Id]))).ToList();
        Categories = Finance.Categories.Where(c => !c.Deleted)
            .Select(c => new CategoryRow(c, Finance.CategoryName(c.Id))).OrderBy(x => x.Name).ToList();
    }

    [RelayCommand] private void NewAccount() => Edit(new Account("", 0));
    [RelayCommand] private void NewCategory() => Edit(new Category("", Kind.Expense, "#5064CF"));
    [RelayCommand]
    private void Archive(Account row)
    {
        Finance.Save(row with { Archived = !row.Archived });
        Refresh();
    }
}
