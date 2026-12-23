using Core.Services;
using Core.ViewModels;
using Data;
using Desktop.Views;
using Microsoft.Data.Sqlite;
using System.Globalization;
using System.IO;
using System.Windows;

namespace Desktop;

public partial class App : Application
{
    private SqliteStore? store;
    private Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            Fail(args.Exception);
        };

        try
        {
            var demo = e.Args.Contains("--demo");
            string? path = null;
            if (!demo)
            {
                instance = new Mutex(true, @"Local\FinanceManager_2407", out var created);
                if (!created)
                {
                    MessageBox.Show("Приложение уже открыто.", "Личные финансы");
                    Shutdown();
                    return;
                }
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinanceManager");
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, "finance.db");
            }
            store = new SqliteStore(path);
            var service = new FinanceService(store);
            if (demo) Demo.Fill(service, DateOnly.FromDateTime(DateTime.Today));
            MainWindow = new MainWindow { DataContext = new ShellViewModel(service, new Dialogs(), demo) };
            MainWindow.Show();
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void Fail(Exception ex)
    {
        var reason = ex.GetBaseException() switch
        {
            SqliteException { SqliteErrorCode: 5 or 6 } => "База занята. Закройте другие программы, работающие с файлом.",
            SqliteException { SqliteErrorCode: 11 or 26 } or InvalidDataException =>
                "Файл базы повреждён или имеет неизвестный формат. Сохраните его копию и проверьте резервную копию.",
            SqliteException or IOException or UnauthorizedAccessException =>
                "Ошибка доступа к базе. Проверьте блокировку файла, права доступа и свободное место.",
            _ => "Приложение не может продолжить работу."
        };
        MessageBox.Show($"{reason}\n\n{ex.GetBaseException().Message}\n\nПрограмма будет закрыта.",
            "Личные финансы", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        store?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
