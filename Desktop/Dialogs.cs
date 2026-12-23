using Core.ViewModels;
using Desktop.Views;
using System.Windows;

namespace Desktop;

public sealed class Dialogs : IDialogs
{
    public bool Edit(EditorViewModel editor)
    {
        var dialog = new EditorWindow { Owner = Application.Current.MainWindow, DataContext = editor };
        editor.Saved += () => dialog.DialogResult = true;
        return dialog.ShowDialog() == true;
    }

    public bool Confirm(string message) => MessageBox.Show(Application.Current.MainWindow, message, "Подтверждение",
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    public void Inform(string message) => MessageBox.Show(Application.Current.MainWindow, message, "Личные финансы");
}
