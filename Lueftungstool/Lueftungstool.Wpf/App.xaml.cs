using System.Configuration;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Lueftungstool.Wpf.Localization;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Settings;
using PdfSharp.Fonts;
using MigraDoc;
using Lueftungstool.Wpf.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

namespace Lueftungstool.Wpf
{
    public partial class App : Application
    {
        public static AppSettings CurrentSettings { get; set; } = new();
        public static IThemeService ThemeService { get; } = new ThemeService();

        /// <summary>
        /// Composition Root: application-wide service provider.
        /// Built in <see cref="OnStartup"/> after the settings are loaded and
        /// before the main window is created.
        /// </summary>
        public static IServiceProvider Services { get; private set; } = null!;

        private static IServiceProvider BuildServices()
        {
            var services = new ServiceCollection();

            // Konfiguration (appsettings.json wird nicht ausgeliefert — optional)
            var config = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true)
                .Build();
            services.AddSingleton<IConfiguration>(config);
            services.AddLogging(b => b.AddDebug().AddConsole());

            // Bestehende Prozess-Singletons werden als DI-Singletons registriert,
            // damit Konstruktor-Injection und verbleibende .Instance-Aufrufer
            // garantiert dieselbe Instanz teilen (schrittweise Migration).
            services.AddSingleton(AppNotificationService.Instance);
            services.AddSingleton(ComponentLibraryService.Instance);
            services.AddSingleton(ThemeService);

            services.AddSingleton<IDialogService, WpfDialogService>();
            services.AddSingleton<IProjectService, ProjectService>();
            services.AddSingleton<ProjectLockService>();
            services.AddSingleton<IAutosaveService>(_ => new AutosaveService(
                Current.Dispatcher,
                CurrentSettings?.AutosaveIntervalMinutes ?? 10));

            services.AddSingleton<UpdateCheckService>();
            services.AddSingleton<MainViewModel>();

            return services.BuildServiceProvider();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            // Zahlenfelder: Komma und Punkt als Dezimaltrennzeichen. Muss vor dem ersten
            // Eingabefeld stehen, darum als Erstes.
            ZahlenEingabe.Registrieren();

            // Serilog konfigurieren (vor allem anderen)
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.File(
                    System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "v-calc", "logs", "v-calc-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
#if DEBUG
                .WriteTo.Console()
#endif
                .CreateLogger();

            Log.Information("v-calc gestartet, Version {Version}", GetType().Assembly.GetName().Version);

            // Globale Exception-Handler
            AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
            {
                var exception = ex.ExceptionObject as Exception;
                Log.Fatal(exception, "Unbehandelte Exception");
                // Minidump + Textreport für Post-Mortem-Analyse (lokal, wird nie
                // automatisch versendet). Muss vor CloseAndFlush passieren, damit
                // ein Fehler beim Dump-Schreiben noch im Log landen könnte.
                CrashDumpWriter.TryWriteDump(exception);
                Log.CloseAndFlush();
            };

            DispatcherUnhandledException += (s, ex) =>
            {
                Log.Error(ex.Exception, "UI-Thread Exception");
                ex.Handled = true;
            };

            TaskScheduler.UnobservedTaskException += (s, ex) =>
            {
                // Verschluckte Exceptions aus fire-and-forget-Tasks sichtbar machen.
                // SetObserved verhindert, dass der Finalizer den Prozess beendet.
                Log.Error(ex.Exception, "Unbeobachtete Task-Exception");
                ex.SetObserved();
            };

            GlobalFontSettings.UseWindowsFontsUnderWindows = true;
            PredefinedFontsAndChars.ErrorFontName = "Arial";

            base.OnStartup(e);

            // Eigene Vorgaben des Anwenders in Kraft setzen, bevor ein Projekt rechnet
            EigeneVorgaben.Laden();

            // Show splash screen early
            var splash = new SplashWindow();
            splash.Show();

            CurrentSettings = SettingsService.Load();
            LocalizationService.Apply(CurrentSettings.Language);
            ApplyTheme(CurrentSettings);
            UiZoomService.Initialize(CurrentSettings.UiScale);

            // Composition Root aufbauen (nach Settings-Load, vor MainWindow)
            Services = BuildServices();

            // 1) Projektwahl beim Start — übersprungen bei Dateiübergabe
            //     (.vcalc-Doppelklick) und wenn eine Autosave-Recovery ansteht
            //     (deren Wiederherstellen-Dialog hat Vorrang).
            var fileArg = e.Args.FirstOrDefault(a =>
                !a.StartsWith('-') && System.IO.File.Exists(a));

            Models.StartProjectChoice? startChoice = null;
            if (fileArg is null && !Services.GetRequiredService<IAutosaveService>().HasRecovery())
            {
                splash.Hide();
                var startWindow = new StartProjectWindow();
                if (startWindow.ShowDialog() != true || startWindow.Choice is null)
                {
                    // Beenden gewählt (oder Fenster geschlossen)
                    splash.Close();
                    Shutdown();
                    return;
                }
                startChoice = startWindow.Choice;
                splash.Show();
            }

            // 2) Hauptfenster öffnen
            splash.SetStatus("Anwendung wird geladen...");
            await Task.Delay(600); // brief pause so splash is visible
            var mw = new MainWindow();
            splash.Close();
            MainWindow = mw; // Explizit setzen – SplashWindow war vorher MainWindow
            mw.Show();

            // 2b) Per Doppelklick/Kommandozeile übergebene Projektdatei öffnen
            //     (.vcalc-Dateiverknüpfung des Installers ruft "v-calc.exe <pfad>" auf).
            if (fileArg != null)
            {
                try
                {
                    Services.GetRequiredService<MainViewModel>().OpenProjectFile(fileArg);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Projektdatei aus Kommandozeile konnte nicht geöffnet werden: {Path}", fileArg);
                }
            }
            else if (startChoice is not null)
            {
                ApplyStartChoice(startChoice);
            }

            // 3) Update-Check im Hintergrund (asynchron, nicht blockierend)
            await CheckForUpdatesAsync();
        }

        /// <summary>
        /// Wendet die Auswahl des Startfensters auf das (bereits sichtbare)
        /// Hauptfenster an. Fehler dürfen den Start nie verhindern — die App
        /// läuft dann einfach mit leerem Projekt weiter.
        /// </summary>
        private static void ApplyStartChoice(Models.StartProjectChoice choice)
        {
            try
            {
                var vm = Services.GetRequiredService<MainViewModel>();
                switch (choice.Action)
                {
                    case Models.StartProjectAction.OpenPath when choice.Path is not null:
                        vm.OpenProjectFile(choice.Path);
                        break;

                    case Models.StartProjectAction.OpenSample when choice.Path is not null:
                        var sample = vm.SampleProjects.FirstOrDefault(s => s.Path == choice.Path);
                        if (sample is not null)
                            vm.OpenSampleProjectCommand.Execute(sample);
                        break;

                    case Models.StartProjectAction.NewProject when choice.NewProjectData is not null:
                        vm.ApplyNewProjectData(choice.NewProjectData);
                        break;

                    case Models.StartProjectAction.StartEmpty:
                        break; // bisheriges Verhalten: leeres Projekt
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Startauswahl konnte nicht angewendet werden ({Action})", choice.Action);
            }
        }

        // Beim Abmelden oder Herunterfahren gesichert: Die Sicherung muss das Beenden überdauern.
        private bool _sicherungBehalten;

        /// <summary>
        /// Windows meldet ab oder fährt herunter. Eine Rückfrage käme zu spät – Windows wartet nur
        /// kurz. Ungespeicherte Änderungen werden darum gesichert; beim nächsten Start fragt
        /// v-calc, ob es sie wiederherstellen soll.
        /// </summary>
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            if (MainWindow?.DataContext is MainViewModel vm)
                _sicherungBehalten = vm.SichereVorSitzungsende();

            base.OnSessionEnding(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Bei normalem App-Exit die Autosave-Recovery löschen,
            // damit beim nächsten Start kein irreführender Dialog erscheint.
            // Die Recovery-Datei soll nur nach echten Crashes und nach einem Sitzungsende
            // mit ungespeicherten Änderungen überleben.
            try
            {
                var autosavePath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "v-calc", "autosave.json");
                if (!_sicherungBehalten && System.IO.File.Exists(autosavePath))
                    System.IO.File.Delete(autosavePath);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Autosave-Recovery konnte beim Beenden nicht gelöscht werden");
            }

            Log.Information("v-calc beendet");
            Log.CloseAndFlush();
            base.OnExit(e);
        }

        private async Task CheckForUpdatesAsync()
        {
            try
            {
                var updateCheckService = Services.GetRequiredService<UpdateCheckService>();

                var updateInfo = await updateCheckService.CheckForUpdatesAsync();
                if (updateInfo == null)
                    return;

                // Dialog anzeigen
                var dialog = new UpdateAvailableDialog(updateInfo);
                dialog.ShowDialog();
            }
            catch (Exception ex)
            {
                // Fehler ignorieren - App lädt trotzdem
                Log.Warning(ex, "Update-Check fehlgeschlagen");
            }
        }

        private void TextBox_GotKeyboardFocus_SelectAll(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox tb)
                tb.SelectAll();
        }

        public static void ApplyTheme(AppSettings s)
        {
            var mode = string.IsNullOrEmpty(s.ThemeMode)
                ? (s.DarkMode ? "dark" : "light")
                : s.ThemeMode;

            if (mode == "system")
            {
                try
                {
                    var val = Microsoft.Win32.Registry.GetValue(
                        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                        "AppsUseLightTheme", 1);
                    mode = (val is int v && v == 0) ? "dark" : "light";
                }
                catch (Exception ex)
                {
                    Log.Debug(ex, "System-Theme konnte nicht aus der Registry gelesen werden, Fallback hell");
                    mode = "light";
                }
            }

            // Apply base theme via ThemeService (swaps LightTheme / DarkTheme dictionaries)
            ThemeService.Apply(mode == "dark" ? AppTheme.Dark : AppTheme.Light);

            // Apply custom user-defined colors on top of the base theme
            var res = Current.Resources;
            SetBrush(res, "PrimaryColor", s.PrimaryColor);
            SetBrush(res, "PrimaryDark",  Darken(s.PrimaryColor, 0.3));
            SetBrush(res, "AccentColor",  s.AccentColor);
        }

        private static void SetBrush(ResourceDictionary res, string key, string hex)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                if (res.Contains(key) && res[key] is SolidColorBrush existing && !existing.IsFrozen)
                {
                    // Modify the existing brush in-place so StaticResource bindings also update
                    existing.Color = color;
                }
                else if (res.Contains(key))
                {
                    res[key] = new SolidColorBrush(color);
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Farbe {Key}={Hex} konnte nicht angewendet werden", key, hex);
            }
        }

        private static string Darken(string hex, double factor)
        {
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(hex);
                return $"#{(byte)(c.R * (1 - factor)):X2}{(byte)(c.G * (1 - factor)):X2}{(byte)(c.B * (1 - factor)):X2}";
            }
            catch { return hex; }
        }
    }
}

