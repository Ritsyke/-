using Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Data;

internal sealed class FinanceContext(SqliteConnection connection) : DbContext
{
    internal DbSet<Entry> Entries => Set<Entry>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite(connection);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        var entry = builder.Entity<Entry>();
        entry.ToTable("Entry");
        entry.HasIndex(e => new { e.Date, e.Id });
        entry.Property<string>("NormalizedComment").IsRequired();
        entry.HasOne<Account>().WithMany().HasForeignKey(e => e.AccountId);
        entry.HasOne<Account>().WithMany().HasForeignKey(e => e.DestinationId);
        entry.HasOne<Category>().WithMany().HasForeignKey(e => e.CategoryId);
        entry.HasOne<Goal>().WithMany().HasForeignKey(e => e.GoalId);
        builder.Entity<Category>().HasOne<Category>().WithMany().HasForeignKey(c => c.ParentId);
        var budget = builder.Entity<Budget>();
        budget.HasOne<Category>().WithMany().HasForeignKey(b => b.CategoryId);
        budget.HasIndex(b => new { b.Month, b.CategoryId }).IsUnique();
        budget.HasIndex(b => b.Month).HasFilter("CategoryId IS NULL").IsUnique();
        foreach (var key in builder.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            key.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
