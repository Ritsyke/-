using Core.Models;

namespace Core.Services;

public sealed class FinanceService(IStore store)
{
    public List<Account> Accounts { get; private set; } = store.All<Account>();
    public List<Category> Categories { get; private set; } = store.All<Category>();
    public List<Budget> Budgets { get; private set; } = store.All<Budget>();
    public List<Goal> Goals { get; private set; } = store.All<Goal>();

    public string CategoryName(int? id)
    {
        var c = Categories.Find(x => x.Id == id && !x.Deleted);
        if (c == null) return "Без категории";
        var parent = Categories.Find(x => x.Id == c.ParentId && !x.Deleted);
        return parent == null ? c.Name : $"{parent.Name} / {c.Name}";
    }

    public string AccountName(int id)
    {
        var a = Accounts.Single(x => x.Id == id);
        return a.Name + (a.Deleted ? " (удалён)" : a.Archived ? " (архив)" : "");
    }

    private static void CheckName(string name, IEnumerable<string> existing)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 50)
            throw new RuleError("Name", "Введите название от 1 до 50 символов.");
        if (existing.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase))
            throw new RuleError("Name", "Такое название уже занято.");
    }

    private static void CheckAmount(long amount)
    {
        if (amount <= 0 || amount > Money.Max) throw new RuleError("Amount", "Проверьте сумму.");
    }

    public void Save(Account a)
    {
        CheckName(a.Name, Accounts.Where(x => !x.Deleted && x.Id != a.Id).Select(x => x.Name));
        if (a.Opening is > Money.Max or < -Money.Max) throw new RuleError("Amount", "Слишком большая сумма.");
        store.Save(a);
        Accounts = store.All<Account>();
    }

    public void Save(Category c)
    {
        CheckName(c.Name, Categories.Where(x => !x.Deleted && x.Id != c.Id && x.Kind == c.Kind
            && x.ParentId == c.ParentId).Select(x => x.Name));
        if (c.Kind is not (Kind.Expense or Kind.Income)
            || Categories.Any(x => x.Id == c.Id && x.Kind != c.Kind))
            throw new RuleError("Type", "У существующей категории нельзя менять тип.");
        if (c.ParentId != null && (!Categories.Any(x => x.Id == c.ParentId && !x.Deleted
                && x.Id != c.Id && x.Kind == c.Kind && x.ParentId == null)
            || Categories.Any(x => x.ParentId == c.Id && !x.Deleted)))
            throw new RuleError("Parent", "Допустимы только два уровня одного типа.");
        if (c.Deleted && Categories.Any(x => x.ParentId == c.Id && !x.Deleted))
            throw new RuleError("Parent", "Сначала перенесите или удалите подкатегории.");
        store.Save(c);
        Categories = store.All<Category>();
    }

    public void Save(Budget b)
    {
        CheckAmount(b.Limit);
        if (b.Month.Day != 1) throw new RuleError("Date", "Укажите начало месяца.");
        if (b.CategoryId != null) CheckCategory(b.CategoryId, Kind.Expense);
        if (Budgets.Any(x => x.Id != b.Id && x.CategoryId == b.CategoryId && x.Month == b.Month))
            throw new RuleError("Category", "Такой лимит уже есть. Измените его в списке.");
        store.Save(b);
        Budgets = store.All<Budget>();
    }

    public void Save(Goal g)
    {
        CheckAmount(g.Target);
        CheckName(g.Name, Goals.Where(x => x.Id != g.Id).Select(x => x.Name));
        store.Save(g);
        Goals = store.All<Goal>();
    }

    private void CheckCategory(int? id, Kind kind)
    {
        if (!Categories.Any(x => x.Id == id && x.Kind == kind && !x.Deleted))
            throw new RuleError("Category", "Выберите категорию нужного типа. Создать её можно в разделе «Справочники».");
    }

    public void Save(Entry e)
    {
        CheckAmount(e.Amount);
        if (e.Comment.Length > 250) throw new RuleError("Comment", "Не более 250 символов.");
        bool Active(int? id) => Accounts.Any(x => x.Id == id && !x.Deleted && !x.Archived);
        if (!Active(e.AccountId)) throw new RuleError("Account", "Выберите активный счёт.");
        if (e.Kind == Kind.Transfer)
        {
            if (e.AccountId == e.DestinationId || !Active(e.DestinationId))
                throw new RuleError("Destination", "Выберите другой активный счёт.");
        }
        else if (e.Kind == Kind.Saving)
        {
            if (!Goals.Any(x => x.Id == e.GoalId)) throw new RuleError("Goal", "Выберите цель.");
        }
        else if (e.Kind is Kind.Expense or Kind.Income) CheckCategory(e.CategoryId, e.Kind);
        else throw new RuleError("Type", "Выберите вид операции.");

        if ((e.Kind != Kind.Transfer && e.DestinationId != null)
            || (e.Kind != Kind.Saving && e.GoalId != null)
            || (e.Kind is Kind.Transfer or Kind.Saving && e.CategoryId != null))
            throw new RuleError("Type", "Проверьте реквизиты операции.");
        store.Save(e);
    }

    public void Delete(Entry entry) => store.Remove(entry);
    public void Delete(Budget budget)
    {
        store.Remove(budget);
        Budgets = store.All<Budget>();
    }

    public Dictionary<int, long> Balances()
    {
        var changes = store.Movements();
        return Accounts.ToDictionary(a => a.Id, a => a.Opening + changes.GetValueOrDefault(a.Id));
    }

    public Dictionary<int, long> Savings() => store.Savings();
    public Page Journal(Filter filter, int page = 1) => store.ReadPage(filter, page);
    public List<Total> Totals(Period period) => store.Totals(period);
    public static Summary Summarize(List<Total> totals) =>
        new(totals.Where(x => x.Kind == Kind.Income).Sum(x => x.Amount),
            totals.Where(x => x.Kind == Kind.Expense).Sum(x => x.Amount));

    public Progress Spending(Budget budget, List<Total> monthly)
    {
        var spent = monthly.Where(x => x.Kind == Kind.Expense && (budget.CategoryId == null
            || x.CategoryId == budget.CategoryId || Categories.Any(c => c.Id == x.CategoryId
                && !c.Deleted && c.ParentId == budget.CategoryId))).Sum(x => x.Amount);
        return new(spent, budget.Limit);
    }

    public List<Slice> Distribution(List<Total> totals, Kind kind)
    {
        var items = totals.Where(x => x.Kind == kind).ToList();
        var sum = items.Sum(x => x.Amount);
        if (sum == 0) return [];
        return items.GroupBy(t => Categories.Find(c => c.Id == t.CategoryId && !c.Deleted))
            .Select(g =>
            {
                var value = g.Sum(t => t.Amount);
                return new Slice(CategoryName(g.Key?.Id), g.Key?.Color ?? "#8795AB", value, value * 100m / sum);
            }).OrderByDescending(x => x.Value).ToList();
    }
}
