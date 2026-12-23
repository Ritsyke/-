using Core.Models;

namespace Core.Services;

public interface IStore
{
    List<T> All<T>() where T : class, IEntity;
    void Save<T>(T row) where T : class, IEntity;
    void Remove<T>(T row) where T : class, IEntity;
    Page ReadPage(Filter filter, int page);
    List<Total> Totals(Period period);
    Dictionary<int, long> Movements();
    Dictionary<int, long> Savings();
}
