namespace Core.Models;

public enum Kind
{
    Expense = 0,
    Income = 1,
    Transfer = 2,
    Saving = 3
}

public interface IEntity
{
    int Id { get; set; }
}

public record Account(string Name, long Opening, bool Archived = false, bool Deleted = false) : IEntity
{
    public int Id { get; set; }
}

public record Category(string Name, Kind Kind, string Color, int? ParentId = null, bool Deleted = false) : IEntity
{
    public int Id { get; set; }
}

public record Goal(string Name, long Target, DateOnly Deadline) : IEntity
{
    public int Id { get; set; }
}

public record Budget(DateOnly Month, long Limit, int? CategoryId) : IEntity
{
    public int Id { get; set; }
}

public record Entry(DateOnly Date, Kind Kind, long Amount, int AccountId,
    int? CategoryId = null, int? DestinationId = null, int? GoalId = null, string Comment = "") : IEntity
{
    public int Id { get; set; }
    public string SearchKey => Comment.ToUpperInvariant();
}
