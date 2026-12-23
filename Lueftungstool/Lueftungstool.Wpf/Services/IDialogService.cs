namespace Lueftungstool.Wpf.Services;

public interface IDialogService
{
    void ShowError(string message, string title);
    void ShowWarning(string message, string title);
    void ShowInfo(string message, string title);
    bool ShowConfirmation(string message, string title);
    string? ShowOpenFileDialog(string filter, string? title = null);
    string? ShowSaveFileDialog(string filter, string defaultExt, string? fileName = null);
}
