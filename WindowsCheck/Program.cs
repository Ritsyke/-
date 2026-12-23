using Core.Models;
using Core.Services;
using Core.ViewModels;
using Data;
using Desktop;
using Desktop.Views;
using Microsoft.Data.Sqlite;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace WindowsCheck;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
        try { Check(file); }
        finally { File.Delete(file); }
    }

    private static void Check(string file)
    {
        var errors = new StringWriter();
        var trace = PresentationTraceSources.DataBindingSource;
        trace.Switch.Level = SourceLevels.Error;
        trace.Listeners.Add(new TextWriterTraceListener(errors));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary { Source = new Uri("/FinanceManager;component/Themes/Light.xaml", UriKind.Relative) };
        using var store = new SqliteStore(file);
        var service = new FinanceService(store);
        var day = DateOnly.FromDateTime(DateTime.Today);
        Demo.Fill(service, day);
        using (var connection = new SqliteConnection($"Data Source={file};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                WITH RECURSIVE seq(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM seq WHERE i<49996)
                INSERT INTO Entry (Date,Kind,Amount,AccountId,CategoryId,Comment,NormalizedComment)
                SELECT $day,0,1,1,2,'Чек','ЧЕК' FROM seq
                """;
            cmd.Parameters.AddWithValue("$day", day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            cmd.ExecuteNonQuery();
        }

        var shell = new ShellViewModel(service, new Dialogs(), true);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        void Flush() => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Flush();
        var timer = Stopwatch.StartNew();
        shell.Index = 1;
        Flush();
        var read = timer.ElapsedMilliseconds;
        var journal = (JournalViewModel)shell.Current;
        if (journal.Rows.Count != 50) throw new Exception("Журнал не заполнен.");
        timer.Restart();
        service.Save(new Entry(day, Kind.Expense, 100, 1, 2));
        journal.Refresh();
        Flush();
        var write = timer.ElapsedMilliseconds;
        Console.WriteLine($"50000 | journal UI: {read} ms | save + refresh: {write} ms");
        for (var i = 2; i < 5; i++)
        {
            shell.Index = i;
            Flush();
        }
        foreach (var item in new IEntity[] { journal.Rows.First().Item, service.Budgets.First(),
                     service.Goals.First(), service.Categories.First(), service.Accounts.First() })
        {
            var editor = new EditorWindow { DataContext = new EditorViewModel(service, item), Owner = window };
            editor.Show();
            Flush();
            editor.Close();
        }
        window.Close();
        trace.Flush();
        if (errors.GetStringBuilder().Length > 0) throw new Exception(errors.ToString());
        if (read > 2000 || write > 2000) throw new Exception("Превышено время из ТЗ.");
        Console.WriteLine("WPF check OK");
        app.Shutdown();
    }
}
