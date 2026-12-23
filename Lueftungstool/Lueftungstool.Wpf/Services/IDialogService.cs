namespace Lueftungstool.Wpf.Services;

public interface IDialogService
{
    void ShowError(string message, string title);
    void ShowWarning(string message, string title);
    void ShowInfo(string message, string title);
    bool ShowConfirmation(string message, string title);

    /// <summary>
    /// Fragt, was mit ungespeicherten Änderungen geschehen soll: speichern, verwerfen oder beim
    /// Projekt bleiben. Schliessen ohne Wahl heisst: beim Projekt bleiben.
    /// </summary>
    UngespeichertEntscheid ShowSaveChangesPrompt(string message, string title);
    string? ShowOpenFileDialog(string filter, string? title = null);
    string? ShowSaveFileDialog(string filter, string defaultExt, string? fileName = null);
}
