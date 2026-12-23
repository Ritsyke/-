using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Services;

namespace Core.ViewModels;

public partial class PeriodViewModel : ObservableObject
{
    public event Action? Changed;
    public string[] Modes { get; } = ["День", "Неделя", "Месяц", "Интервал"];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Custom))]
    private int mode = 2;
    [ObservableProperty] private string start = "";
    [ObservableProperty] private string end = "";
    [ObservableProperty] private string error = "";
    public bool Custom => Mode == 3;
    public Period Range { get; private set; }

    public PeriodViewModel() => Set(Period.Month(DateOnly.FromDateTime(DateTime.Today)));

    private void Set(Period range)
    {
        Range = range;
        Start = EditorViewModel.Format(range.Start);
        End = EditorViewModel.Format(range.End);
        Error = "";
        Changed?.Invoke();
    }

    partial void OnModeChanged(int value)
    {
        var day = DateOnly.FromDateTime(DateTime.Today);
        Set(value switch { 0 => new(day, day), 1 => Period.Week(day), 2 => Period.Month(day), _ => Range });
    }

    [RelayCommand]
    private void Apply()
    {
        try
        {
            var from = EditorViewModel.ParseDate(Start);
            var to = Custom ? EditorViewModel.ParseDate(End) : from;
            if (from > to) throw new RuleError("Date", "Начало периода позже его окончания.");
            Set(Mode switch { 1 => Period.Week(from), 2 => Period.Month(from), _ => new(from, to) });
        }
        catch (RuleError e) { Error = e.Message; }
    }
}
