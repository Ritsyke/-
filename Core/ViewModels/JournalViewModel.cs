using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Services;

namespace Core.ViewModels;

public record JournalRow(Entry Item, string Details, string Color)
{
    public string Date => EditorViewModel.Format(Item.Date);
    public string Type => EditorViewModel.Kinds[(int)Item.Kind];
    public string Amount => (Item.Kind switch { Kind.Income => "+", Kind.Expense => "−", _ => "" }) + Money.Show(Item.Amount);
}

public partial class JournalViewModel : PageViewModel
{
    public PeriodViewModel Dates { get; } = new();
    [ObservableProperty] private List<Choice> accounts = [];
    [ObservableProperty] private List<Choice> categories = [];
    [ObservableProperty] private int? accountId = 0;
    [ObservableProperty] private int? categoryId = -1;
    [ObservableProperty] private string search = "";
    [ObservableProperty] private List<JournalRow> rows = [];
    [ObservableProperty] private string counter = "";
    private int page = 1;
    private int pages = 1;
    private bool updating;

    public JournalViewModel(FinanceService finance, IDialogs dialogs) : base(finance, dialogs)
    {
        Dates.Changed += ResetPage;
    }

    public override void Refresh()
    {
        updating = true;
        var a = AccountId;
        var c = CategoryId;
        Accounts = [new(0, "Все счета"), .. Finance.Accounts.Select(x => new Choice(x.Id, Finance.AccountName(x.Id)))];
        Categories = [new(-1, "Все категории"), new(0, "Без категории"), .. Finance.Categories.Where(x => !x.Deleted)
            .Select(x => new Choice(x.Id, $"{Finance.CategoryName(x.Id)} · {EditorViewModel.Kinds[(int)x.Kind]}"))];
        AccountId = Accounts.Any(x => x.Id == a) ? a : 0;
        CategoryId = Categories.Any(x => x.Id == c) ? c : -1;
        updating = false;
        Read();
    }

    private void ResetPage()
    {
        if (updating) return;
        page = 1;
        Read();
    }
    partial void OnSearchChanged(string value) => ResetPage();
    partial void OnAccountIdChanged(int? value) => ResetPage();
    partial void OnCategoryIdChanged(int? value) => ResetPage();

    private void Read()
    {
        var query = new Filter(Dates.Range, Search, AccountId > 0 ? AccountId : null, CategoryId >= 0 ? CategoryId : null);
        var result = Finance.Journal(query, page);
        page = result.Number;
        pages = result.Pages;
        Counter = $"{page} из {pages}";
        Rows = result.Items.Select(ToRow).ToList();
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }

    private JournalRow ToRow(Entry e)
    {
        var source = Finance.AccountName(e.AccountId);
        var details = e.Kind switch
        {
            Kind.Transfer => $"{source} → {Finance.AccountName(e.DestinationId!.Value)}",
            Kind.Saving => $"{source} → {Finance.Goals.Single(g => g.Id == e.GoalId).Name}",
            _ => $"{source} · {Finance.CategoryName(e.CategoryId)}"
        };
        var color = Finance.Categories.Find(c => c.Id == e.CategoryId && !c.Deleted)?.Color ?? "#8795AB";
        return new(e, details, color);
    }

    private bool CanPrevious() => page > 1;
    private bool CanNext() => page < pages;
    [RelayCommand(CanExecute = nameof(CanPrevious))] private void Previous() { page--; Read(); }
    [RelayCommand(CanExecute = nameof(CanNext))] private void Next() { page++; Read(); }
}
