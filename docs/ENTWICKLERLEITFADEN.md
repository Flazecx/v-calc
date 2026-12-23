# Entwicklerleitfaden

Leitfaden für Mitwirkende: Bauen, Projektaufbau, Architektur und Regeln in diesem Repository.

## Was das ist

v-calc — freies Berechnungs- und Auslegungswerkzeug für raumlufttechnische Anlagen
(Lüftungstool). .NET 8 / WPF / C#. Oberfläche, Bezeichner und Kommentare sind **deutsch**.
Lizenz: GPL-3.0-or-later.

## Bauen und Starten

Solution-Datei: `Lueftungstool.slnx` (XML-basiertes slnx-Format, .NET SDK 9.0.200+ / VS 17.13+; die Projekte zielen auf .NET 8).

```powershell
# Alles bauen
dotnet build Lueftungstool.slnx

# App starten
dotnet run --project Lueftungstool/Lueftungstool.Wpf

# Tests (xunit)
dotnet test Lueftungstool.Tests/Lueftungstool.Tests.csproj

# Einzelner Test
dotnet test Lueftungstool.Tests --filter "FullyQualifiedName~ClassName.MethodName"

# Eigenständige EXE (self-contained, Single-File)
dotnet publish Lueftungstool/Lueftungstool.Wpf -c Release /p:PublishProfile=Properties\PublishProfiles\Release.pubxml

# Windows-Installer (Inno Setup 6 nötig)
powershell installer/build-installer.ps1
```

Warnungen gelten als Fehler (`TreatWarningsAsErrors`).

## Projektaufbau

- **Lueftungstool.Core** (`net8.0`) — reine Rechenbibliothek ohne WPF-Abhängigkeit: Psychrometrie,
  Druckverlust, Akustik, Hydraulik, Energie, Kanalnetz, Lasten, Domänenmodelle.
- **Lueftungstool.Wpf** (`net8.0-windows`) — WPF-App. MVVM über CommunityToolkit.Mvvm
  (`[ObservableProperty]`, `[RelayCommand]`). Oberfläche, ViewModels, Dienste, Persistenz.
- **Lueftungstool.Tests** — xunit-Tests, referenziert das WPF-Projekt direkt.

## Architektur

### MVVM

`MainViewModel` hält einen `SchemaViewModel`-Proxy auf die aktuell gewählte `AnlageViewModel.Schema`.
Eine `AnlageViewModel` ist eine Lüftungsanlage mit eigenen Räumen und Rechenzustand; mehrere Anlagen
je Projekt über `SystemSizingViewModel`.

`SchemaViewModel` ist eine grosse Partial-Klasse, nach Zuständigkeit auf Dateien verteilt
(`SchemaViewModel.Recalc.cs`, `.Devices.cs`, `.Pressure.cs`, `.Sound.cs`, `.Hx.cs`, `.Wrg.cs`,
`.Layout.cs`, `.FloorPlan.cs`, `.ControlConcept.cs`, `.Regeltechnik.cs`, `.IoPoints.cs`,
`.Persistence.cs` …). Views entsprechen 1:1 den ViewModels.

### Rechenpipeline

Eingabe → `SchemaViewModel.RequestRecalc()` → `Recalculate()` → Core-Bibliothek (Psychrometrics,
DeviceEngine, ChainCalculator, SoundMath, DuctPressureLoss, RegisterHydraulics) → Ergebnis-Bindung.
`_suppressRecalc` unterdrückt Neuberechnungen bei Sammeländerungen.

### Persistenz

`.vcalc`-Projektdateien (JSON über `ProjectDto` / `ProjectSerializer`). `AtomicFile` für crash-sicheres
Schreiben, `AutosaveService` für periodisches Speichern, `ProjectRegistry` für zuletzt geöffnete Projekte.

### Schema-Symbole

Die Apparate- und MSRL-Symbole sind in `Services/Schema/HvacSchemaSymbols.cs` von Hand konstruktiv
aufgebaut (Rahmen, Linie, Kreis, Halbkreis, Schraffur, Pfeilspitze, Beschriftung; Modul = Kanalhöhe).
`HvacSymbolGeometry` ordnet Apparate- und IO-Typen den Symbolen zu, `HvacSymbolRenderer` passt sie in
die Zielbox ein. Details: `Lueftungstool/docs/MSRL_DARSTELLUNG.md`.

Anwender können zusätzlich eigene Symbole als DXF-Blöcke importieren (`DxfSymbolConverter`,
`SchemaSymbolStore`); diese liegen im Benutzerprofil, nicht im Repository.

### Optionale Netzwerkfunktionen

- **KI-Funktionen** (`Services/AiFeatures.cs`): nur aktiv, wenn `VCALC_AI_PROXY_URL` auf einen eigenen
  Proxy zeigt; sonst sind die Bedienelemente ausgeblendet.
- **Update-Prüfung** (`UpdateCheckService`): nur aktiv mit `Update:CheckUrl` (appsettings.json) oder
  `VCALC_UPDATE_CHECK_URL`.

## Wichtige Regeln

- **AssemblyName bleibt `Lueftungstool.Wpf`** — die XAML-Ressourcen-URIs
  (`pack://application:,,,/Lueftungstool.Wpf;component/...`) hängen davon ab.
- **Keine Norminhalte, keine Normnamen, keine Herstellerdaten, keine fremden Symbolbibliotheken**
  einchecken. Das gilt für Oberfläche, Bericht, Kommentare und Dokumentation. Rechenverfahren der
  Physik sind frei; Tabellenwerte, Klassen und Grenzwerte aus Normen sind es nicht.
  Nur eigene Richtwerte oder frei lizenzierte Daten mit Quellenangabe.
- **Keine Zugangsdaten, Schlüssel oder Kundendaten** im Repository.
- Abhängigkeiten müssen mit der GPL-3.0 vereinbar sein (MIT, BSD, Apache-2.0 …).
- **Das NuGet-Paket WPF-UI funktioniert mit diesem Projekt nicht** (NavigationView-Inkompatibilität,
  Namespace-Konflikte, FluentWindow-Basisklasse). Stattdessen TabControl-Navigation und eigene Styles.
- **Owner modaler Dialoge**: `Application.Current.MainWindow` kann während `ShowDialog()` auf einen
  Dialog zeigen. Immer `Application.Current.Windows` durchsuchen (`WindowHelper.FindMainWindow()`).

## Pull Requests

Beschreibungen folgen der Vorlage `.github/PULL_REQUEST_TEMPLATE.md`. Alle Abschnitte ausfüllen,
besonders «Sicherheitstechnisch riskanteste Änderung». Checkboxen wahrheitsgemäss setzen.
