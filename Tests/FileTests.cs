using Core.Models;
using Core.Services;
using Data;
using Microsoft.Data.Sqlite;
using System.Diagnostics;
using Xunit.Abstractions;

namespace Tests;

public sealed class FileTests(ITestOutputHelper output) : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
    private readonly DateOnly day = new(2026, 11, 5);

    [Fact]
    public void FirstRunAndReopen()
    {
        using (var db = new SqliteStore(path))
        {
            var service = new FinanceService(db);
            Assert.Empty(service.Balances());
            Demo.Fill(service, day);
        }
        using var reopened = new SqliteStore(path);
        Assert.Equal(1_600_000, new FinanceService(reopened).Balances()[1]);
    }

    [Fact]
    public void DamagedFileStaysIntact()
    {
        var bytes = "not a database"u8.ToArray();
        File.WriteAllBytes(path, bytes);
        Assert.Throws<SqliteException>(() => new SqliteStore(path));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void ExclusiveLockRejectsWriteAndRollbackPreservesBalance()
    {
        using var db = new SqliteStore(path);
        var service = new FinanceService(db);
        Demo.Fill(service, day);
        using var other = new SqliteConnection($"Data Source={path};Pooling=False");
        other.Open();
        using var command = other.CreateCommand();
        command.CommandText = "BEGIN EXCLUSIVE";
        command.ExecuteNonQuery();
        var error = Assert.Throws<SqliteException>(() => service.Save(new Entry(day, Kind.Transfer, 123, 1, DestinationId: 2)));
        Assert.Equal(5, error.SqliteErrorCode);
        command.CommandText = "ROLLBACK";
        command.ExecuteNonQuery();
        Assert.Equal(100_000, service.Balances()[2]);
    }

    [Fact, Trait("Category", "Load")]
    public void Journal50000()
    {
        using var db = new SqliteStore(path);
        var service = new FinanceService(db);
        service.Save(new Account("Карта", 0));
        service.Save(new Category("Еда", Kind.Expense, "#5064CF"));
        using (var writer = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            writer.Open();
            using var command = writer.CreateCommand();
            command.CommandText = """
                WITH RECURSIVE seq(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM seq WHERE i<50000)
                INSERT INTO Entry (Date,Kind,Amount,AccountId,CategoryId,Comment,NormalizedComment)
                SELECT '2026-11-05', 0, i, 1, 1, 'Чек '||i, 'ЧЕК '||i FROM seq
                """;
            Assert.Equal(50000, command.ExecuteNonQuery());
        }
        var filter = new Filter(Period.Month(day));
        var timer = Stopwatch.StartNew();
        var page = service.Journal(filter);
        var read = timer.ElapsedMilliseconds;
        timer.Restart();
        service.Save(new Entry(day, Kind.Expense, 1200, 1, 1));
        var write = timer.ElapsedMilliseconds;
        output.WriteLine($"50000 | page: {read} ms | save: {write} ms");
        Assert.Equal(1000, page.Pages);
        Assert.Equal(50, page.Items.Count);
        Assert.Equal(50000, page.Items.First().Id);
        Assert.Single(service.Journal(filter with { Search = "чек 50000" }).Items);
        Assert.Equal(1001, service.Journal(filter).Pages);
        Assert.InRange(read, 0, 2000);
        Assert.InRange(write, 0, 2000);
    }

    public void Dispose() => File.Delete(path);
}
