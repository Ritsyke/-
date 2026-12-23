using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Services;
using System.Globalization;

namespace Core.ViewModels;

public record Choice(int Id, string Name);
public record Swatch(string Name, string Hex);

public partial class EditorViewModel : ObservableObject
{
    private readonly FinanceService finance;
    private readonly IEntity source;
    public event Action? Saved;
    public string Title { get; }
    public bool IsEntry => source is Entry;
    public bool IsCategory => source is Category;
    public bool IsBudget => source is Budget;
    public bool HasName => source is Account or Category or Goal;
    public bool HasType => IsEntry || IsCategory;
    public bool CanChangeType => !IsCategory || source.Id == 0;
    public bool HasAmount => !IsCategory;
    public bool HasDate => source is Entry or Goal or Budget;
    public bool NeedsCategory => IsBudget || (IsEntry && Type is 0 or 1);
    public bool NeedsDestination => IsEntry && Type == 2;
    public bool NeedsGoal => IsEntry && Type == 3;
    public string AmountTitle => source switch
    {
        Account => "Начальный баланс, ₽", Budget => "Лимит, ₽", Goal => "Целевая сумма, ₽", _ => "Сумма, ₽"
    };
    public string DateTitle => source switch
    {
        Goal => "Желаемая дата", Budget => "Любая дата нужного месяца", _ => "Дата операции"
    };
    public static string[] Kinds { get; } = ["Расход", "Доход", "Перевод", "Взнос в цель"];
    public string[] Types => IsCategory ? Kinds[..2] : Kinds;
    public Swatch[] Colors { get; } =
    [
        new("Индиго", "#5064CF"), new("Янтарный", "#E19A37"), new("Бирюзовый", "#088876"),
        new("Коралловый", "#DA5367"), new("Фиолетовый", "#9755C6"), new("Голубой", "#2489B8")
    ];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(NeedsCategory), nameof(NeedsDestination),
        nameof(NeedsGoal), nameof(Categories), nameof(Parents))]
    private int type;
    [ObservableProperty] private int? categoryId;
    [ObservableProperty] private int? parentId;
    public string Name { get; set; } = "";
    public string Amount { get; set; } = "";
    public string Date { get; set; } = "";
    public string Comment { get; set; } = "";
    public int? AccountId { get; set; }
    public int? DestinationId { get; set; }
    public int? GoalId { get; set; }
    public string Color { get; set; } = "#5064CF";
    public List<Choice> Accounts { get; }
    public List<Choice> Goals { get; }
    public List<Choice> Categories
    {
        get
        {
            var list = finance.Categories.Where(c => !c.Deleted && (int)c.Kind == Type)
                .Select(c => new Choice(c.Id, finance.CategoryName(c.Id))).OrderBy(x => x.Name).ToList();
            if (IsBudget) list.Insert(0, new(0, "Все расходы"));
            return list;
        }
    }

    public List<Choice> Parents => [new(0, "Верхний уровень"), .. finance.Categories
        .Where(c => !c.Deleted && (int)c.Kind == Type && c.ParentId == null && c.Id != source.Id)
        .Select(c => new Choice(c.Id, c.Name))];

    public EditorViewModel(FinanceService finance, IEntity source)
    {
        this.finance = finance;
        this.source = source;
        Accounts = finance.Accounts.Where(a => !a.Archived && !a.Deleted).Select(a => new Choice(a.Id, a.Name)).ToList();
        Goals = finance.Goals.Select(g => new Choice(g.Id, g.Name)).ToList();
        Title = (source.Id == 0 ? "Добавить" : "Изменить") + (source switch
        {
            Account => " счёт", Category => " категорию", Goal => " цель", Budget => " лимит", _ => " операцию"
        });
        switch (source)
        {
            case Account a:
                Name = a.Name; Amount = Money.Edit(a.Opening);
                break;
            case Category c:
                Name = c.Name; Type = (int)c.Kind; Color = c.Color; ParentId = c.ParentId ?? 0;
                break;
            case Goal g:
                Name = g.Name; Amount = Initial(g.Target); Date = Format(g.Deadline);
                break;
            case Budget b:
                CategoryId = b.CategoryId ?? 0; Amount = Initial(b.Limit); Date = Format(b.Month);
                break;
            case Entry e:
                Type = (int)e.Kind; Amount = Initial(e.Amount); Date = Format(e.Date); Comment = e.Comment;
                AccountId = e.AccountId == 0 ? Accounts.FirstOrDefault()?.Id : e.AccountId;
                DestinationId = e.DestinationId; GoalId = e.GoalId; CategoryId = e.CategoryId;
                break;
        }
    }

    private static string Initial(long amount) => amount == 0 ? "" : Money.Edit(amount);
    public static string Format(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    public static DateOnly ParseDate(string date)
    {
        if (!DateOnly.TryParseExact(date.Trim(), "dd.MM.yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var value))
            throw new RuleError("Date", "Введите существующую дату в формате ДД.ММ.ГГГГ.");
        return value;
    }

    partial void OnTypeChanged(int value)
    {
        CategoryId = null;
        ParentId = 0;
    }

    private RuleError? error;
    public string this[string field] => error?.Field == field ? error.Message : "";

    [RelayCommand]
    private void Save()
    {
        try
        {
            var amount = HasAmount ? Money.Parse(Amount, source is Account) : 0;
            var date = HasDate ? ParseDate(Date) : default;
            switch (source)
            {
                case Account a:
                    finance.Save(a with { Name = Name.Trim(), Opening = amount });
                    break;
                case Category c:
                    finance.Save(c with { Name = Name.Trim(), Kind = (Kind)Type, Color = Color,
                        ParentId = ParentId is > 0 ? ParentId : null });
                    break;
                case Budget b:
                    if (CategoryId == null) throw new RuleError("Category", "Выберите область лимита.");
                    finance.Save(b with { Month = Period.Month(date).Start, Limit = amount,
                        CategoryId = CategoryId == 0 ? null : CategoryId });
                    break;
                case Goal g:
                    finance.Save(g with { Name = Name.Trim(), Target = amount, Deadline = date });
                    break;
                case Entry e:
                    finance.Save(new Entry(date, (Kind)Type, amount, AccountId ?? 0,
                        NeedsCategory ? CategoryId : null, NeedsDestination ? DestinationId : null,
                        NeedsGoal ? GoalId : null, Comment.Trim()) { Id = e.Id });
                    break;
            }
            Saved?.Invoke();
        }
        catch (RuleError ex)
        {
            error = ex;
            OnPropertyChanged("Item[]");
        }
    }
}
