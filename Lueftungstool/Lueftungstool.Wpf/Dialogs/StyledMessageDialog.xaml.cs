using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Wpf.Dialogs;

public enum StyledMessageType
{
    Info,
    Warning,
    Error,
    Question
}

public partial class StyledMessageDialog : Window
{
    public bool Result { get; private set; }

    // Schliessen ohne Wahl (Esc, Alt+F4) heisst: beim Projekt bleiben.
    private UngespeichertEntscheid _entscheid = UngespeichertEntscheid.Abbrechen;

    private StyledMessageDialog()
    {
        InitializeComponent();
    }

    public static void ShowInfo(string message, string title, Window? owner = null)
        => Show(message, title, StyledMessageType.Info, false, owner);

    public static void ShowWarning(string message, string title, Window? owner = null)
        => Show(message, title, StyledMessageType.Warning, false, owner);

    public static void ShowError(string message, string title, Window? owner = null)
        => Show(message, title, StyledMessageType.Error, false, owner);

    public static bool ShowConfirmation(string message, string title, Window? owner = null)
    {
        var dlg = Create(message, title, StyledMessageType.Question, true, owner);
        dlg.ShowDialog();
        return dlg.Result;
    }

    /// <summary>
    /// Rückfrage bei ungespeicherten Änderungen mit drei Wegen: «Speichern», «Nicht speichern»,
    /// «Abbrechen». Wird der Dialog ohne Wahl geschlossen, gilt «Abbrechen».
    /// </summary>
    public static UngespeichertEntscheid ShowSaveChanges(string message, string title, Window? owner = null)
    {
        var dlg = Create(message, title, StyledMessageType.Question, true, owner);
        dlg.PrimaryButton.Content = "Speichern";
        dlg.SecondaryButton.Content = "Nicht speichern";
        dlg.TertiaryButton.Visibility = Visibility.Visible;
        dlg.TertiaryButton.IsCancel = true;
        dlg.ShowDialog();
        return dlg._entscheid;
    }

    private static void Show(string message, string title, StyledMessageType type, bool showCancel, Window? owner)
    {
        var dlg = Create(message, title, type, showCancel, owner);
        dlg.ShowDialog();
    }

    private static StyledMessageDialog Create(string message, string title, StyledMessageType type, bool showCancel, Window? owner)
    {
        var dlg = new StyledMessageDialog();
        dlg.Owner = owner ?? FindOwnerWindow();
        dlg.TitleText.Text = title;
        dlg.MessageText.Text = message;

        ApplyType(dlg, type);

        if (showCancel)
        {
            dlg.SecondaryButton.Visibility = Visibility.Visible;
            dlg.PrimaryButton.Content = "Ja";
            dlg.SecondaryButton.Content = "Nein";
        }

        return dlg;
    }

    private static void ApplyType(StyledMessageDialog dlg, StyledMessageType type)
    {
        switch (type)
        {
            case StyledMessageType.Info:
                dlg.IconGlyph.Text = "";
                dlg.IconBorder.Background = (Brush)dlg.FindResource("PrimaryLight");
                dlg.IconGlyph.Foreground = (Brush)dlg.FindResource("PrimaryColor");
                break;
            case StyledMessageType.Warning:
                dlg.IconGlyph.Text = "";
                dlg.IconBorder.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF3, 0xE0));
                dlg.IconGlyph.Foreground = (Brush)dlg.FindResource("WarningColor");
                break;
            case StyledMessageType.Error:
                dlg.IconGlyph.Text = "";
                dlg.IconBorder.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xE5, 0xE5));
                dlg.IconGlyph.Foreground = (Brush)dlg.FindResource("ErrorColor");
                break;
            case StyledMessageType.Question:
                dlg.IconGlyph.Text = "";
                dlg.IconBorder.Background = (Brush)dlg.FindResource("PrimaryLight");
                dlg.IconGlyph.Foreground = (Brush)dlg.FindResource("PrimaryColor");
                break;
        }
    }

    private static Window? FindOwnerWindow()
    {
        foreach (Window w in Application.Current.Windows)
        {
            if (w.IsActive)
                return w;
        }
        foreach (Window w in Application.Current.Windows)
        {
            if (w is MainWindow)
                return w;
        }
        return null;
    }

    private void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        Result = true;
        _entscheid = UngespeichertEntscheid.Speichern;
        Close();
    }

    private void SecondaryButton_Click(object sender, RoutedEventArgs e)
    {
        Result = false;
        _entscheid = UngespeichertEntscheid.Verwerfen;
        Close();
    }

    private void TertiaryButton_Click(object sender, RoutedEventArgs e)
    {
        _entscheid = UngespeichertEntscheid.Abbrechen;
        Close();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
            DragMove();
    }
}
