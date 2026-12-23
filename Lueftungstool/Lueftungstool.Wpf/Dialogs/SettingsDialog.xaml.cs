using System.Globalization;
using System.IO;
using System.Resources;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Lueftungstool.Wpf.Settings;
using Microsoft.Win32;

namespace Lueftungstool.Wpf.Dialogs;

public partial class SettingsDialog : DialogBase
{
    private readonly AppSettings _draft;
    private bool _suppressColorChange = false;

    private static readonly ResourceManager Res =
        new ResourceManager("Lueftungstool.Wpf.Resources.Strings",
            typeof(SettingsDialog).Assembly);

    // Preset swatches â€” populated after InitializeComponent
    private Button[] _primarySwatches = null!;
    private Button[] _accentSwatches  = null!;

    public SettingsDialog()
    {
        InitializeComponent();

        var cur = App.CurrentSettings;
        _draft = new AppSettings
        {
            ThemeMode             = cur.ThemeMode,
            DarkMode              = cur.DarkMode,
            PrimaryColor          = cur.PrimaryColor,
            AccentColor           = cur.AccentColor,
            BackgroundColor       = cur.BackgroundColor,
            AutosaveIntervalMinutes  = cur.AutosaveIntervalMinutes,
            DefaultProjectDirectory  = cur.DefaultProjectDirectory,
            DefaultExportDirectory   = cur.DefaultExportDirectory,
            FirmaName             = cur.FirmaName,
            BearbeiterName        = cur.BearbeiterName,
            Adresse               = cur.Adresse,
            Phone                 = cur.Phone,
            Email                 = cur.Email,
            LogoPfad              = cur.LogoPfad,
            Language              = cur.Language,
            UiScale               = cur.UiScale,
        };

        // Collect swatch button arrays from the WrapPanels
        _primarySwatches = GetSwatches(PrimarySwatchPanel);
        _accentSwatches  = GetSwatches(AccentSwatchPanel);

        LoadDraftIntoUi();
    }

    private static Button[] GetSwatches(WrapPanel panel)
        => panel.Children.OfType<Button>().ToArray();

    // â”€â”€ Load â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void LoadDraftIntoUi()
    {
        // Theme toggle
        var theme = string.IsNullOrEmpty(_draft.ThemeMode)
            ? (_draft.DarkMode ? "dark" : "light")
            : _draft.ThemeMode;
        RbThemeLight.IsChecked  = theme == "light";
        RbThemeDark.IsChecked   = theme == "dark";
        RbThemeSystem.IsChecked = theme == "system";

        // Colors
        _suppressColorChange = true;
        TxtPrimaryColor.Text = _draft.PrimaryColor;
        TxtAccentColor.Text  = _draft.AccentColor;
        _suppressColorChange = false;
        UpdateBorderColor(PrimaryColorPreview, _draft.PrimaryColor);
        UpdateBorderColor(AccentColorPreview,  _draft.AccentColor);
        HighlightSwatch(_primarySwatches, _draft.PrimaryColor);
        HighlightSwatch(_accentSwatches,  _draft.AccentColor);

        // UI-Zoom (Slider in Prozent, Draft in Faktor 0.8–1.1)
        SldUiScale.Value = Math.Round(_draft.UiScale * 100);
        TxtUiScaleValue.Text = $"{SldUiScale.Value:F0} %";

        // Language
        foreach (ComboBoxItem item in CmbLanguage.Items)
        {
            if ((string)item.Tag == _draft.Language)
            { CmbLanguage.SelectedItem = item; break; }
        }
        if (CmbLanguage.SelectedItem == null) CmbLanguage.SelectedIndex = 0;

        // Autosave
        foreach (ComboBoxItem item in CmbAutosave.Items)
        {
            if ((string)item.Tag == _draft.AutosaveIntervalMinutes.ToString())
            { CmbAutosave.SelectedItem = item; break; }
        }
        if (CmbAutosave.SelectedItem == null) CmbAutosave.SelectedIndex = 2; // 10 min default

        // Directories
        TxtProjectDir.Text = _draft.DefaultProjectDirectory;
        TxtExportDir.Text  = _draft.DefaultExportDirectory;

        // Output
        TxtFirma.Text      = _draft.FirmaName;
        TxtBearbeiter.Text = _draft.BearbeiterName;
        TxtAdresse.Text    = _draft.Adresse;
        TxtPhone.Text      = _draft.Phone;
        TxtEmail.Text      = _draft.Email;
        TxtLogoPfad.Text   = _draft.LogoPfad;
        RefreshLogoPreview();
    }

    // â”€â”€ Theme toggle â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void ThemeToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (RbThemeLight.IsChecked == true)        _draft.ThemeMode = "light";
        else if (RbThemeDark.IsChecked == true)    _draft.ThemeMode = "dark";
        else if (RbThemeSystem.IsChecked == true)  _draft.ThemeMode = "system";
        App.ApplyTheme(_draft);
    }

    // ── UI-Zoom ────────────────────────────────────────────────────────────────

    private void UiScale_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Feuert schon während InitializeComponent — Draft existiert dann noch nicht.
        if (_draft == null) return;

        _draft.UiScale = e.NewValue / 100.0;
        TxtUiScaleValue.Text = $"{e.NewValue:F0} %";
        Services.UiZoomService.SetScale(_draft.UiScale); // Live-Vorschau
    }

    // â”€â”€ Color swatches â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void PrimarySwatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string hex) return;
        _draft.PrimaryColor = hex;
        _suppressColorChange = true;
        TxtPrimaryColor.Text = hex;
        _suppressColorChange = false;
        UpdateBorderColor(PrimaryColorPreview, hex);
        HighlightSwatch(_primarySwatches, hex);
        App.ApplyTheme(_draft);
    }

    private void AccentSwatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string hex) return;
        _draft.AccentColor = hex;
        _suppressColorChange = true;
        TxtAccentColor.Text = hex;
        _suppressColorChange = false;
        UpdateBorderColor(AccentColorPreview, hex);
        HighlightSwatch(_accentSwatches, hex);
        App.ApplyTheme(_draft);
    }

    // â”€â”€ Hex text field â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void ColorHex_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressColorChange) return;
        if (sender is not TextBox tb) return;
        var hex = tb.Text.Trim();
        if (hex.Length < 4) return;

        try
        {
            ColorConverter.ConvertFromString(hex);
            if ((string)tb.Tag == "Primary")
            {
                _draft.PrimaryColor = hex;
                UpdateBorderColor(PrimaryColorPreview, hex);
                HighlightSwatch(_primarySwatches, hex);
            }
            else
            {
                _draft.AccentColor = hex;
                UpdateBorderColor(AccentColorPreview, hex);
                HighlightSwatch(_accentSwatches, hex);
            }
            App.ApplyTheme(_draft);
        }
        catch (Exception ex)
        {
            // Feuert auch bei unvollstÃ¤ndigen Hex-Eingaben wÃ¤hrend des Tippens.
            Serilog.Log.Debug(ex, "Farbeingabe ungÃ¼ltig");
        }
    }

    // â”€â”€ Reset â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void BtnResetColors_Click(object sender, RoutedEventArgs e)
    {
        _draft.ThemeMode    = "light";
        _draft.PrimaryColor = "#1A3A6B";
        _draft.AccentColor  = "#C8500A";
        LoadDraftIntoUi();
        App.ApplyTheme(_draft);
    }

    // â”€â”€ Directory pickers â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void BtnBrowseProjectDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title             = "Standard-Projektverzeichnis wÃ¤hlen",
            InitialDirectory  = TxtProjectDir.Text
        };
        if (dlg.ShowDialog() == true)
            TxtProjectDir.Text = dlg.FolderName;
    }

    private void BtnClearProjectDir_Click(object sender, RoutedEventArgs e)
        => TxtProjectDir.Text = "";

    private void BtnBrowseExportDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title            = "Standard-Exportverzeichnis wÃ¤hlen",
            InitialDirectory = TxtExportDir.Text
        };
        if (dlg.ShowDialog() == true)
            TxtExportDir.Text = dlg.FolderName;
    }

    private void BtnClearExportDir_Click(object sender, RoutedEventArgs e)
        => TxtExportDir.Text = "";

    // â”€â”€ Logo â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void BtnBrowseLogo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title  = "Firmenlogo auswÃ¤hlen",
            Filter = "Bilder (*.png;*.jpg;*.bmp)|*.png;*.jpg;*.bmp"
        };
        if (dlg.ShowDialog() == true)
        {
            _draft.LogoPfad = dlg.FileName;
            TxtLogoPfad.Text = dlg.FileName;
            RefreshLogoPreview();
        }
    }

    private void BtnRemoveLogo_Click(object sender, RoutedEventArgs e)
    {
        _draft.LogoPfad = "";
        TxtLogoPfad.Text = "";
        RefreshLogoPreview();
    }

    private void RefreshLogoPreview()
    {
        if (!string.IsNullOrEmpty(_draft.LogoPfad) && File.Exists(_draft.LogoPfad))
        {
            ImgLogoPreview.Source = new BitmapImage(new Uri(_draft.LogoPfad));
            LogoPreviewBorder.Visibility = Visibility.Visible;
        }
        else
        {
            ImgLogoPreview.Source = null;
            LogoPreviewBorder.Visibility = Visibility.Collapsed;
        }
    }

    // â”€â”€ Save / Cancel â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        _draft.FirmaName      = TxtFirma.Text.Trim();
        _draft.BearbeiterName = TxtBearbeiter.Text.Trim();
        _draft.Adresse        = TxtAdresse.Text.Trim();
        _draft.Phone          = TxtPhone.Text.Trim();
        _draft.Email          = TxtEmail.Text.Trim();
        _draft.DefaultProjectDirectory = TxtProjectDir.Text.Trim();
        _draft.DefaultExportDirectory  = TxtExportDir.Text.Trim();

        if (CmbLanguage.SelectedItem is ComboBoxItem langItem)
            _draft.Language = (string)langItem.Tag;

        if (CmbAutosave.SelectedItem is ComboBoxItem saveItem
            && int.TryParse((string)saveItem.Tag, out var mins))
            _draft.AutosaveIntervalMinutes = mins;

        var languageChanged = _draft.Language != App.CurrentSettings.Language;

        App.CurrentSettings = _draft;
        SettingsService.Save(_draft);
        App.ApplyTheme(_draft);

        DialogResult = true;
        Close();

        if (languageChanged)
        {
            var msg   = Res.GetString("Settings_RestartRequired", CultureInfo.CurrentUICulture)
                        ?? "Neustart erforderlich.";
            var title = Res.GetString("Dialog_RestartRequired_Title", CultureInfo.CurrentUICulture)
                        ?? "Neustart erforderlich";
            MessageBox.Show(msg, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    /// <summary>
    /// Live-Vorschauen (Theme, UI-Zoom) beim Verwerfen zurücksetzen — greift auch
    /// beim Schliessen über das ✕ im Header, das BtnCancel_Click umgeht.
    /// </summary>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (DialogResult != true)
        {
            App.ApplyTheme(App.CurrentSettings);
            Services.UiZoomService.SetScale(App.CurrentSettings.UiScale);
        }
    }

    // â”€â”€ Helpers â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private static void UpdateBorderColor(Border border, string hex)
    {
        try { border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Farbeingabe ungÃ¼ltig: {Hex}", hex); }
    }

    private static void HighlightSwatch(Button[] swatches, string hex)
    {
        var normalized = hex.ToUpperInvariant();
        foreach (var btn in swatches)
        {
            var isSelected = btn.Tag is string t
                && t.ToUpperInvariant() == normalized;
            btn.BorderBrush = isSelected
                ? SystemColors.WindowTextBrush
                : Brushes.Transparent;
            btn.BorderThickness = new Thickness(isSelected ? 2.5 : 2);
        }
    }
}
