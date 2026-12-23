using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Models.HxDiagram;
using Lueftungstool.Wpf.ViewModels;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Threading.Tasks;
namespace Lueftungstool.Wpf.Views;

public partial class HxView : UserControl
{
    private bool FastMode => _isPanning || _isDraggingPoint || IsInteracting;
    // Plotbereich (Innenfläche)
    private const double PAD_L = 55;
    private const double PAD_R = 55;
    private const double PAD_T = 15;
    private const double PAD_B = 45;

    // Absolute Bounds (für „Zoom-Out nicht zu früh begrenzen")
    private const double ABS_T_MIN = -30;
    private const double ABS_T_MAX = 60;

    // x = absolute Feuchte in g/kg (typisch 0..40 sinnvoll, bei Bedarf erhöhen)
    private const double ABS_X_MIN = 0;
    private const double ABS_X_MAX = 40;

    // Minimal zulässige View-Spannen (damit man nicht „zu Tode zoomt")
    private const double MIN_T_SPAN = 1.0;  // 1°C
    private const double MIN_X_SPAN = 0.5;  // 0.5 g/kg

    // Redraw throttling - optimierte Werte
    private const int REDRAW_INTERVAL_MS = 16;  // ~60 FPS
    private const int INTERACTION_END_DELAY_MS = 100;  // schnellere Reaktion nach Interaktion

    // Data-Extents (aus Punkten)
    private double _tDataMin, _tDataMax;
    private double _xDataMin, _xDataMax;

    // View-Extents (was aktuell angezeigt wird; wird per Zoom verändert)
    private double _tMin, _tMax;
    private double _xMin, _xMax;

    // Alias-Namen (damit DrawRhCurves/EnthalpyLines deinen alten Namen nutzen können)
    private double _tViewMin => _tMin;
    private double _tViewMax => _tMax;
    private double _xViewMin => _xMin;
    private double _xViewMax => _xMax;

    private readonly DispatcherTimer _redrawTimer;
    private bool _dirty;
    private readonly DispatcherTimer _interactionEndTimer;


    private DateTime _lastWheelUtc = DateTime.MinValue;
    private bool IsInteracting => (DateTime.UtcNow - _lastWheelUtc).TotalMilliseconds < 200;

    private bool _hasUserView = false;

    private bool _isPanning = false;
    private Point _panStartPx;
    private double _panXMin0, _panXMax0, _panTMin0, _panTMax0;

    // Hover-HitTest: Marker -> HxPoint
    private readonly List<(Ellipse dot, HxPoint pt)> _dots = new();
    private HashSet<int> _mischboxDeviceIds = new();
    private readonly List<Rect> _labelRects = new();
    private bool _isDraggingPoint = false;
    private int? _dragDeviceId = null;
    private (double tC, double xg)? _dragPreview = null;
    // "Armed drag": erst ab Bewegungsschwelle wirklich ziehen
    private bool _isPointDragArmed = false;
    private Point _pointDragStartPx;
    private const double POINT_DRAG_THRESHOLD_PX = 3.0;
    private void CancelInteraction()
    {
        _isPanning = false;

        _isDraggingPoint = false;
        _dragDeviceId = null;
        _dragPreview = null;
        _isPointDragArmed = false;

        if (PlotCanvas?.IsMouseCaptured == true)
            PlotCanvas.ReleaseMouseCapture();
        _interactionEndTimer.Stop();
        RequestRedraw(); // damit nach Cancel sicher neu gezeichnet wird
        Mouse.OverrideCursor = null;
    }
    private void EndPan()
    {
        if (!_isPanning) return;

        _isPanning = false;

        if (PlotCanvas?.IsMouseCaptured == true)
            PlotCanvas.ReleaseMouseCapture();

        // nach dem Loslassen einmal "Full" nachziehen
        _interactionEndTimer.Stop();
        _interactionEndTimer.Start();
        Mouse.OverrideCursor = null;
    }

    private SchemaViewModel? _vm;

    // -------------------------------------------------------------------------
    // WebView2 – modern D3.js-based h,x diagram (Tab "Modern (D3)")
    // -------------------------------------------------------------------------
    private WebView2? _webView;
    private bool _webViewInitialized;

    // Debounce timer: coalesces rapid property changes into one WebView update.
    private DispatcherTimer? _webViewUpdateTimer;
    private const int WEBVIEW_UPDATE_DEBOUNCE_MS = 100;

    // Dirty flag: when the D3 tab is not visible, queue the update for when it becomes active.
    private bool _webViewDirty;


    // Render token tracking for deterministic capture synchronization.
    private int _nextRenderToken = 1;
    private readonly Dictionary<string, TaskCompletionSource<bool>> _pendingRenderCompletions = new();
    private Task? _webViewInitTask;

    // Aktiv während eines Report-Capture-Vorgangs: überschreibt die Achsen
    // (xMin/xMax/tMin/tMax) im an die Webview gesendeten Payload und sorgt für
    // ein Hochformat-Rendering. Außerhalb des Captures null → UI verhält sich
    // unverändert.
    private Lueftungstool.Wpf.Models.HxDiagram.HxExportOptions? _activeExportOverride;

    // Shared serializer options: camelCase + ignore nulls for WebMessage DTOs.
    private static readonly JsonSerializerOptions _webMsgOptions = new()
    {
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition      = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Creates the WebView2 control, places it inside <see cref="WebViewHost"/>,
    /// and navigates to the bundled <c>Assets/Web/hx-diagram.html</c>.
    /// Called once from the <c>Loaded</c> event so that async init does not
    /// block the constructor.
    /// </summary>
    private async Task InitializeWebViewAsync()
    {
        if (_webViewInitialized) return;
        _webViewInitialized = true;

        try
        {
            _webView = new WebView2();
            WebViewHost.Children.Add(_webView);

            // Use a temporary user-data folder so no persistent profile is needed.
            var env = await CoreWebView2Environment.CreateAsync(
                userDataFolder: System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lueftungstool-webview2"));

            await _webView.EnsureCoreWebView2Async(env);

            // Subscribe to JavaScript → C# messages.
            // Drag interactions in hx-diagram.html use window.chrome.webview.postMessage()
            // to signal drag-commit events; this handler translates them to ViewModel updates.
            _webView.CoreWebView2.WebMessageReceived += OnWebView2MessageReceived;

            // Await NavigationCompleted so that the HTML page (and D3.js) is fully
            // loaded before any caller considers the WebView "ready".
            var navTcs = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            _webView.CoreWebView2.NavigationCompleted += (_, args) =>
            {
                SendThemeToWebView();
                SendPointsToWebView();
                navTcs.TrySetResult(args.IsSuccess);
            };

            // Resolve the HTML file relative to the application executable.
            var htmlPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Assets", "Web", "hx-diagram.html");

            if (File.Exists(htmlPath))
                _webView.Source = new Uri(htmlPath);
            else
                _webView.NavigateToString(
                    "<html><body><p style='color:red'>hx-diagram.html not found.</p></body></html>");

            // Wait for the page to fully load (max 10 s safety timeout).
            using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
            cts.Token.Register(() => navTcs.TrySetResult(false));
            var success = await navTcs.Task;

            if (!success)
                System.Diagnostics.Debug.WriteLine(
                    "[HxView] NavigationCompleted signaled failure or timed out.");
        }
        catch (Exception ex)
        {
            _webViewInitialized = false;
            _webViewInitTask = null;
            _webView = null;

            WebViewHost.Children.Clear();
            WebViewHost.Children.Add(BuildWebView2FallbackPanel(ex));
        }
    }

    /// <summary>
    /// Geführter Fallback statt nacktem Fehlertext, wenn die WebView2-Runtime
    /// fehlt: Erklärung, Download-Button (Evergreen-Bootstrapper) und Hinweis
    /// auf das klassische Hx-Diagramm, das ohne Runtime funktioniert.
    /// </summary>
    private static UIElement BuildWebView2FallbackPanel(Exception ex)
    {
        const string runtimeUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

        var panel = new StackPanel
        {
            MaxWidth = 460,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        panel.Children.Add(new TextBlock
        {
            Text = "", // Segoe MDL2: Warning
            FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
            FontSize = 32,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 12),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Interaktives Hx-Diagramm nicht verfügbar",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Die Microsoft Edge WebView2 Runtime wurde auf diesem PC nicht gefunden. " +
                   "Sie ist kostenlos und in unter einer Minute installiert.",
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 14),
        });

        var downloadButton = new Button
        {
            Content = "WebView2 Runtime herunterladen",
            Padding = new Thickness(16, 8, 16, 8),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        downloadButton.Click += (_, _) =>
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = runtimeUrl,
                    UseShellExecute = true,
                });
            }
            catch { /* Browser nicht verfügbar — Hinweistext bleibt sichtbar */ }
        };
        panel.Children.Add(downloadButton);

        panel.Children.Add(new TextBlock
        {
            Text = "Nach der Installation v-calc neu starten.\n" +
                   "Tipp: Das klassische Hx-Diagramm (Tab «Classic») funktioniert auch ohne Runtime.",
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Opacity = 0.7,
            Margin = new Thickness(0, 14, 0, 0),
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"Details: {ex.Message}",
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            FontSize = 11,
            Opacity = 0.5,
            Margin = new Thickness(0, 8, 0, 0),
        });

        return panel;
    }

    private async Task EnsureModernWebViewReadyAsync()
    {
        if (!IsLoaded)
        {
            var tcs = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            System.Windows.RoutedEventHandler? loadedHandler = null;
            loadedHandler = (_, __) =>
            {
                Loaded -= loadedHandler;
                tcs.TrySetResult(true);
            };

            Loaded += loadedHandler;
            await tcs.Task;
        }

        _webViewInitTask ??= InitializeWebViewAsync();
        await _webViewInitTask;

        if (_webView == null || _webView.CoreWebView2 == null)
        {
            // Zustand zurücksetzen, damit ein späterer Versuch neu initialisieren darf
            _webViewInitialized = false;
            _webViewInitTask = null;

            throw new InvalidOperationException("Das moderne HX-WebView2 ist noch nicht initialisiert.");
        }

    }    /// <summary>
         /// Receives messages posted from hx-diagram.html via
         /// <c>window.chrome.webview.postMessage(jsonString)</c>.
         ///
         /// Supported message shape:
         /// <code>
         /// { "action": "dragCommit", "deviceId": int, "t": double, "x": double }
         /// </code>
         /// A <c>dragCommit</c> message means the user finished dragging a point in
         /// the D3 diagram.  The position is applied via
         /// <see cref="SchemaViewModel.ApplyHxPointEdit"/>, which triggers recalculation.
         /// The resulting <see cref="SchemaViewModel.HxSeries"/> change fires
         /// <see cref="Vm_PropertyChanged"/>, which calls
         /// <see cref="SendPointsToWebView"/> to push the refreshed diagram back.
         /// </summary>
    private void OnWebView2MessageReceived(
        object? sender,
        CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            var json = e.TryGetWebMessageAsString();
            if (string.IsNullOrWhiteSpace(json)) return;

            using var doc  = JsonDocument.Parse(json);
            var root       = doc.RootElement;

            if (!root.TryGetProperty("action", out var actionEl)) return;
            var action = actionEl.GetString();

            switch (action)
            {
                case "dragCommit":
                    if (root.TryGetProperty("deviceId", out var idEl)
                        && root.TryGetProperty("t",        out var tEl)
                        && root.TryGetProperty("x",        out var xEl))
                    {
                        var deviceId = idEl.GetInt32();
                        var newT     = tEl.GetDouble();
                        var newX     = xEl.GetDouble();

                        // Marshal to the UI thread before accessing ViewModel state.
                        Dispatcher.Invoke(() =>
                        {
                            if (DataContext is not SchemaViewModel vm) return;
                            vm.BeginParamBatch();
                            vm.ApplyHxPointEdit(deviceId, newT, newX);
                            vm.CommitParamBatch();
                            // Vm_PropertyChanged fires on HxSeries → RequestSendPointsToWebView
                            // is called automatically to push the refreshed diagram.
                        });
                    }
                    break;

                case "renderComplete":
                    if (root.TryGetProperty("renderToken", out var tokenEl))
                    {
                        var token = tokenEl.GetString();
                        if (token != null)
                        {
                            Dispatcher.Invoke(() => OnWebDiagramRenderCompleted(token));
                        }
                    }
                    break;

                case "jsError":
                case "jsUnhandledRejection":
                {
                    var msg   = root.TryGetProperty("message", out var msgEl) ? msgEl.GetString() : "";
                    var src   = root.TryGetProperty("source",  out var srcEl) ? srcEl.GetString() : "";
                    var line  = root.TryGetProperty("line",    out var lineEl) ? lineEl.GetInt32() : 0;
                    System.Diagnostics.Debug.WriteLine(
                        $"[HxView] JS {action}: {msg} @ {src}:{line}");
                    break;
                }

                case "log":
                {
                    var msg = root.TryGetProperty("message", out var logMsgEl) ? logMsgEl.GetString() : "";
                    System.Diagnostics.Debug.WriteLine($"[HxView] JS log: {msg}");
                    break;
                }

                case "exportSvg":
                {
                    if (root.TryGetProperty("svg", out var svgEl))
                    {
                        var svgContent = svgEl.GetString() ?? "";
                        Dispatcher.Invoke(() => SaveSvgFile(svgContent));
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[HxView] WebView2 message error: {ex}");
        }
    }

    /// <summary>
    /// Serialises the current <see cref="SchemaViewModel.HxSeries"/> into a typed
    /// DTO payload and pushes it to the WebView2 via <c>PostWebMessageAsJson</c>.
    ///
    /// The message envelope has the shape:
    /// <code>
    /// { "type": "hxDiagram/update", "version": 1, "payload": { ... } }
    /// </code>
    ///
    /// where <c>payload</c> matches <see cref="HxDiagramPayload"/>.
    /// <c>window.updateDiagram</c> in hx-diagram.html is kept for backward
    /// compatibility but is no longer the primary delivery path.
    /// </summary>
    /// <param name="renderToken">Optional unique identifier for this render request.
    /// The web diagram will echo this token back in the renderComplete notification.</param>
    /// <param name="useWinter">Optional explicit season selection. When null, uses the
    /// current <see cref="SchemaViewModel.UseWinter"/> value.</param>
    public void SendPointsToWebView(string? renderToken = null, bool? useWinter = null)
    {
        if (_webView?.CoreWebView2 == null) return;
        if (DataContext is not SchemaViewModel vm) return;

        var series = vm.HxSeries
            .Select(s => new HxSeriesDto
            {
                Medium = s.Medium.ToString(),
                Points = s.Points.Select(p => new HxPointDto
                {
                    T       = p.T_C,
                    X       = p.X_gPerKg,
                    Rh      = p.State.Rh_Percent,
                    Label   = p.Label,
                    Details = p.Details,
                    // Drag support: deviceId identifies the point in the backend;
                    // draggable = true enables D3 drag in hx-diagram.html;
                    // dragConstraint carries the JS-side constraint parameters so
                    // that the live preview is accurate without a C# round-trip.
                    DeviceId       = p.DeviceId,
                    Draggable      = p.DeviceId.HasValue && vm.IsHxEditableDevice(p.DeviceId.Value),
                    DragConstraint = p.DeviceId.HasValue
                        ? vm.GetHxDragConstraint(p.DeviceId.Value)
                        : null,
                }).ToList(),
            })
            .ToList();

        // Determine axis extents from fixed-axes settings when enabled.
        double tMin = vm.HxUseFixedAxes ? vm.HxFixedTMin : -20;
        double tMax = vm.HxUseFixedAxes ? vm.HxFixedTMax :  55;
        double xMin = vm.HxUseFixedAxes ? vm.HxFixedXMin :   0;
        double xMax = vm.HxUseFixedAxes ? vm.HxFixedXMax :  30;

        if (!vm.HxUseFixedAxes && vm.HxSeries.Count > 0)
        {
            var allPts = vm.HxSeries.SelectMany(s => s.Points).ToList();
            if (allPts.Count > 0)
            {
                tMin = allPts.Min(p => p.T_C) - 2;
                tMax = allPts.Max(p => p.T_C) + 2;
                xMin = Math.Max(0, allPts.Min(p => p.X_gPerKg) - 1);
                xMax = Math.Min(30, allPts.Max(p => p.X_gPerKg) + 2);
            }
        }

        // Report-Export überschreibt Achsen (Zoom auf genutzten Bereich,
        // gemeinsame Hülle Sommer+Winter, Hochformat).
        if (_activeExportOverride is { } ov)
        {
            xMin = ov.XMin;
            xMax = ov.XMax;
            tMin = ov.TMin;
            tMax = ov.TMax;
        }

        var links = vm.HxLinks
            .Select(lk => new HxLinkDto
            {
                Label        = lk.Label,
                FromT_C      = lk.FromT_C,
                FromX_gPerKg = lk.FromX_gPerKg,
                ToT_C        = lk.ToT_C,
                ToX_gPerKg   = lk.ToX_gPerKg,
                Kind         = lk.Kind,
                Color        = lk.Color,
            })
            .ToList();

        var payload = new HxDiagramPayload
        {
            XMin                = xMin,
            XMax                = xMax,
            TMin                = tMin,
            TMax                = tMax,
            AmbientPressure_hPa = Psychrometrics.AmbientPressure_hPa(vm.Anlagenhoehe_m),
            RenderToken         = renderToken,
            UseWinter           = useWinter ?? vm.UseWinter,
            Series              = series,
            Links               = links,
        };

        var envelope = new WebMessageEnvelope<HxDiagramPayload>
        {
            Type    = "hxDiagram/update",
            Version = 1,
            Payload = payload,
        };

        var json = JsonSerializer.Serialize(envelope, _webMsgOptions);
        _webView.CoreWebView2.PostWebMessageAsJson(json);
    }

    // -------------------------------------------------------------------------
    // Theme sync – sends current app theme (Dark / Light) to the D3 diagram
    // -------------------------------------------------------------------------

    /// <summary>
    /// Determines the current WPF app theme and posts a <c>hxDiagram/theme</c>
    /// message to the WebView2 so that the D3 diagram can adapt its colours.
    /// </summary>
    public void SendThemeToWebView()
    {
        if (_webView?.CoreWebView2 == null) return;

        // Detect dark mode by inspecting the background resource.
        // Luminance weights: ITU-R BT.601 luma coefficients.
        const double LumaR = 0.299;
        const double LumaG = 0.587;
        const double LumaB = 0.114;

        bool isDark = false;
        if (Application.Current?.Resources["BackgroundColor"] is
            System.Windows.Media.SolidColorBrush bg)
        {
            var c = bg.Color;
            isDark = (c.R * LumaR + c.G * LumaG + c.B * LumaB) < 128;
        }

        var themePayload = new
        {
            isDark,
            background = isDark ? "#1e1e1e" : "#ffffff",
            foreground = isDark ? "#f0f0f0" : "#222222",
            line       = "#808080",
        };

        var envelope = new
        {
            type    = "hxDiagram/theme",
            version = 1,
            payload = themePayload,
        };

        var msg = JsonSerializer.Serialize(envelope, _webMsgOptions);
        _webView.CoreWebView2.PostWebMessageAsJson(msg);
    }

    // -------------------------------------------------------------------------
    // SVG Export
    // -------------------------------------------------------------------------

    /// <summary>
    /// Button click handler for "Export SVG".  Asks the D3 diagram in the
    /// WebView2 to serialise its SVG and post it back via <c>exportSvg</c>
    /// action.  The actual file-save dialog is opened in
    /// <see cref="SaveSvgFile"/> once the message is received.
    /// </summary>
    private void BtnExportSvg_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_webView?.CoreWebView2 == null)
        {
            MessageBox.Show(
                "Das D3-Diagramm ist noch nicht geladen.\nBitte wechseln Sie zuerst in den Tab 'Modern (D3)'.",
                "Export SVG", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // Switch to the D3 tab if needed, then request the SVG
        if (DiagramTabControl.SelectedItem != WebViewTab)
            DiagramTabControl.SelectedItem = WebViewTab;

        // Trigger the JS export function; the result comes back via OnWebView2MessageReceived
        _webView.CoreWebView2.ExecuteScriptAsync("window.exportSvg && window.exportSvg();");
    }

    /// <summary>
    /// Waits for the web diagram to complete rendering the requested render token.
    /// Returns true when the matching renderComplete message is received, or false on timeout.
    /// </summary>
    private async Task<bool> WaitForWebDiagramRenderAsync(string renderToken, int timeoutMs = 5000)
    {
        var tcs = new TaskCompletionSource<bool>();
        _pendingRenderCompletions[renderToken] = tcs;

        try
        {
            using var cts = new System.Threading.CancellationTokenSource(timeoutMs);
            cts.Token.Register(() => tcs.TrySetResult(false));
            return await tcs.Task;
        }
        finally
        {
            _pendingRenderCompletions.Remove(renderToken);
        }
    }

    /// <summary>
    /// Called when the web diagram posts a renderComplete message.
    /// Resolves the pending waiter task corresponding to the given render token.
    /// </summary>
    private void OnWebDiagramRenderCompleted(string renderToken)
    {
        if (_pendingRenderCompletions.TryGetValue(renderToken, out var tcs))
        {
            tcs.TrySetResult(true);
        }
    }

    /// <summary>
    /// Saves an SVG string received from the D3 diagram to a user-chosen file.
    /// </summary>
    private void SaveSvgFile(string svgContent)
    {
        if (string.IsNullOrWhiteSpace(svgContent)) return;

        var dlg = new SaveFileDialog
        {
            Title      = "h-x Diagramm als SVG speichern",
            Filter     = "SVG-Datei (*.svg)|*.svg|Alle Dateien (*.*)|*.*",
            DefaultExt = ".svg",
            FileName   = "hx-diagramm.svg",
        };
        Services.StartOrdner.FuerExport(dlg);

        if (dlg.ShowDialog() != true) return;

        try
        {
            File.WriteAllText(dlg.FileName, svgContent, System.Text.Encoding.UTF8);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"SVG konnte nicht gespeichert werden:\n{ex.Message}",
                "Export fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Schedules a <see cref="SendPointsToWebView"/> call via a short debounce
    /// timer.  Multiple rapid property-changed events are coalesced into a single
    /// update.  If the D3 tab is not currently active the dirty flag is set and
    /// the update is deferred until the user switches to the tab.
    /// </summary>
    public void RequestSendPointsToWebView()
    {
        if (_webView?.CoreWebView2 == null) return;

        if (DiagramTabControl.SelectedItem != WebViewTab)
        {
            // Tab not visible – mark dirty and send when it becomes active.
            _webViewDirty = true;
            return;
        }

        _webViewUpdateTimer?.Stop();
        _webViewUpdateTimer?.Start();
    }

    /// <summary>
    /// Captures the Modern (D3) h-x diagram as a PNG screenshot using the WebView2
    /// CapturePreviewAsync API.  Must be called on the UI thread.
    ///
    /// Uses an explicit render handshake: sends a unique render token to the web diagram
    /// and waits for the matching renderComplete notification before capturing the image.
    /// This ensures the captured diagram reflects the exact requested state without relying
    /// on arbitrary delays.
    /// </summary>
    public async Task<byte[]?> CaptureModernDiagramPngAsync(bool useWinter)
        => await CaptureModernDiagramPngAsync(useWinter, export: null);

    /// <summary>
    /// Variante mit explizitem Achsen-/Größen-Override für den Report-Export.
    /// Während des Captures wird <see cref="WebViewHost"/> temporär auf die in
    /// <paramref name="export"/> angegebene Pixelgröße (Hochformat) gesetzt und
    /// der Achsenausschnitt überschrieben. Anschließend wird der ursprüngliche
    /// Layoutzustand vollständig wiederhergestellt – die UI flackert nur kurz,
    /// behält aber ihre Achsen.
    /// </summary>
    public async Task<byte[]?> CaptureModernDiagramPngAsync(
        bool useWinter,
        Lueftungstool.Wpf.Models.HxDiagram.HxExportOptions? export)
    {
        // Zuerst auf den Modern-(D3)-Tab wechseln, damit WebViewHost sichtbar/materialisiert ist
        DiagramTabControl.SelectedItem = WebViewTab;
        UpdateLayout();

        await System.Windows.Application.Current.Dispatcher.InvokeAsync(
            () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        await Task.Delay(150);

        // Erst jetzt sicherstellen, dass WebView2 bereit ist
        await EnsureModernWebViewReadyAsync();

        if (_webView == null)
            throw new InvalidOperationException("WebView2-Control ist noch nicht initialisiert.");

        if (_webView.CoreWebView2 == null)
            throw new InvalidOperationException("Das moderne HX-WebView2 ist nicht initialisiert.");

        // Jahreszeit für die Aufnahme umschalten – und danach wieder so einstellen, wie der
        // Anwender sie gewählt hat. Der Bericht darf den Stand der Anlage nicht verändern.
        var schema = DataContext as SchemaViewModel;
        var vorherWinter = schema?.UseWinter;
        if (schema != null && schema.UseWinter != useWinter)
        {
            schema.UseWinter = useWinter;
        }

        await System.Windows.Application.Current.Dispatcher.InvokeAsync(
            () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        // Hochformat-Layout + Achsen-Override aktivieren (nur für diesen Capture)
        double prevHostWidth = WebViewHost.Width;
        double prevHostHeight = WebViewHost.Height;
        var prevHAlign = WebViewHost.HorizontalAlignment;
        var prevVAlign = WebViewHost.VerticalAlignment;
        var prevOverride = _activeExportOverride;

        try
        {
            if (export is not null)
            {
                _activeExportOverride = export;

                WebViewHost.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                WebViewHost.VerticalAlignment   = System.Windows.VerticalAlignment.Top;
                WebViewHost.Width  = export.PixelWidth;
                WebViewHost.Height = export.PixelHeight;

                WebViewHost.UpdateLayout();
                UpdateLayout();
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.Render);
                // Resize-Event in der WebView braucht einen Tick, bevor relayout greift.
                await Task.Delay(120);

                // Legende/Datenpane fürs PNG ausblenden – Legende wird im PDF
                // separat als eigene Seite gedruckt. Inline-Style überschreibt
                // das Flex-Layout, das SVG füllt automatisch die volle Breite.
                await _webView.CoreWebView2.ExecuteScriptAsync(
                    "(() => { var p = document.getElementById('data-pane'); if (p) p.style.display = 'none'; })();");
                await Task.Delay(60);
            }

            // Generate unique render token for this specific render request
            var renderToken = $"capture-{_nextRenderToken++}";

            // Push diagram data with render token and explicit season
            SendPointsToWebView(renderToken, useWinter);

            // Wait for the web diagram to signal render completion
            var renderCompleted = await WaitForWebDiagramRenderAsync(renderToken, timeoutMs: 5000);
            if (!renderCompleted)
            {
                System.Diagnostics.Debug.WriteLine($"[HxView] Render token {renderToken} timed out");
                // Fall back to a short delay if the handshake fails (defensive)
                await Task.Delay(500);
            }

            // Capture screenshot via WebView2
            using var ms = new System.IO.MemoryStream();
            await _webView.CoreWebView2.CapturePreviewAsync(
                Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, ms);

            var bytes = ms.ToArray();
            if (bytes == null || bytes.Length == 0)
                throw new InvalidOperationException("WebView2 CapturePreviewAsync hat ein leeres Bild zurückgegeben.");

            return bytes;
        }
        finally
        {
            _activeExportOverride = prevOverride;

            // Jahreszeit zurückstellen (vor dem erneuten Zeichnen weiter unten)
            if (schema != null && vorherWinter is bool gewaehlt && schema.UseWinter != gewaehlt)
                schema.UseWinter = gewaehlt;

            if (export is not null)
            {
                // Datenpane (Legende) wieder einblenden
                try
                {
                    if (_webView?.CoreWebView2 is not null)
                    {
                        await _webView.CoreWebView2.ExecuteScriptAsync(
                            "(() => { var p = document.getElementById('data-pane'); if (p) p.style.display = ''; })();");
                    }
                }
                catch { /* best effort */ }

                WebViewHost.Width = prevHostWidth;
                WebViewHost.Height = prevHostHeight;
                WebViewHost.HorizontalAlignment = prevHAlign;
                WebViewHost.VerticalAlignment   = prevVAlign;
                WebViewHost.UpdateLayout();
                UpdateLayout();

                // Aktuelle UI-Achsen wieder pushen, damit nach dem Capture nicht
                // die Export-Achsen im sichtbaren Diagramm bleiben.
                try { SendPointsToWebView(); } catch { /* best effort */ }
            }
        }
    }

    private void Vm_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SchemaViewModel.HxSeries)
        || e.PropertyName == nameof(SchemaViewModel.HxLinks)
        || e.PropertyName == nameof(SchemaViewModel.HxShowLabels)
        || e.PropertyName == nameof(SchemaViewModel.HxShowOccupantLoad)
        || e.PropertyName == nameof(SchemaViewModel.HxUseFixedAxes)
        || e.PropertyName == nameof(SchemaViewModel.HxFixedTMin)
        || e.PropertyName == nameof(SchemaViewModel.HxFixedTMax)
        || e.PropertyName == nameof(SchemaViewModel.HxFixedXMin)
        || e.PropertyName == nameof(SchemaViewModel.HxFixedXMax)
        || e.PropertyName == nameof(SchemaViewModel.HxShowOccupantLoad)
        || e.PropertyName == nameof(SchemaViewModel.HxOccupantSupplyState)
        || e.PropertyName == nameof(SchemaViewModel.HxOccupantRoomState))
        {
            RequestRedraw();

            // Keep the WebView2 diagram in sync (debounced).
            RequestSendPointsToWebView();
        }
    }

    public HxView()
    {
        InitializeComponent();
        // MouseUp auch dann bekommen, wenn Up ausserhalb passiert
        this.AddHandler(MouseLeftButtonUpEvent,
            new MouseButtonEventHandler((_, __) =>
            {
                if (_isPanning || _isDraggingPoint)
                {
                    CancelInteraction();
                    Redraw();
                }
            }),
            handledEventsToo: true);
        _interactionEndTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(INTERACTION_END_DELAY_MS)
        };
        _interactionEndTimer.Tick += (_, __) =>
        {
            _interactionEndTimer.Stop();

            // Wheel-Interaktion als "beendet" markieren -> FastMode wird sofort false
            _lastWheelUtc = DateTime.MinValue;

            // Jetzt Full-Redraw (inkl. Hilfslinien)
            RequestRedraw();
        };

        // Timer (muss sicher initialisiert sein)
        _redrawTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(REDRAW_INTERVAL_MS)
        };
        _redrawTimer.Tick += (_, __) =>
        {
            if (!_dirty)
            {
                _redrawTimer.Stop();
                return;
            }

            _dirty = false;
            RedrawCore();
        };

        // Canvas Events (jetzt ist PlotCanvas NICHT mehr null)
        PlotCanvas.MouseLeftButtonDown += PlotCanvas_MouseLeftButtonDown;
        PlotCanvas.MouseLeftButtonUp += PlotCanvas_MouseLeftButtonUp;
        PlotCanvas.MouseMove += PlotCanvas_MouseMove;
        PlotCanvas.MouseWheel += PlotCanvas_MouseWheel;
        PlotCanvas.SizeChanged += PlotCanvas_SizeChanged;
        PlotCanvas.PreviewKeyDown += PlotCanvas_PreviewKeyDown;
        PlotCanvas.MouseRightButtonDown += PlotCanvas_MouseRightButtonDown;
        PlotCanvas.Focusable = true;

        // Ganz wichtig: wenn Capture verloren geht → Interaction beenden
        PlotCanvas.LostMouseCapture += (_, __) => { CancelInteraction(); Redraw(); };
        PlotCanvas.MouseLeave += (_, __) => { CancelInteraction(); Redraw(); };

        DataContextChanged += (_, __) => { HookVm(); RequestRedraw(); };
        Loaded += (_, __) =>
        {
            HookVm();
            RequestRedraw();
            _webViewInitTask ??= InitializeWebViewAsync();
        };
        Unloaded += (_, __) =>
        {
            _webViewUpdateTimer?.Stop();
        };

        // When the user switches to the "Modern (D3)" tab, push current data
        // (flush the dirty flag if an update was deferred while the tab was hidden).
        DiagramTabControl.SelectionChanged += (_, __) =>
        {
            if (DiagramTabControl.SelectedItem == WebViewTab)
            {
                if (_webViewDirty)
                {
                    _webViewDirty = false;
                    SendPointsToWebView();
                }
                else
                {
                    RequestSendPointsToWebView();
                }
            }
        };

        // Debounce timer for WebView2 updates (coalesces rapid property changes).
        _webViewUpdateTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(WEBVIEW_UPDATE_DEBOUNCE_MS)
        };
        _webViewUpdateTimer.Tick += (_, __) =>
        {
            _webViewUpdateTimer.Stop();
            SendPointsToWebView();
        };
    }
    private void PlotCanvas_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CancelInteraction();
            e.Handled = true;
        }
        if (DataContext is SchemaViewModel vm)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.Z)
            {
                vm.Undo();
                RequestRedraw();
                e.Handled = true;
                return;
            }
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && (e.Key == Key.Y || (e.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Shift) != 0)))
            {
                vm.Redo();
                RequestRedraw();
                e.Handled = true;
                return;
            }
        }

    }



    private void PlotCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // 1) Punkt-Drag committen
        if (_isDraggingPoint)
        {
            if (DataContext is SchemaViewModel vm
                && _dragDeviceId is int did
                && _dragPreview is (double tC, double xg))
            {
                vm.BeginParamBatch();
                vm.ApplyHxPointEdit(did, tC, xg);
                vm.CommitParamBatch();
            }

            CancelInteraction();
            RequestRedraw();
            e.Handled = true;
            return;
        }
        // Punkt war "armed", aber nicht wirklich gezogen -> nur Klick (keine Parameteränderung)
        if (_isPointDragArmed && !_isDraggingPoint)
        {
            CancelInteraction();   // released capture, flags reset
            RequestRedraw();
            e.Handled = true;
            return;
        }

        // 2) Panning beenden
        if (_isPanning)
        {
            EndPan();              // oder CancelInteraction(), wenn du kein EndPan willst
            e.Handled = true;
            return;
        }
    }
    private void RequestRedraw()
    {
        _dirty = true;
        if (!_redrawTimer.IsEnabled)
            _redrawTimer.Start();

    }

    private void HookVm()
    {
        if (_vm != null)
            _vm.PropertyChanged -= Vm_PropertyChanged;

        _vm = DataContext as SchemaViewModel;

        if (_vm != null)
            _vm.PropertyChanged += Vm_PropertyChanged;
    }

    private void PlotCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // verzögert, damit saisonbedingte Recalc-Updates zuerst durch sind
        Dispatcher.BeginInvoke(new Action(Redraw), DispatcherPriority.Background);
    }
    private void RedrawCore()
    {
        if (PlotCanvas == null) return;

        PlotCanvas.Children.Clear();
        _dots.Clear();
        _labelRects.Clear();

        if (DataContext is not SchemaViewModel vm) return;
        var series = vm.HxSeries ?? Array.Empty<HxSeries>();
        if (series.Count == 0) return;
        _mischboxDeviceIds = vm.Devices
        .Where(d => d.Typ == ApparatTyp.Mischbox)
        .Select(d => d.Id)
        .ToHashSet();
        // 1) AutoScale / View-Bounds
        AutoScale(vm);

        // 2) Achsen + Grid
        DrawAxes();

        var plotRect = GetPlotRect();
        ReserveLegendArea(plotRect);

        // Skip background curves only during panning/zooming (not during point drag)
        if (!_isPanning && !IsInteracting)
        {
            DrawRhCurves(vm.Anlagenhoehe_m, _labelRects);
            DrawEnthalpyLines(_labelRects);
        }

        // 6) Serien zeichnen
        foreach (var s in series)
            DrawSeries(s, vm.HxShowLabels);

        // 7) Links (WRG)
        foreach (var link in vm.HxLinks ?? Array.Empty<HxLink>())
        {
            // UML wird separat als orange-gestrichelte Linie gezeichnet
            if (!string.IsNullOrWhiteSpace(link.Label) &&
                link.Label.StartsWith("UML", StringComparison.OrdinalIgnoreCase))
                continue;

            DrawLink(link);
        }

        var abl = series.FirstOrDefault(s => s.Medium == Medium.Abluft);
        var zul = series.FirstOrDefault(s => s.Medium == Medium.Zuluft);

        if (abl is not null && zul is not null)
            DrawUmluftLinkLines(vm, abl.Points, zul.Points);

        // 8) Occupant load overlay (room states)
        if (vm.HxShowOccupantLoad)
            DrawOccupantOverlay(vm);

        DrawLegend(plotRect);          // <— neu, Legende zuletzt => „oben"
    }

    private void Redraw() => RequestRedraw();

    private void ComputeDataExtents(SchemaViewModel vm)
    {
        var pts = vm.HxSeries.SelectMany(s => s.Points).ToList();
        if (pts.Count == 0) return;

        _tDataMin = pts.Min(p => p.T_C);
        _tDataMax = pts.Max(p => p.T_C);
        _xDataMin = pts.Min(p => p.X_gPerKg);
        _xDataMax = pts.Max(p => p.X_gPerKg);

        // kleine Ränder auf Datenextents
        _tDataMin -= 2; _tDataMax += 2;
        _xDataMin = Math.Max(0, _xDataMin - 1);
        _xDataMax += 2;

        // Min-Spanne erzwingen
        if (_tDataMax - _tDataMin < 5) { _tDataMin -= 2.5; _tDataMax += 2.5; }
        if (_xDataMax - _xDataMin < 5) { _xDataMin = Math.Max(0, _xDataMin - 2.5); _xDataMax += 2.5; }
    }

    private void AutoScale(SchemaViewModel vm)
    {
        ComputeDataExtents(vm);
        // 1) Fixed Axes haben Priorität
        if (vm.HxUseFixedAxes)
        {
            _tMin = vm.HxFixedTMin;
            _tMax = vm.HxFixedTMax;
            _xMin = vm.HxFixedXMin;
            _xMax = vm.HxFixedXMax;

            _hasUserView = true;
            ClampView();
            return;
        }

        // 2) Wenn User noch nicht gezoomt hat: Preferred-Fenster, aber auf Daten erweitern
        if (!_hasUserView)
        {
            const double T_MIN_PREF = -20;
            const double T_MAX_PREF = 50;
            const double X_MIN_PREF = 0;
            const double X_MAX_PREF = 20;

            _tMin = Math.Min(T_MIN_PREF, _tDataMin);
            _tMax = Math.Max(T_MAX_PREF, _tDataMax);
            _xMin = Math.Min(X_MIN_PREF, _xDataMin);
            _xMax = Math.Max(X_MAX_PREF, _xDataMax);

            ClampView();
        }
        else
        {
            // User-Zoom behalten, aber innerhalb Grenzen halten
            ClampView();
        }

        // 2) Sonst: wie bisher
        if (!_hasUserView)
        {
            ResetViewToData();
        }
        else
        {
            ClampView();
        }

        if (!_hasUserView)
        {
            ResetViewToData();
        }
        else
        {
            ClampView();
        }

        // Wenn User noch nicht gezoomt hat -> immer auf Datenbereich springen
        if (!_hasUserView)
        {
            ResetViewToData();
        }
        else
        {
            // User-Zoom behalten, aber innerhalb der ABS-Grenzen halten
            ClampView();
        }
    }

    private void ResetViewToData()
    {
        _tMin = _tDataMin;
        _tMax = _tDataMax;
        _xMin = _xDataMin;
        _xMax = _xDataMax;

        ClampView();
    }


    private void ClampView()
    {
        // Spannen
        var tSpan = Math.Max(MIN_T_SPAN, _tMax - _tMin);
        var xSpan = Math.Max(MIN_X_SPAN, _xMax - _xMin);

        // Maximal-Spannen (ABS Bounds)
        var tMaxSpan = ABS_T_MAX - ABS_T_MIN;
        var xMaxSpan = ABS_X_MAX - ABS_X_MIN;

        tSpan = Math.Min(tSpan, tMaxSpan);
        xSpan = Math.Min(xSpan, xMaxSpan);

        // Center beibehalten
        var tC = (_tMin + _tMax) / 2.0;
        var xC = (_xMin + _xMax) / 2.0;

        _tMin = tC - tSpan / 2.0;
        _tMax = tC + tSpan / 2.0;
        _xMin = xC - xSpan / 2.0;
        _xMax = xC + xSpan / 2.0;

        // In ABS Bounds schieben
        if (_tMin < ABS_T_MIN) { var d = ABS_T_MIN - _tMin; _tMin += d; _tMax += d; }
        if (_tMax > ABS_T_MAX) { var d = _tMax - ABS_T_MAX; _tMin -= d; _tMax -= d; }

        if (_xMin < ABS_X_MIN) { var d = ABS_X_MIN - _xMin; _xMin += d; _xMax += d; }
        if (_xMax > ABS_X_MAX) { var d = _xMax - ABS_X_MAX; _xMin -= d; _xMax -= d; }

        // Final: Span darf nicht kollabieren
        if (_tMax - _tMin < MIN_T_SPAN) _tMax = _tMin + MIN_T_SPAN;
        if (_xMax - _xMin < MIN_X_SPAN) _xMax = _xMin + MIN_X_SPAN;
    }

    // Map: x-Achse = x[g/kg], y-Achse = T[°C]
    private (double x, double y) Map(double tC, double x_gPerKg)
    {
        var w = Math.Max(1, PlotCanvas.ActualWidth);
        var h = Math.Max(1, PlotCanvas.ActualHeight);

        var x0 = PAD_L;
        var x1 = w - PAD_R;
        var y0 = PAD_T;
        var y1 = h - PAD_B;

        double tx = (x_gPerKg - _xMin) / (_xMax - _xMin);
        double ty = (tC - _tMin) / (_tMax - _tMin);

        var px = x0 + tx * (x1 - x0);
        var py = y1 - ty * (y1 - y0);

        return (px, py);
    }

    // Inverse Map (für Zoom-Anker am Mauspunkt)
    private (double tC, double x_gPerKg) Unmap(Point p)
    {
        var w = Math.Max(1, PlotCanvas.ActualWidth);
        var h = Math.Max(1, PlotCanvas.ActualHeight);

        var x0 = PAD_L;
        var x1 = w - PAD_R;
        var y0 = PAD_T;
        var y1 = h - PAD_B;

        var tx = (p.X - x0) / Math.Max(1e-6, (x1 - x0));
        var ty = (y1 - p.Y) / Math.Max(1e-6, (y1 - y0));

        tx = Math.Clamp(tx, 0, 1);
        ty = Math.Clamp(ty, 0, 1);

        var xg = _xMin + tx * (_xMax - _xMin);
        var tC = _tMin + ty * (_tMax - _tMin);

        return (tC, xg);
    }

    private void ZoomAt(double tAnchor, double xAnchor, double fx, double fy)
    {
        // fx/fy: <1 zoom in, >1 zoom out
        _hasUserView = true;

        _xMin = xAnchor - (xAnchor - _xMin) * fx;
        _xMax = xAnchor + (_xMax - xAnchor) * fx;

        _tMin = tAnchor - (tAnchor - _tMin) * fy;
        _tMax = tAnchor + (_tMax - tAnchor) * fy;

        ClampView();
        Redraw();
    }

    private void PlotCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (PlotCanvas == null) return;
        if (DataContext is not SchemaViewModel) return;

        // FastMode aktiv während Wheel + Full-Redraw kurz nach letztem Wheel-Tick
        _lastWheelUtc = DateTime.UtcNow;
        _interactionEndTimer.Stop();
        _interactionEndTimer.Start();

        var pos = e.GetPosition(PlotCanvas);

        // Wenn der Cursor ausserhalb der Plotfläche ist: Zoom um Plot-Mitte
        var plotRect = new Rect(
            PAD_L,
            PAD_T,
            Math.Max(1, PlotCanvas.ActualWidth - PAD_L - PAD_R),
            Math.Max(1, PlotCanvas.ActualHeight - PAD_T - PAD_B)
        );

        if (!plotRect.Contains(pos))
            pos = new Point(plotRect.Left + plotRect.Width / 2.0, plotRect.Top + plotRect.Height / 2.0);

        // Mauspunkt -> Achsenanker (T, x)
        var (tA, xA) = Unmap(pos);

        // High-Res Wheel: Delta in "Notches"
        double steps = e.Delta / 120.0;

        // Zoom-Basis: kleiner = schneller. 0.80 ist normal.
        const double ZOOM_BASE = 0.80;

        // steps > 0 => reinzoomen, steps < 0 => rauszoomen
        double k = Math.Pow(ZOOM_BASE, steps);

        // Shift = nur x-Achse, Ctrl = nur T-Achse, sonst beide
        double fx = k, fy = k;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) fy = 1.0;
        else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) fx = 1.0;

        ZoomAt(tA, xA, fx, fy);
        e.Handled = true;
    }

    private void PlotCanvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        _hasUserView = false;
        Redraw();
        e.Handled = true;
    }

    private void DrawAxes()
    {
        var plotRect = GetPlotRect();
        if (plotRect == Rect.Empty || plotRect.Width <= 0 || plotRect.Height <= 0)
            return;

        var w = PlotCanvas.ActualWidth;
        var h = PlotCanvas.ActualHeight;

        var x0 = PAD_L;
        var x1 = w - PAD_R;
        var y0 = PAD_T;
        var y1 = h - PAD_B;

        var plotW = Math.Max(1.0, x1 - x0);
        var plotH = Math.Max(1.0, y1 - y0);

        // Rahmen: vollständiges Rechteck (alle 4 Seiten)
        PlotCanvas.Children.Add(new Line { X1 = x0, Y1 = y1, X2 = x1, Y2 = y1, Stroke = Brushes.Black, StrokeThickness = 1 });
        PlotCanvas.Children.Add(new Line { X1 = x0, Y1 = y1, X2 = x0, Y2 = y0, Stroke = Brushes.Black, StrokeThickness = 1 });
        PlotCanvas.Children.Add(new Line { X1 = x0, Y1 = y0, X2 = x1, Y2 = y0, Stroke = Brushes.Black, StrokeThickness = 1 });
        PlotCanvas.Children.Add(new Line { X1 = x1, Y1 = y0, X2 = x1, Y2 = y1, Stroke = Brushes.Black, StrokeThickness = 1 });

        // Titel
        PlotCanvas.Children.Add(new TextBlock { Text = "x [g/kg]", Margin = new Thickness(x1 - 55, y1 + 8, 0, 0) });
        PlotCanvas.Children.Add(new TextBlock { Text = "T [°C]", Margin = new Thickness(2, y0 - 4, 0, 0) });

        // --- Adaptive Grid Steps (Major + Minor) ---
        // Ziel: Hauptlinien ca. alle ~90 px
        const double TARGET_PX_MAJOR = 90.0;

        double xRange = Math.Max(1e-9, _xMax - _xMin);
        double tRange = Math.Max(1e-9, _tMax - _tMin);

        // gewünschte Daten-Schrittweite, damit Abstand ~ TARGET_PX_MAJOR
        double xStepMajor = NiceStep(TARGET_PX_MAJOR * xRange / plotW);
        double tStepMajor = NiceStep(TARGET_PX_MAJOR * tRange / plotH);

        // Unterteilung: 5er Raster => Minor = Major / 5 (z.B. Major=5 -> Minor=1)
        double xStepMinor = xStepMajor / 5.0;
        double tStepMinor = tStepMajor / 5.0;

        // Schutz: wenn Minor zu dicht wird (z.B. < 12 px), dann weglassen
        bool drawXMinor = (xStepMinor * (plotW / xRange)) >= 12.0;
        bool drawTMinor = (tStepMinor * (plotH / tRange)) >= 12.0;

        // Schutz: zu viele Linien vermeiden
        int xMinorCount = (int)Math.Ceiling(xRange / Math.Max(1e-9, xStepMinor));
        int tMinorCount = (int)Math.Ceiling(tRange / Math.Max(1e-9, tStepMinor));
        if (xMinorCount > 400) drawXMinor = false;
        if (tMinorCount > 400) drawTMinor = false;

        // --- Vertikale Gridlines (x) ---
        // Minor zuerst (hell), Major danach (etwas dunkler)
        if (drawXMinor)
        {
            for (double xg = FirstGridValue(_xMin, xStepMinor); xg <= _xMax + 1e-9; xg += xStepMinor)
            {
                var (px, _) = Map(_tMin, xg);

                bool isMajor = IsOnGrid(xg, xStepMajor);

                PlotCanvas.Children.Add(new Line
                {
                    X1 = px,
                    Y1 = y1,
                    X2 = px,
                    Y2 = y0,
                    Stroke = Brushes.LightGray,
                    StrokeThickness = isMajor ? 1.0 : 0.7,
                    Opacity = isMajor ? 0.55 : 0.35
                });
            }
        }
        else
        {
            // wenn keine Minor: Major zeichnen
            for (double xg = FirstGridValue(_xMin, xStepMajor); xg <= _xMax + 1e-9; xg += xStepMajor)
            {
                var (px, _) = Map(_tMin, xg);

                PlotCanvas.Children.Add(new Line
                {
                    X1 = px,
                    Y1 = y1,
                    X2 = px,
                    Y2 = y0,
                    Stroke = Brushes.LightGray,
                    StrokeThickness = 1.0,
                    Opacity = 0.55
                });
            }
        }

        // x-Ticks + Labels nur auf Major
        for (double xg = FirstGridValue(_xMin, xStepMajor); xg <= _xMax + 1e-9; xg += xStepMajor)
        {
            var (px, _) = Map(_tMin, xg);

            PlotCanvas.Children.Add(new Line { X1 = px, Y1 = y1, X2 = px, Y2 = y1 + 4, Stroke = Brushes.Black, StrokeThickness = 1 });

            var txt = FormatTick(xg, xStepMajor, axisIsX: true);
            PlotCanvas.Children.Add(new TextBlock { Text = txt, Margin = new Thickness(px - 12, y1 + 6, 0, 0), FontSize = 11 });
        }

        // --- Horizontale Gridlines (T) ---
        if (drawTMinor)
        {
            for (double t = FirstGridValue(_tMin, tStepMinor); t <= _tMax + 1e-9; t += tStepMinor)
            {
                var (_, py) = Map(t, _xMin);

                bool isMajor = IsOnGrid(t, tStepMajor);

                PlotCanvas.Children.Add(new Line
                {
                    X1 = x0,
                    Y1 = py,
                    X2 = x1,
                    Y2 = py,
                    Stroke = Brushes.LightGray,
                    StrokeThickness = isMajor ? 0.6 : 0.35,
                    Opacity = isMajor ? 0.45 : 0.25
                });
            }
        }
        else
        {
            for (double t = FirstGridValue(_tMin, tStepMajor); t <= _tMax + 1e-9; t += tStepMajor)
            {
                var (_, py) = Map(t, _xMin);

                PlotCanvas.Children.Add(new Line
                {
                    X1 = x0,
                    Y1 = py,
                    X2 = x1,
                    Y2 = py,
                    Stroke = Brushes.LightGray,
                    StrokeThickness = 0.6,
                    Opacity = 0.45
                });
            }
        }

        // T-Ticks + Labels nur auf Major
        for (double t = FirstGridValue(_tMin, tStepMajor); t <= _tMax + 1e-9; t += tStepMajor)
        {
            var (_, py) = Map(t, _xMin);

            PlotCanvas.Children.Add(new Line { X1 = x0 - 4, Y1 = py, X2 = x0, Y2 = py, Stroke = Brushes.Black, StrokeThickness = 1 });

            var txt = FormatTick(t, tStepMajor, axisIsX: false);
            PlotCanvas.Children.Add(new TextBlock { Text = txt, Margin = new Thickness(0, py - 8, 0, 0), FontSize = 11 });
        }
    }

    private static TextBlock MakeCurveLabel(string text, double fontSize = 11)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            Foreground = Brushes.DimGray,
            Background = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)),
            Padding = new Thickness(3, 1, 3, 1),
            SnapsToDevicePixels = true
        };
    }

    // Versucht ein Label im Plot zu platzieren: erst Wunschposition, dann kleine Ausweichmanöver
    private static bool TryPlaceLabel(
        TextBlock tb,
        double startX,
        double startY,
        Rect plotRect,
        List<Rect> occupied,
        int tries = 14)
    {
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var sz = tb.DesiredSize;

        double x = startX;
        double y = startY;

        for (int i = 0; i < tries; i++)
        {
            // clamp in plot
            x = Math.Max(plotRect.Left + 2, Math.Min(x, plotRect.Right - sz.Width - 2));
            y = Math.Max(plotRect.Top + 2, Math.Min(y, plotRect.Bottom - sz.Height - 2));

            var r = new Rect(x, y, sz.Width, sz.Height);

            bool intersects = occupied.Any(o => o.IntersectsWith(r));
            bool outside = !plotRect.Contains(r.TopLeft) || !plotRect.Contains(r.BottomRight);

            if (!intersects && !outside)
            {
                occupied.Add(r);
                Canvas.SetLeft(tb, x);
                Canvas.SetTop(tb, y);
                return true;
            }

            // Ausweichen: alternierend hoch/runter, dann etwas nach links
            double dy = (i % 2 == 0) ? -10 : 10;
            y += dy;

            if (i % 4 == 3) x -= 12;
        }

        return false;
    }

    private void DrawRhCurves(double height_m, List<Rect> occupied)
    {
        if (PlotCanvas == null) return;

        var w = PlotCanvas.ActualWidth;
        var h = PlotCanvas.ActualHeight;
        if (w < (PAD_L + PAD_R + 10) || h < (PAD_T + PAD_B + 10))
            return;

        double x0 = PAD_L;
        double x1 = w - PAD_R;
        double y0 = PAD_T;
        double y1 = h - PAD_B;

        // rF: 10..100 in 10 %-Schritten
        var rhList = new List<int>();
        for (int rh = 10; rh <= 100; rh += 10) rhList.Add(rh);

        // Pass 1: Kurven zeichnen und y-Position am rechten Rand sammeln
        var labelPositions = new List<(int rh, double edgeY)>();

        foreach (var rh in rhList)
        {
            var pts = new PointCollection();
            double stepT = Math.Max(0.4, (_tMax - _tMin) / 160.0);

            for (double t = _tMin; t <= _tMax; t += stepT)
            {
                var st = Psychrometrics.StateFromTRh(t, rh, height_m);
                var (px, py) = Map(t, st.X_gPerKg);

                if (px < x0 || px > x1) continue;
                if (py < y0 || py > y1) continue;

                pts.Add(new Point(px, py));
            }

            if (pts.Count < 3) continue;

            bool isSat = (rh == 100);
            bool is50 = (rh == 50);

            var polyline = new Polyline
            {
                Points = pts,
                Stroke = (isSat || is50) ? Brushes.SlateGray : Brushes.LightSlateGray,
                StrokeThickness = isSat ? 2.0 : (is50 ? 1.5 : 0.75),
                StrokeDashArray = isSat ? new DoubleCollection { 6, 4 } : new DoubleCollection { 2, 5 },
                Opacity = isSat ? 0.90 : (is50 ? 0.85 : 0.45),
                IsHitTestVisible = false
            };
            PlotCanvas.Children.Add(polyline);

            // y-Position am rechten Rand (letzter sichtbarer Punkt)
            labelPositions.Add((rh, pts[pts.Count - 1].Y));
        }

        if (labelPositions.Count == 0) return;

        // Pass 2: Labels gleichmäßig und geordnet im rechten Rand platzieren
        // Nur sichtbare Kurven labeln (innerhalb des Plot-Bereichs)
        labelPositions = labelPositions.Where(p => p.edgeY >= y0 && p.edgeY <= y1).ToList();
        labelPositions.Sort((a, b) => { var c = a.edgeY.CompareTo(b.edgeY); return c != 0 ? c : a.rh.CompareTo(b.rh); });

        // Mindestabstand sicherstellen (von oben nach unten), innerhalb der Grenzen bleiben
        const double MIN_LABEL_SPACING = 13.0;
        for (int i = 1; i < labelPositions.Count; i++)
        {
            var prev = labelPositions[i - 1];
            var curr = labelPositions[i];
            if (curr.edgeY - prev.edgeY < MIN_LABEL_SPACING)
                labelPositions[i] = (curr.rh, Math.Min(y1, prev.edgeY + MIN_LABEL_SPACING));
        }

        double labelX = x1 + 3;

        foreach (var (rh, edgeY) in labelPositions)
        {
            bool is50 = (rh == 50);
            bool isSat100 = (rh == 100);
            var tb = MakeCurveLabel($"{rh}%");
            if (is50 || isSat100)
            {
                tb.FontWeight = FontWeights.SemiBold;
                tb.Foreground = Brushes.DimGray;
            }

            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var sz = tb.DesiredSize;

            double ly = Math.Max(y0, Math.Min(y1 - sz.Height, edgeY - sz.Height / 2));

            Canvas.SetLeft(tb, labelX);
            Canvas.SetTop(tb, ly);
            PlotCanvas.Children.Add(tb);

            occupied.Add(new Rect(labelX, ly, sz.Width, sz.Height));
        }
    }

    // Color palette for the four air streams
    private static readonly Brush _brAul = MakeFrozenBrush(Color.FromRgb(0x2E, 0x7D, 0x32)); // green (AUL)
    private static readonly Brush _brAbl = MakeFrozenBrush(Color.FromRgb(0xCC, 0x99, 0x00)); // yellow/amber (ABL)
    private static readonly Brush _brZul = MakeFrozenBrush(Color.FromRgb(0xC6, 0x28, 0x28)); // red (ZUL)
    private static readonly Brush _brFol = MakeFrozenBrush(Color.FromRgb(0x6D, 0x4C, 0x41)); // brown (FOL)
    private static readonly Brush _brOccupant = MakeFrozenBrush(Color.FromRgb(0x7B, 0x1F, 0xA2)); // purple (occupant)

    private static Brush MakeFrozenBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private Brush MediumBrush(Medium m) => m switch
    {
        Medium.Aussenluft => _brAul,
        Medium.Abluft     => _brAbl,
        Medium.Zuluft     => _brZul,
        Medium.Fortluft   => _brFol,
        _ => Brushes.Black
    };
    private bool InPlot(Rect r, double px, double py)
    {
        return r != Rect.Empty && r.Contains(new Point(px, py));
    }
    private (double tC, double xg) EffectiveTx(HxPoint p)
    {
        double t = p.State.T_C;
        double x = p.State.X_gPerKg;

        if (_isDraggingPoint && _dragDeviceId is int did &&
            p.DeviceId == did && _dragPreview is (double tP, double xP))
        {
            t = tP;
            x = xP;
        }

        return (t, x);
    }

    private void DrawSeries(HxSeries s, bool showLabels)
    {
        if (PlotCanvas == null) return;

        var plotRect = GetPlotRect();
        if (plotRect == Rect.Empty) return;
        var plotClip = new RectangleGeometry(plotRect);
        if (s.Points == null || s.Points.Count == 0) return;

        var baseBrush = MediumBrush(s.Medium);

        bool IsMixPoint(HxPoint p) =>
            p.DeviceId is int id && _mischboxDeviceIds.Contains(id);

        // 1) Verbindungslinie segmentweise zeichnen (Mischbox-Segmente orange)
        var effPts = new List<(HxPoint pt, double t, double xg, double px, double py)>(s.Points.Count);

        foreach (var p in s.Points)
        {
            var (t, xg) = EffectiveTx(p);
            var (px, py) = Map(t, xg);
            effPts.Add((p, t, xg, px, py));
        }

        for (int i = 1; i < effPts.Count; i++)
        {
            var a = effPts[i - 1];
            var b = effPts[i];

            var segBrush = (IsMixPoint(a.pt) || IsMixPoint(b.pt))
                ? Brushes.Orange
                : baseBrush;

            PlotCanvas.Children.Add(new Line
            {
                X1 = a.px,
                Y1 = a.py,
                X2 = b.px,
                Y2 = b.py,
                Stroke = segBrush,
                StrokeThickness = 2.0,
                Opacity = 0.95,
                Clip = plotClip,
                IsHitTestVisible = false
            });
        }

        // 2) ADP-Hilfslinie für Luftkühler (vom OUT-Punkt zur ADP)
        for (int i = 0; i < s.Points.Count; i++)
        {
            var pOut = s.Points[i];

            if (!pOut.IsCooler) continue;
            if (pOut.AdpT_C is null || pOut.AdpX_gPerKg is null) continue;

            var (tOut, xOut) = EffectiveTx(pOut);
            var (x1, y1) = Map(tOut, xOut);
            var (x2, y2) = Map(pOut.AdpT_C.Value, pOut.AdpX_gPerKg.Value);

            var adpLine = new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = baseBrush,
                StrokeThickness = 1.6,
                StrokeDashArray = new DoubleCollection { 6, 4 },
                Opacity = 0.75,
                SnapsToDevicePixels = true,
                Clip = plotClip
            };

            Panel.SetZIndex(adpLine, 50);
            PlotCanvas.Children.Add(adpLine);
        }


        // 2) Punkte + Labels (liegen optisch über der Linie)
        foreach (var p in s.Points)
        {
            var pt = p; // saubere Closure
            var (t, xg) = EffectiveTx(pt);
            var (px, py) = Map(t, xg);
            if (!plotRect.Contains(new Point(px, py)))
                continue;

            var dotStroke = IsMixPoint(pt) ? Brushes.Orange : baseBrush;
            var dot = new Ellipse
            {
                Width = 11,
                Height = 11,
                Fill = Brushes.White,
                Stroke = dotStroke,
                StrokeThickness = 2.0,
                Tag = pt
            };

            dot.MouseLeftButtonDown += (_, e) =>
            {
                if (DataContext is not SchemaViewModel vm2) return;

                var clickPos = e.GetPosition(PlotCanvas);

                if (pt.DeviceId is int id)
                {
                    // Wenn dieser Punkt nicht editierbar ist (z.B. "inertes" Gerät),
                    // versuche einen editierbaren Punkt in unmittelbarer Nähe zu finden (Click-Through).
                    if (!vm2.IsHxEditableDevice(id))
                    {
                        var altId = FindNearestEditableDeviceId(clickPos, 16.0, vm2);
                        if (altId is int aid && aid != id)
                        {
                            var altPt = FindPointByDeviceId(aid);
                            if (altPt != null)
                            {
                                ArmPointDrag(vm2, aid, altPt, clickPos);
                                e.Handled = true;
                                return;
                            }
                        }

                        // Nichts editierbares gefunden -> Event NICHT "handled",
                        // damit z.B. Panning auf dem Canvas trotzdem funktioniert.
                        return;
                    }

                    // Editierbarer Punkt: Drag "armen"
                    ArmPointDrag(vm2, id, pt, clickPos);
                    e.Handled = true;
                    return;
                }

                // Start-/WRG-Punkte sind nicht device-gebunden
                vm2.SelectedDevice = null;
                e.Handled = true;
            };


            Canvas.SetLeft(dot, px - dot.Width / 2);
            Canvas.SetTop(dot, py - dot.Height / 2);
            PlotCanvas.Children.Add(dot);

            _dots.Add((dot, pt));

            if (showLabels && !string.IsNullOrWhiteSpace(pt.Label))
            {
                bool isMediumLabel = pt.DeviceId is null; // AUL/ABL/ZUL/FOL start-points
                var labelBrush = IsMixPoint(pt) ? Brushes.Orange : baseBrush;

                var tb = new TextBlock
                {
                    Text = pt.Label,
                    FontSize = isMediumLabel ? 11 : 10,
                    FontWeight = isMediumLabel ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = labelBrush,
                    Background = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                    Padding = new Thickness(3, 1, 3, 1),
                    IsHitTestVisible = false
                };

                // Platzieren mit Anti-Overlap (kein Leader-Strich nötig)
                if (TryPlaceLabel(tb, px + 10, py - 14, plotRect, _labelRects))
                    PlotCanvas.Children.Add(tb);
            }
        }
    }
    // 1) Prozesslinie

    private void DrawLink(HxLink link)
    {
        var plotRect = GetPlotRect();
        if (plotRect == Rect.Empty) return;

        var plotClip = new RectangleGeometry(plotRect);

        var (x1, y1) = Map(link.FromT_C, link.FromX_gPerKg);
        var (x2, y2) = Map(link.ToT_C, link.ToX_gPerKg);

        PlotCanvas.Children.Add(new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = Brushes.Black,
            StrokeThickness = 1.2,
            StrokeDashArray = new DoubleCollection { 2, 2 },
            Opacity = 0.8,
            Clip = plotClip
        });

        var midX = (x1 + x2) / 2.0;
        var midY = (y1 + y2) / 2.0;

        var tb = new TextBlock
        {
            Text = link.Label,
            FontSize = 11,
            Foreground = Brushes.Black,
            Background = Brushes.White,
            Opacity = 0.9
        };

        Canvas.SetLeft(tb, midX + 4);
        Canvas.SetTop(tb, midY + 4);
        PlotCanvas.Children.Add(tb);
    }
    private void DrawUmluftLinkLines(SchemaViewModel vm, IReadOnlyList<HxPoint> hxAbl, IReadOnlyList<HxPoint> hxZul)
    {
        var plotRect = GetPlotRect();
        if (plotRect == Rect.Empty) return;

        var clip = new RectangleGeometry(plotRect);

        foreach (var mix in vm.Devices.Where(d => d.Typ == ApparatTyp.Mischbox))
        {
            var isActive = vm.UseWinter ? mix.ActiveWinter : mix.ActiveSummer;

            if (!isActive) continue;
            if (string.IsNullOrWhiteSpace(mix.LinkId)) continue;

            // Mischbox-Punkt (in der ZUL-Serie) finden
            var mixPt = hxZul.FirstOrDefault(p => p.DeviceId == mix.Id);
            if (mixPt is null) continue;

            // Tap-State kommt aus der Mischbox-Berechnung (Abgriff ist intern)
            if (mix.UmluftTapState is not AirState tap) continue;

            var (tTap, xTap) = (tap.T_C, tap.X_gPerKg);

            var (tMix, xMix) = EffectiveTx(mixPt);

            var (x1, y1) = Map(tTap, xTap);
            var (x2, y2) = Map(tMix, xMix);

            var ln = new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = Brushes.Orange,
                StrokeThickness = 1.8,
                StrokeDashArray = new DoubleCollection { 6, 4 }, // wie Kühler-ADP
                Opacity = 0.85,
                IsHitTestVisible = false,
                Clip = clip
            };

            Panel.SetZIndex(ln, 120);
            PlotCanvas.Children.Add(ln);

            // Label (ersetzt das frühere "UML UML1" aus HxLinks)
            var midX = (x1 + x2) / 2.0;
            var midY = (y1 + y2) / 2.0;

            var tb = new TextBlock
            {
                Text = $"UML {mix.LinkId}",
                FontSize = 11,
                Foreground = Brushes.Orange,
                Background = Brushes.White,
                Opacity = 0.9,
                IsHitTestVisible = false
            };

            Canvas.SetLeft(tb, midX + 4);
            Canvas.SetTop(tb, midY + 4);
            Panel.SetZIndex(tb, 121);
            PlotCanvas.Children.Add(tb);
        }
    }

    private void DrawOccupantOverlay(SchemaViewModel vm)
    {
        if (vm.HxOccupantSupplyState is not AirState supply) return;
        if (vm.HxOccupantRoomState is not AirState room) return;
        if (PlotCanvas == null) return;

        var plotRect = GetPlotRect();
        if (plotRect == Rect.Empty) return;
        var plotClip = new RectangleGeometry(plotRect);

        var (sx, sy) = Map(supply.T_C, supply.X_gPerKg);
        var (rx, ry) = Map(room.T_C, room.X_gPerKg);

        // Vector line from supply state to occupied room state
        var line = new Line
        {
            X1 = sx, Y1 = sy,
            X2 = rx, Y2 = ry,
            Stroke = _brOccupant,
            StrokeThickness = 2.0,
            StrokeDashArray = new DoubleCollection { 5, 3 },
            Opacity = 0.9,
            Clip = plotClip,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(line, 130);
        PlotCanvas.Children.Add(line);

        // Arrowhead at the room state end
        DrawArrowHead(rx, ry, sx, sy, _brOccupant, plotClip);

        // Room state dot
        if (plotRect.Contains(new Point(rx, ry)))
        {
            var dot = new Ellipse
            {
                Width = 11,
                Height = 11,
                Fill = _brOccupant,
                Stroke = Brushes.White,
                StrokeThickness = 2.0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(dot, rx - dot.Width / 2);
            Canvas.SetTop(dot, ry - dot.Height / 2);
            Panel.SetZIndex(dot, 131);
            PlotCanvas.Children.Add(dot);

            // Label
            var tb = new TextBlock
            {
                Text = "Raum",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = _brOccupant,
                Background = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                Padding = new Thickness(3, 1, 3, 1),
                IsHitTestVisible = false
            };
            if (TryPlaceLabel(tb, rx + 10, ry - 14, plotRect, _labelRects))
            {
                Panel.SetZIndex(tb, 132);
                PlotCanvas.Children.Add(tb);
            }
        }
    }

    private void DrawArrowHead(double tipX, double tipY, double fromX, double fromY, Brush brush, RectangleGeometry clip)
    {
        const double arrowLen = 10.0;
        const double arrowAngle = Math.PI / 7.0;

        var dx = tipX - fromX;
        var dy = tipY - fromY;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-6) return;

        var ux = dx / len;
        var uy = dy / len;

        var cos = Math.Cos(arrowAngle);
        var sin = Math.Sin(arrowAngle);

        var lx = tipX - arrowLen * (ux * cos + uy * sin);
        var ly = tipY - arrowLen * (-ux * sin + uy * cos);

        var r_x = tipX - arrowLen * (ux * cos - uy * sin);
        var r_y = tipY - arrowLen * (ux * sin + uy * cos);

        var arrow = new Polygon
        {
            Points = new PointCollection { new(tipX, tipY), new(lx, ly), new(r_x, r_y) },
            Fill = brush,
            Stroke = brush,
            StrokeThickness = 1.0,
            Clip = clip,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(arrow, 131);
        PlotCanvas.Children.Add(arrow);
    }

    private void PlotCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        // Safety: Wenn linke Taste nicht mehr gedrückt ist, Interaktionen sauber beenden
        if (_isPanning && e.LeftButton != MouseButtonState.Pressed)
        {
            EndPan();
            return;
        }

        if ((_isDraggingPoint || _isPointDragArmed) && e.LeftButton != MouseButtonState.Pressed)
        {
            CancelInteraction();   // setzt Flags zurück + ReleaseMouseCapture
            RequestRedraw();
            return;
        }
        if (DataContext is not SchemaViewModel vm) return;
        var pos = e.GetPosition(PlotCanvas);

        // 1) PAN hat Priorität
        if (_isPanning)
        {
            var panPos = e.GetPosition(PlotCanvas);
            var plotRect = GetPlotRect();
            if (plotRect == Rect.Empty) return;

            var plotW = plotRect.Width;
            var plotH = plotRect.Height;

            var dxPx = panPos.X - _panStartPx.X;
            var dyPx = panPos.Y - _panStartPx.Y;

            var xRange0 = _panXMax0 - _panXMin0;
            var tRange0 = _panTMax0 - _panTMin0;

            // Drag rechts => Inhalt folgt Maus => View-Fenster nach links (xMin/xMax kleiner)
            var dxData = dxPx * xRange0 / Math.Max(1e-9, plotW);
            _xMin = _panXMin0 - dxData;
            _xMax = _panXMax0 - dxData;

            // Drag runter => Inhalt runter => View-Fenster in T nach oben (tMin/tMax grösser)
            var dT = dyPx * tRange0 / Math.Max(1e-9, plotH);
            _tMin = _panTMin0 + dT;
            _tMax = _panTMax0 + dT;

            ClampView();
            RequestRedraw();
            e.Handled = true;

            _interactionEndTimer.Stop();
            _interactionEndTimer.Start();
            return;
        }

        // 2) "Armed Drag" -> erst ab Schwelle echtes Dragging starten
        if (_isPointDragArmed && !_isDraggingPoint && _dragDeviceId is int)
        {
            var dx = pos.X - _pointDragStartPx.X;
            var dy = pos.Y - _pointDragStartPx.Y;

            if ((dx * dx + dy * dy) >= (POINT_DRAG_THRESHOLD_PX * POINT_DRAG_THRESHOLD_PX))
            {
                _isDraggingPoint = true;
                Mouse.OverrideCursor = Cursors.SizeAll;
            }
            else
            {
                // Noch nicht genug bewegt: keine Hover-Änderungen während gedrückter Taste
                if (e.LeftButton == MouseButtonState.Pressed)
                    return;
            }
        }

        // 3) Punkt-Drag hat Priorität
        if (_isDraggingPoint && _dragDeviceId is int did)
        {
            var (tC_drag, xg_drag) = Unmap(pos);

            // 1) auf erlaubte Prozess-Linie projizieren (z.B. Kühlerlinie / Mischlinie)
            if (vm.TryConstrainHxDrag(did, tC_drag, xg_drag, out var t2, out var x2))
            {
                tC_drag = t2;
                xg_drag = x2;
            }

            // 2) optional: Sättigungsgrenze (100% rF) + Untergrenze
            var xSat = Psychrometrics.AbsoluteHumidity_gPerKg(tC_drag, 100.0, vm.Anlagenhoehe_m);
            xg_drag = Math.Min(xg_drag, xSat);
            xg_drag = Math.Max(0.0, xg_drag);

            _dragPreview = (tC_drag, xg_drag);
            RequestRedraw();

            _interactionEndTimer.Stop();
            _interactionEndTimer.Start();

            e.Handled = true;
            return;
        }

        // 4) Hover ganz am Schluss
        const double R = 16.0;
        double best = double.MaxValue;
        HxPoint? bestPt = null;

        foreach (var (dot, pt) in _dots)
        {
            var cx = Canvas.GetLeft(dot) + dot.Width / 2;
            var cy = Canvas.GetTop(dot) + dot.Height / 2;

            var ddx = cx - pos.X;
            var ddy = cy - pos.Y;
            var d2 = ddx * ddx + ddy * ddy;

            if (d2 < R * R && d2 < best)
            {
                best = d2;
                bestPt = pt;
            }
        }

        vm.HxHoverPoint = bestPt;

        if (Mouse.OverrideCursor == null)
        {
            if (bestPt?.DeviceId is int hid)
                PlotCanvas.Cursor = vm.IsHxEditableDevice(hid) ? Cursors.SizeAll : Cursors.Arrow;
            else
                PlotCanvas.Cursor = Cursors.Arrow;
        }
    }
    private void PlotCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (PlotCanvas == null) return;

        var pos = e.GetPosition(PlotCanvas);
        var plotRect = GetPlotRect();
        if (plotRect == Rect.Empty || !plotRect.Contains(pos)) return;

        _hasUserView = true;
        _isPanning = true;
        Mouse.OverrideCursor = Cursors.Hand;

        _panStartPx = pos;
        _panXMin0 = _xMin; _panXMax0 = _xMax;
        _panTMin0 = _tMin; _panTMax0 = _tMax;

        PlotCanvas.CaptureMouse();
        PlotCanvas.Focus();
        Keyboard.Focus(PlotCanvas);
        e.Handled = true;
    }

    private void Root_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (PlotCanvas == null) return;

        // Nur zoomen, wenn Maus wirklich im Plot-Innenbereich ist
        var pos = e.GetPosition(PlotCanvas);

        var plotRect = new Rect(
            PAD_L,
            PAD_T,
            Math.Max(1, PlotCanvas.ActualWidth - PAD_L - PAD_R),
            Math.Max(1, PlotCanvas.ActualHeight - PAD_T - PAD_B)
        );

        if (!plotRect.Contains(pos))
            return;

        // als „Interaktion“ markieren (Fast-Mode)
        _lastWheelUtc = DateTime.UtcNow;
        _interactionEndTimer.Stop();
        _interactionEndTimer.Start();

        PlotCanvas_MouseWheel(PlotCanvas, e);
        e.Handled = true;
    }
    private static double HFromTX(double tC, double x_gPerKg)
    {
        // x in kg/kg
        double x = x_gPerKg / 1000.0;
        // Standard-Näherung feuchte Luft (kJ/kg_trockene_Luft)
        return 1.006 * tC + x * (2501.0 + 1.86 * tC);
    }

    private static double XFromTH(double tC, double h_kJPerKg)
    {
        double denom = 2501.0 + 1.86 * tC;
        if (denom <= 0.0) return double.NaN;

        double x = (h_kJPerKg - 1.006 * tC) / denom; // kg/kg
        return x * 1000.0; // g/kg
    }

    private void DrawEnthalpyLines(List<Rect> occupied)
    {
        if (PlotCanvas == null) return;

        var w = PlotCanvas.ActualWidth;
        var h = PlotCanvas.ActualHeight;
        if (w < (PAD_L + PAD_R + 10) || h < (PAD_T + PAD_B + 10))
            return;

        double x0 = PAD_L;
        double x1 = w - PAD_R;
        double y0 = PAD_T;
        double y1 = h - PAD_B;

        // h-Bereich aus View-Ecken
        double h1 = HFromTX(_tMin, _xMin);
        double h2 = HFromTX(_tMin, _xMax);
        double h3 = HFromTX(_tMax, _xMin);
        double h4 = HFromTX(_tMax, _xMax);

        double hMin = new[] { h1, h2, h3, h4 }.Min();
        double hMax = new[] { h1, h2, h3, h4 }.Max();

        // Enthalpielinien: 10 kJ/kg-Schritte (auch negative Werte für Winterbetrieb)
        double start = Math.Floor(hMin / 10.0) * 10.0;
        double end = Math.Ceiling(hMax / 10.0) * 10.0;

        var hList = new List<double>();
        for (double hv = start; hv <= end; hv += 10.0)
            hList.Add(hv);

        // Label-Zielposition: oberes linkes Viertel (Enthalpielinien verlaufen von oben-links nach unten-rechts)
        double labelXTarget = x0 + (x1 - x0) * 0.10;

        // Pass 1: Linien zeichnen, Label-Positionen sammeln
        var enthLabelData = new List<(double hVal, double labelY)>();

        foreach (var hVal in hList)
        {
            var pts = new PointCollection();

            double stepT = Math.Max(0.4, (_tMax - _tMin) / 180.0);

            for (double t = _tMin; t <= _tMax; t += stepT)
            {
                double xg = XFromTH(t, hVal);
                if (double.IsNaN(xg) || xg < 0) continue;
                if (xg < _xMin || xg > _xMax) continue;

                var (px, py) = Map(t, xg);
                if (px < x0 || px > x1 || py < y0 || py > y1) continue;

                pts.Add(new Point(px, py));
            }

            if (pts.Count < 2) continue;

            bool isMajor = Math.Abs(hVal % 20.0) < 1e-6;

            PlotCanvas.Children.Add(new Polyline
            {
                Points = pts,
                Stroke = Brushes.LightSlateGray,
                StrokeThickness = isMajor ? 1.0 : 0.7,
                StrokeDashArray = new DoubleCollection { 4, 6 },
                Opacity = isMajor ? 0.55 : 0.35,
                IsHitTestVisible = false
            });

            // Label-Position auf major-Linien sammeln (alle 20 kJ/kg)
            if (isMajor && pts.Count >= 5)
            {
                int idx = FindIndexNearX(pts, labelXTarget);
                if (idx >= 0)
                    enthLabelData.Add((hVal, pts[idx].Y));
            }
        }

        // Pass 2: Labels geordnet platzieren (sortiert nach y-Position, d.h. oben = höhere Enthalpie)
        enthLabelData.Sort((a, b) => { var c = a.labelY.CompareTo(b.labelY); return c != 0 ? c : b.hVal.CompareTo(a.hVal); });

        const double MIN_ENTH_SPACING = 14.0;
        for (int i = 1; i < enthLabelData.Count; i++)
        {
            var prev = enthLabelData[i - 1];
            var curr = enthLabelData[i];
            if (curr.labelY - prev.labelY < MIN_ENTH_SPACING)
                enthLabelData[i] = (curr.hVal, Math.Min(y1 - 4, prev.labelY + MIN_ENTH_SPACING));
        }

        foreach (var (hVal, ly) in enthLabelData)
        {
            var tb = MakeCurveLabel($"{hVal:0} kJ/kg", 10);
            tb.Foreground = Brushes.SlateGray;

            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var sz = tb.DesiredSize;

            double lx = Math.Max(x0 + 2, Math.Min(x1 - sz.Width - 2, labelXTarget - sz.Width / 2));
            double labelY = Math.Max(y0 + 2, Math.Min(y1 - sz.Height - 2, ly - sz.Height / 2));

            Canvas.SetLeft(tb, lx);
            Canvas.SetTop(tb, labelY);
            PlotCanvas.Children.Add(tb);

            occupied.Add(new Rect(lx, labelY, sz.Width, sz.Height));
        }
    }
    private Rect GetPlotRect()
    {
        if (PlotCanvas == null) return Rect.Empty;

        double w = PlotCanvas.ActualWidth;
        double h = PlotCanvas.ActualHeight;

        double x0 = PAD_L;
        double y0 = PAD_T;
        double x1 = w - PAD_R;
        double y1 = h - PAD_B;

        double wp = x1 - x0;
        double hp = y1 - y0;

        if (wp <= 10 || hp <= 10) return Rect.Empty;
        return new Rect(x0, y0, wp, hp);
    }

    private Rect _legendRect = Rect.Empty;

    private void ReserveLegendArea(Rect plotRect)
    {
        if (plotRect == Rect.Empty) return;

        // Fixe Legendengrösse (passt zu deinem Inhalt)
        double w = 210;
        double h = 140; // 90 ist zu klein für 4 Zeilen + Separator + 2 Linien

        const double margin = 10;

        // unten rechts im Plot
        double x = plotRect.Right - w - margin;
        double y = plotRect.Bottom - h - margin;

        _legendRect = new Rect(x, y, w, h);

        // Reservieren => Kurven-Labels dürfen dort nicht hin
        _labelRects.Add(_legendRect);
    }

    private void DrawLegend(Rect plotRect)
    {
        if (PlotCanvas == null) return;
        if (_legendRect == Rect.Empty) return;

        var box = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)),
            BorderBrush = Brushes.Gray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8)
        };

        var sp = new StackPanel { Orientation = Orientation.Vertical };

        sp.Children.Add(MakeLegendRow(MediumBrush(Medium.Aussenluft), "Aussenluft (AUL)"));
        sp.Children.Add(MakeLegendRow(MediumBrush(Medium.Zuluft), "Zuluft (ZUL)"));
        sp.Children.Add(MakeLegendRow(MediumBrush(Medium.Abluft), "Abluft (ABL)"));
        sp.Children.Add(MakeLegendRow(MediumBrush(Medium.Fortluft), "Fortluft (FOL)"));

        sp.Children.Add(new Separator { Margin = new Thickness(0, 6, 0, 6), Opacity = 0.6 });

        sp.Children.Add(MakeLegendLineRow(Brushes.Black, new DoubleCollection { 2, 2 }, "WRG-Link"));
        sp.Children.Add(MakeLegendLineRow(Brushes.Black, new DoubleCollection { 6, 4 }, "ADP-Linie Kühler"));

        if (DataContext is SchemaViewModel vmLeg && vmLeg.HxShowOccupantLoad && vmLeg.HxOccupantRoomState is not null)
            sp.Children.Add(MakeLegendLineRow(_brOccupant, new DoubleCollection { 5, 3 }, "Personenlast (Raum)"));

        box.Child = sp;

        // Messen (wichtig für DPI/Font)
        box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var sz = box.DesiredSize;

        const double margin = 10;
        double x = plotRect.Right - sz.Width - margin;
        double y = plotRect.Bottom - sz.Height - margin;

        // _legendRect exakt setzen
        _legendRect = new Rect(x, y, sz.Width, sz.Height);

        // Position setzen
        Canvas.SetLeft(box, x);
        Canvas.SetTop(box, y);

        Panel.SetZIndex(box, 999);
        PlotCanvas.Children.Add(box);
    }

    private UIElement MakeLegendRow(Brush b, string text)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
        row.Children.Add(new Rectangle
        {
            Width = 14,
            Height = 6,
            Fill = b,
            Stroke = Brushes.Black,
            StrokeThickness = 0.6,
            Margin = new Thickness(0, 4, 8, 0)
        });
        row.Children.Add(new TextBlock { Text = text, FontSize = 11 });
        return row;
    }

    private UIElement MakeLegendLineRow(Brush b, DoubleCollection dash, string text)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };

        var line = new Line
        {
            X1 = 0,
            Y1 = 4,
            X2 = 18,
            Y2 = 4,
            Stroke = b,
            StrokeThickness = 1.4,
            StrokeDashArray = dash
        };

        var canvas = new Canvas { Width = 20, Height = 10, Margin = new Thickness(0, 0, 8, 0) };
        canvas.Children.Add(line);

        row.Children.Add(canvas);
        row.Children.Add(new TextBlock { Text = text, FontSize = 11 });

        return row;
    }

    private static int FindIndexNearX(PointCollection pts, double xTarget)
    {
        int best = -1;
        double bestDx = double.MaxValue;

        for (int i = 2; i < pts.Count - 2; i++)
        {
            double dx = Math.Abs(pts[i].X - xTarget);
            if (dx < bestDx)
            {
                bestDx = dx;
                best = i;
            }
        }
        return best;
    }

    private static double NiceStep(double target)
    {
        if (!double.IsFinite(target) || target <= 0) return 1;

        var exp = Math.Floor(Math.Log10(target));
        var base10 = Math.Pow(10, exp);
        var f = target / base10;

        double niceF = (f <= 1) ? 1 : (f <= 2) ? 2 : (f <= 5) ? 5 : 10;
        return niceF * base10;
    }

    private static double FirstGridValue(double min, double step)
    {
        return Math.Ceiling(min / step) * step;
    }
    private static bool IsOnGrid(double value, double step)
    {
        if (!double.IsFinite(value) || !double.IsFinite(step) || step <= 0) return false;

        var n = value / step;
        return Math.Abs(n - Math.Round(n)) < 1e-6;
    }

    private static string FormatTick(double value, double step, bool axisIsX)
    {
        step = Math.Abs(step);

        // x-Achse (g/kg) ruhig etwas genauer
        if (axisIsX)
        {
            if (step >= 1.0) return $"{value:0}";
            if (step >= 0.5) return $"{value:0.0}";
            return $"{value:0.00}";
        }

        // T-Achse meist ganzzahlig angenehm
        if (step >= 1.0) return $"{value:0}";
        return $"{value:0.0}";
    }
    private void DrawUmluftLinkLines(SchemaViewModel vm, List<HxPoint> hxAbl, List<HxPoint> hxZul)
        => DrawUmluftLinkLines(vm, (IReadOnlyList<HxPoint>)hxAbl, (IReadOnlyList<HxPoint>)hxZul);

    private HxPoint? FindPointByDeviceId(int deviceId)
    {
        foreach (var (_, pt) in _dots)
        {
            if (pt.DeviceId == deviceId)
                return pt;
        }
        return null;
    }

    private int? FindNearestEditableDeviceId(Point clickPos, double radiusPx, SchemaViewModel vm)
    {
        var r2 = radiusPx * radiusPx;

        double bestD2 = double.PositiveInfinity;
        int? bestId = null;

        foreach (var (dot, pt) in _dots)
        {
            if (pt.DeviceId is not int id) continue;
            if (!vm.IsHxEditableDevice(id)) continue;

            var cx = Canvas.GetLeft(dot) + dot.Width / 2.0;
            var cy = Canvas.GetTop(dot) + dot.Height / 2.0;

            var dx = cx - clickPos.X;
            var dy = cy - clickPos.Y;
            var d2 = dx * dx + dy * dy;

            if (d2 <= r2 && d2 < bestD2)
            {
                bestD2 = d2;
                bestId = id;
            }
        }

        return bestId;
    }

    private void ArmPointDrag(SchemaViewModel vm, int deviceId, HxPoint pt, Point startPx)
    {
        vm.SelectedDevice = vm.Devices.FirstOrDefault(d => d.Id == deviceId);

        _isPointDragArmed = true;
        _isDraggingPoint = false;
        _dragDeviceId = deviceId;
        _pointDragStartPx = startPx;

        // Preview auf aktuellen Zustand setzen (damit es beim ersten Move nicht "springt")
        _dragPreview = EffectiveTx(pt);

        PlotCanvas.CaptureMouse();
        PlotCanvas.Focus();
        Keyboard.Focus(PlotCanvas);
    }

}
