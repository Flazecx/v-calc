using System.Reflection;
using System.Windows;

namespace Lueftungstool.Wpf;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = version != null
            ? $"Version {version.Major}.{version.Minor}.{version.Build}"
            : "Version —";
    }

    /// <summary>Updates the status text shown on the splash screen.</summary>
    public void SetStatus(string text)
    {
        StatusText.Text = text;
    }
}
