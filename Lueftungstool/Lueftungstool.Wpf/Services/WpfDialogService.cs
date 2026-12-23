using Lueftungstool.Wpf.Dialogs;
using Microsoft.Win32;
using System.Windows;

namespace Lueftungstool.Wpf.Services;

public class WpfDialogService : IDialogService
{
    public void ShowError(string message, string title)
        => StyledMessageDialog.ShowError(message, title);

    public void ShowWarning(string message, string title)
        => StyledMessageDialog.ShowWarning(message, title);

    public void ShowInfo(string message, string title)
        => StyledMessageDialog.ShowInfo(message, title);

    public bool ShowConfirmation(string message, string title)
        => StyledMessageDialog.ShowConfirmation(message, title);

    public UngespeichertEntscheid ShowSaveChangesPrompt(string message, string title)
        => StyledMessageDialog.ShowSaveChanges(message, title);

    public string? ShowOpenFileDialog(string filter, string? title = null)
    {
        var dlg = new OpenFileDialog { Filter = filter };
        if (title != null) dlg.Title = title;
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? ShowSaveFileDialog(string filter, string defaultExt, string? fileName = null)
    {
        var dlg = new SaveFileDialog { Filter = filter, DefaultExt = defaultExt };
        if (fileName != null) dlg.FileName = fileName;
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }
}
