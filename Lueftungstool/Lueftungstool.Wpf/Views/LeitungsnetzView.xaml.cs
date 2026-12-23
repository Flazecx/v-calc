using Lueftungstool.Wpf.ViewModels.Leitungsnetz;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Lueftungstool.Wpf.Views;

/// <summary>
/// Leitungsnetz-Tab: dünnes Code-behind — Maus-/Werkzeug-Events werden direkt an
/// das testbare <see cref="LeitungsnetzViewModel"/> durchgereicht. Der 3D-Viewer
/// (WebView2 + three.js, gleiches Muster wie das Hx-Diagramm) wird lazy erzeugt.
/// </summary>
public partial class LeitungsnetzView : UserControl
{
    private WebView2? _webView;
    private bool _webViewReady;

    public LeitungsnetzView()
    {
        InitializeComponent();
    }

    private LeitungsnetzViewModel? Vm => DataContext as LeitungsnetzViewModel;

    // ── 3D-Viewer ─────────────────────────────────────────────────────────────

    private async void Toggle3D_Checked(object sender, RoutedEventArgs e)
    {
        WebViewHost.Visibility = Visibility.Visible;
        try
        {
            await EnsureWebViewAsync();
            PushScene();
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Leitungsnetz-3D: WebView2-Init fehlgeschlagen");
            WebViewHost.Visibility = Visibility.Collapsed;
            Toggle3D.IsChecked = false;
        }
    }

    private void Toggle3D_Unchecked(object sender, RoutedEventArgs e)
        => WebViewHost.Visibility = Visibility.Collapsed;

    private async Task EnsureWebViewAsync()
    {
        if (_webViewReady) return;

        _webView = new WebView2();
        WebViewHost.Children.Add(_webView);

        // Gleiches temporäres Profil wie das Hx-Diagramm.
        var env = await CoreWebView2Environment.CreateAsync(
            userDataFolder: Path.Combine(Path.GetTempPath(), "lueftungstool-webview2"));
        await _webView.EnsureCoreWebView2Async(env);

        var navTcs = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _webView.CoreWebView2.NavigationCompleted += (_, args) => navTcs.TrySetResult(args.IsSuccess);

        var htmlPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "Assets", "Web", "leitungsnetz-3d.html");
        if (!File.Exists(htmlPath))
            throw new FileNotFoundException("leitungsnetz-3d.html fehlt im Assets-Ordner.", htmlPath);

        _webView.Source = new Uri(htmlPath);

        using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
        cts.Token.Register(() => navTcs.TrySetResult(false));
        _webViewReady = await navTcs.Task;
    }

    private async void PushScene()
    {
        if (!_webViewReady || _webView?.CoreWebView2 == null || Vm == null) return;
        var json = Vm.BuildSceneJson();
        await _webView.CoreWebView2.ExecuteScriptAsync($"window.setScene({json})");
    }

    private void Tool_Checked(object sender, RoutedEventArgs e)
    {
        if (Vm == null || sender is not FrameworkElement fe) return;
        if (System.Enum.TryParse<LeitungsnetzTool>(fe.Tag as string, out var tool))
            Vm.ActiveTool = tool;
    }

    private void MediumZul_Checked(object sender, RoutedEventArgs e)
    {
        if (Vm != null) Vm.IsAbluftAktiv = false;
    }

    private void MediumAbl_Checked(object sender, RoutedEventArgs e)
    {
        if (Vm != null) Vm.IsAbluftAktiv = true;
    }

    private void NetzCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm == null || !Vm.HasFloorPlan) return;
        var p = e.GetPosition(NetzCanvas);
        Vm.CanvasClick(p.X, p.Y);
    }

    private void NetzCanvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        Vm?.EndChain();
        e.Handled = true;
    }
}
