using Core.Models;
using Core.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Data;

public sealed class SqliteStore : IStore, IDisposable
{
    public const int PageSize = 50;
    private readonly SqliteConnection connection;
    private const string Tables = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Account','Entry','Budget','Goal','Category')";

    public SqliteStore(string? path)
    {
        var existing = path != null && File.Exists(path);
        if (existing)
        {
            using var check = Connect(path!, SqliteOpenMode.ReadOnly);
            using var command = check.CreateCommand();
            command.CommandText = "PRAGMA quick_check";
            if (command.ExecuteScalar() as string != "ok") throw new InvalidDataException("Проверка базы не пройдена.");
            command.CommandText = Tables;
            if ((long)command.ExecuteScalar()! != 5) throw new InvalidDataException("Неизвестный формат базы.");
        }
        connection = Connect(path ?? ":memory:", existing ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadWriteCreate);
        try
        {
            using var db = new FinanceContext(connection);
            if (!existing)
            {
                db.Database.EnsureCreated();
                db.Database.ExecuteSqlRaw("PRAGMA journal_mode=DELETE");
            }
            else
            {
                _ = db.Entries.AsNoTracking().Take(1).ToList();
            }
        }
        catch { connection.Dispose(); throw; }
    }

    private static SqliteConnection Connect(string path, SqliteOpenMode mode)
    {
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false, ForeignKeys = true, DefaultTimeout = 1
        };
        var db = new SqliteConnection(settings.ToString());
        try { db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

    public List<T> All<T>() where T : class, IEntity
    {
        using var db = new FinanceContext(connection);
        return db.Set<T>().AsNoTracking().OrderBy(x => x.Id).ToList();
    }

    public void Save<T>(T row) where T : class, IEntity
    {
        using var db = new FinanceContext(connection);
        using var transaction = db.Database.BeginTransaction();
        if (row.Id == 0) db.Add(row);
        else db.Update(row);
        if (row is Entry entry)
            db.Entry(entry).Property("NormalizedComment").CurrentValue = entry.SearchKey;
        db.SaveChanges();
        transaction.Commit();
    }

    public void Remove<T>(T row) where T : class, IEntity
    {
        if (row is not Entry and not Budget) throw new InvalidOperationException("Справочники сохраняют историю.");
        using var db = new FinanceContext(connection);
        db.Remove(row);
        db.SaveChanges();
    }

    public Page ReadPage(Filter filter, int page)
    {
        using var db = new FinanceContext(connection);
        var q = db.Entries.AsNoTracking().Where(e => e.Date >= filter.Period.Start && e.Date <= filter.Period.End);
        if (filter.AccountId is int a) q = q.Where(e => e.AccountId == a || e.DestinationId == a);
        if (filter.CategoryId is int c)
        {
            var categories = db.Set<Category>();
            q = c == 0
                ? q.Where(e => categories.Any(x => x.Id == e.CategoryId && x.Deleted))
                : q.Where(e => e.CategoryId == c || categories.Any(x => x.Id == e.CategoryId && !x.Deleted && x.ParentId == c));
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var key = filter.Search.Trim().ToUpperInvariant();
            q = q.Where(e => EF.Property<string>(e, "NormalizedComment").Contains(key));
        }
        var pages = Math.Max(1, (q.Count() + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 1, pages);
        var rows = q.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToList();
        return new(rows, page, pages);
    }

    public List<Total> Totals(Period period)
    {
        using var db = new FinanceContext(connection);
        return db.Entries.Where(x => x.Date >= period.Start && x.Date <= period.End
                && (x.Kind == Kind.Income || x.Kind == Kind.Expense))
            .GroupBy(e => new { e.Kind, e.CategoryId })
            .Select(g => new Total(g.Key.Kind, g.Key.CategoryId, g.Sum(e => e.Amount))).ToList();
    }

    public Dictionary<int, long> Movements()
    {
        using var db = new FinanceContext(connection);
        var changes = db.Entries.GroupBy(e => e.AccountId)
            .Select(g => new { g.Key, Value = g.Sum(e => e.Kind == Kind.Income ? e.Amount : -e.Amount) })
            .ToDictionary(g => g.Key, g => g.Value);
        var incoming = db.Entries.Where(e => e.DestinationId != null).GroupBy(e => e.DestinationId!.Value)
            .Select(g => new { g.Key, Value = g.Sum(e => e.Amount) });
        foreach (var item in incoming)
            changes[item.Key] = changes.GetValueOrDefault(item.Key) + item.Value;
        return changes;
    }

    public Dictionary<int, long> Savings()
    {
        using var db = new FinanceContext(connection);
        return db.Entries.Where(e => e.GoalId != null).GroupBy(e => e.GoalId!.Value)
            .Select(g => new { g.Key, Value = g.Sum(e => e.Amount) }).ToDictionary(g => g.Key, g => g.Value);
    }

    public void Dispose() => connection.Dispose();
}
