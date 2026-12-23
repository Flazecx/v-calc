using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Basisklasse für modale Dialoge mit einheitlichem Chrome nach dem Vorbild
/// von StyledMessageDialog: randloses Fenster mit Karten-Optik, Header
/// (Icon-Glyph + <see cref="Window.Title"/>, per Maus verschiebbar,
/// Schliessen-Button), Body (= Window.Content) und optionaler
/// <see cref="Footer"/>-Buttonleiste.
///
/// Verwendung im XAML: Root-Element <c>&lt;dialogs:DialogBase x:Class="..."&gt;</c>,
/// Code-Behind erbt von DialogBase statt Window. Buttons in
/// <c>&lt;dialogs:DialogBase.Footer&gt;</c> legen; Breite über die
/// DialogWidthSmall/Medium/Large-Tokens.
///
/// Style/Template: Styles/DialogStyles.xaml (impliziter Key = typeof(DialogBase)).
/// </summary>
public class DialogBase : Window
{
    public static readonly DependencyProperty IconGlyphProperty = DependencyProperty.Register(
        nameof(IconGlyph), typeof(string), typeof(DialogBase),
        new PropertyMetadata("")); // Segoe MDL2 "Info"

    public static readonly DependencyProperty FooterProperty = DependencyProperty.Register(
        nameof(Footer), typeof(object), typeof(DialogBase),
        new PropertyMetadata(null));

    public static readonly DependencyProperty ShowCloseButtonProperty = DependencyProperty.Register(
        nameof(ShowCloseButton), typeof(bool), typeof(DialogBase),
        new PropertyMetadata(true));

    /// <summary>Segoe-MDL2-Assets-Glyph im runden Header-Icon (Default: Info &#xE946;).</summary>
    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    /// <summary>Inhalt der Buttonleiste unten (typisch ein StackPanel mit OK/Abbrechen). Null = keine Leiste.</summary>
    public object? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    /// <summary>Schliessen-Button (✕) oben rechts anzeigen. Schliesst mit DialogResult = false.</summary>
    public bool ShowCloseButton
    {
        get => (bool)GetValue(ShowCloseButtonProperty);
        set => SetValue(ShowCloseButtonProperty, value);
    }

    public DialogBase()
    {
        // Fenster-Chrome kommt komplett aus dem Template — natives Chrome aus.
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        SetResourceReference(StyleProperty, typeof(DialogBase));

        // Nach dem XAML-Parsen (SourceInitialized), damit Width/Height/Min/Max
        // aus dem Dialog-XAML bereits gesetzt sind und die Klemmung gewinnt.
        SourceInitialized += (_, _) => ClampToWorkArea();
    }

    /// <summary>
    /// Begrenzt den Dialog auf die Bildschirm-Arbeitsfläche, damit auf kleinen
    /// Laptops (z. B. 1366×768 bei 125–150 % DPI) weder Footer-Buttons noch
    /// Inhalt aus dem Bildschirm fallen. Min-Grössen werden mitgeklemmt, sonst
    /// blockieren sie das Verkleinern. Das Template hält Header und Footer in
    /// Auto-Zeilen — bei geklemmter Höhe schrumpft nur der Body.
    /// </summary>
    private void ClampToWorkArea()
    {
        var work = SystemParameters.WorkArea;

        if (MinWidth > work.Width) MinWidth = work.Width;
        if (MinHeight > work.Height) MinHeight = work.Height;
        MaxWidth = double.IsInfinity(MaxWidth) ? work.Width : Math.Min(MaxWidth, work.Width);
        MaxHeight = double.IsInfinity(MaxHeight) ? work.Height : Math.Min(MaxHeight, work.Height);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (GetTemplateChild("PART_Header") is UIElement header)
            header.MouseLeftButtonDown += OnHeaderMouseLeftButtonDown;

        if (GetTemplateChild("PART_CloseButton") is Button closeButton)
            closeButton.Click += (_, _) => CloseAsCancel();
    }

    private void OnHeaderMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void CloseAsCancel()
    {
        try
        {
            DialogResult = false;
        }
        catch (InvalidOperationException)
        {
            // Fenster wurde mit Show() statt ShowDialog() geöffnet.
            Close();
        }
    }
}
