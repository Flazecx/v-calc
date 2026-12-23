# v-calc Installer & Release-Pipeline

## Schnellstart

```powershell
# Kompletter Release-Build: Publish → Signieren → Installer → SHA256 → Manifest
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1

# Nur Installer neu packen (vorhandenen publish-Output verwenden)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SkipPublish
```

Output: `installer/output/v-calc-setup-<version>.exe`, dieselbe Datei als `v-calc-setup.exe` (fester Name)
und `update-manifest.json` (mit SHA256).

Die Version kommt aus `<Version>` in `Lueftungstool.Wpf.csproj` — **vor jedem Release dort hochzählen.**

## Voraussetzungen

| Tool | Installation |
|---|---|
| Inno Setup 6 | `winget install JRSoftware.InnoSetup` |
| signtool (nur fürs Signieren) | Windows SDK |

## Was der Installer macht

- Installiert standardmäßig **ohne Adminrechte** ins Benutzerprofil (`PrivilegesRequired=lowest`); Admins können im Dialog "für alle Benutzer" wählen.
- Registriert die **`.vcalc`-Dateiverknüpfung** (Doppelklick öffnet das Projekt — die App wertet dazu die Kommandozeile aus, siehe `App.OnStartup`).
- Startmenü-Eintrag, optionales Desktop-Icon, sauberer Uninstall.
- Einstellungen und Protokolle im Benutzerprofil werden beim Uninstall **bewusst nicht gelöscht**.
- Liefert Beispielprojekte aus `Lueftungstool.Wpf\Distribution\Beispiele\*.vcalc` mit (falls vorhanden) nach `{app}\Beispiele`.
- Die `AppId` in `v-calc.iss` darf **nie geändert** werden (Update-/Uninstall-Identität).

## Code-Signing (empfohlen für öffentliche Releases)

Unsignierte Installer lösen eine SmartScreen-Warnung aus.

**Zertifikat beschaffen** (Optionen, Stand Juni 2026):

1. **Certum Cloud Code Signing** (empfohlen): ~115–139 USD/Jahr (3-Jahres-Paket
   günstiger), kein Hardware-Token — Zertifikat liegt in der Certum-Cloud, die
   kostenlose SimplySign-Desktop-App stellt es im Windows-Zertifikatspeicher
   bereit (→ `VCALC_SIGN_THUMBPRINT`). Variante "Individual" für Einzelpersonen
   (ID-Verifikation per Ausweis + Adressnachweis, ~3 Werktage), "Standard" für
   Firmen. Bezug z.B. über sslmentor.com.
2. **Sectigo/Comodo OV** (Reseller): ~210–230 USD/Jahr, Hardware-Token oder
   Cloud-Aufpreis — teurer, kein Vorteil gegenüber Certum.
3. **EV-Zertifikat** (~300+ USD/Jahr): einziger Weg zu sofortiger
   SmartScreen-Reputation; bei OV/Individual baut sie sich über die ersten
   Wochen/Downloads auf.
4. **Azure Trusted Signing** (~10 USD/Monat): seit Anfang 2025 nur noch für
   Organisationen aus USA/Kanada mit 3+ Jahren Historie — für die Schweiz
   aktuell **nicht verfügbar**.

Hinweis: Seit März 2026 max. Laufzeit ~15 Monate — Mehrjahres-Pakete laufen
als Abo mit jährlicher Neuausstellung.

**Pipeline-Konfiguration** (Signieren wird automatisch übersprungen, wenn nichts gesetzt ist):

```powershell
# Variante A: Zertifikat im Windows-Zertifikatspeicher (Token/HSM/Trusted Signing)
$env:VCALC_SIGN_THUMBPRINT = "<SHA1-Thumbprint>"

# Variante B: PFX-Datei (nur für Test-Zertifikate)
$env:VCALC_SIGN_PFX = "C:\pfad\zertifikat.pfx"
$env:VCALC_SIGN_PFX_PASSWORD = "..."

# Optional: anderer Zeitstempel-Server (Default: DigiCert)
$env:VCALC_SIGN_TSA = "http://timestamp.digicert.com"
```

Signiert werden **beide** Artefakte: die App-EXE (vor dem Packen) und die Setup-EXE.

## Release veröffentlichen

1. `installer/output/v-calc-setup-<version>.exe` **und** `installer/output/v-calc-setup.exe` als
   Release-Dateien hochladen (z. B. GitHub Releases). Beide Dateien sind identisch; die zweite hat
   einen festen Namen, damit der Direktlink `…/releases/latest/download/v-calc-setup.exe` im README
   und auf der Website immer die neueste Version liefert.
   Die SHA256-Prüfsumme aus der Skriptausgabe (bzw. `update-manifest.json`) in die Release-Notizen
   schreiben — das README verweist Anwender für die Prüfung der Datei darauf.
2. Optional für die In-App-Update-Prüfung: `installer/output/update-manifest.json` unter der Adresse
   bereitstellen, die in `Update:CheckUrl` (appsettings.json) bzw. `VCALC_UPDATE_CHECK_URL`
   konfiguriert ist. Mit `-DownloadBaseUrl <url>` trägt das Skript die Download-Adresse ins Manifest ein.

Ist eine Update-Adresse konfiguriert, lädt der Desktop-Client das Setup in-App herunter, **verifiziert den SHA256-Hash**
und startet den Installer (`UpdateDownloadService`). Ohne `sha256` im Manifest
fällt er auf den Browser-Download zurück.
