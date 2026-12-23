# ============================================================================
# v-calc Release-Pipeline: Publish -> Signieren -> Installer -> Signieren
#                          -> SHA256 -> Update-Manifest-Eintrag
#
# Aufruf:
#   powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 [-SkipPublish] [-DownloadBaseUrl <url>]
#
# Code-Signing (optional, wird uebersprungen wenn nicht konfiguriert):
#   $env:VCALC_SIGN_THUMBPRINT = "<SHA1-Thumbprint im CurrentUser\My Store>"
#     ODER
#   $env:VCALC_SIGN_PFX          = "C:\pfad\zertifikat.pfx"
#   $env:VCALC_SIGN_PFX_PASSWORD = "<passwort>"
# Zeitstempel-Server via $env:VCALC_SIGN_TSA (Default: DigiCert).
# ============================================================================

param(
	# Basis-Adresse, unter der die Setup-EXE veroeffentlicht wird (fuer das Update-Manifest)
	[string]$DownloadBaseUrl = "",
	# Publish ueberspringen und vorhandenen publish\win-x64-Output verwenden
	[switch]$SkipPublish
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot     = Split-Path -Parent $PSScriptRoot
$InstallerDir = $PSScriptRoot
$WpfDir       = Join-Path $RepoRoot "Lueftungstool\Lueftungstool.Wpf"
$CsprojPath   = Join-Path $WpfDir "Lueftungstool.Wpf.csproj"
$PublishDir   = Join-Path $WpfDir "bin\Release\net8.0-windows\publish\win-x64"
$ExePath      = Join-Path $PublishDir "v-calc.exe"
$IssPath      = Join-Path $InstallerDir "v-calc.iss"
$OutputDir    = Join-Path $InstallerDir "output"

# ── Version aus csproj lesen (Single Source of Truth) ────────────────────────
$csproj = [xml](Get-Content $CsprojPath -Raw)
$versionNode = $csproj.SelectSingleNode("/Project/PropertyGroup/Version")
if (-not $versionNode) { Write-Error "Keine <Version> in $CsprojPath gefunden."; exit 1 }
$Version = $versionNode.InnerText.Trim()

Write-Host ""
Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "  v-calc Installer-Build  v$Version" -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor Cyan

# ── signtool suchen ──────────────────────────────────────────────────────────
function Find-SignTool {
	$cmd = Get-Command signtool.exe -ErrorAction SilentlyContinue
	if ($cmd) { return $cmd.Source }
	$kitsRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
	if (Test-Path $kitsRoot) {
		$candidates = Get-ChildItem $kitsRoot -Directory |
			Sort-Object Name -Descending |
			ForEach-Object { Join-Path $_.FullName "x64\signtool.exe" } |
			Where-Object { Test-Path $_ }
		if ($candidates) { return ($candidates | Select-Object -First 1) }
	}
	return $null
}

# ── Signier-Schritt (no-op wenn kein Zertifikat konfiguriert) ────────────────
function Invoke-Sign([string]$file) {
	$thumb = $env:VCALC_SIGN_THUMBPRINT
	$pfx   = $env:VCALC_SIGN_PFX
	if (-not $thumb -and -not $pfx) {
		Write-Host "      [SKIP] Kein Signatur-Zertifikat konfiguriert (VCALC_SIGN_THUMBPRINT / VCALC_SIGN_PFX)" -ForegroundColor Yellow
		return
	}
	$signtool = Find-SignTool
	if (-not $signtool) {
		Write-Error "signtool.exe nicht gefunden (Windows SDK installieren oder PATH setzen)."
		exit 1
	}
	$tsa = $env:VCALC_SIGN_TSA
	if (-not $tsa) { $tsa = "http://timestamp.digicert.com" }

	$args = @("sign", "/fd", "SHA256", "/td", "SHA256", "/tr", $tsa)
	if ($thumb) {
		$args += @("/sha1", $thumb)
	} else {
		$args += @("/f", $pfx)
		if ($env:VCALC_SIGN_PFX_PASSWORD) { $args += @("/p", $env:VCALC_SIGN_PFX_PASSWORD) }
	}
	$args += $file

	& $signtool @args
	if ($LASTEXITCODE -ne 0) { Write-Error "Signieren fehlgeschlagen: $file"; exit 1 }
	Write-Host "      [OK] Signiert: $(Split-Path $file -Leaf)" -ForegroundColor Green
}

# ── [1/5] Publish (self-contained SingleFile) ────────────────────────────────
Write-Host "[1/5] Publish-Pipeline..." -ForegroundColor White
if ($SkipPublish) {
	Write-Host "      [SKIP] -SkipPublish gesetzt, verwende vorhandenen Output" -ForegroundColor Yellow
} else {
	& dotnet publish $CsprojPath -c Release "/p:PublishProfile=Properties\PublishProfiles\Release.pubxml"
	if ($LASTEXITCODE -ne 0) { Write-Error "Publish fehlgeschlagen."; exit 1 }
	# Die Assembly heisst Lueftungstool.Wpf (XAML-pack-URIs), ausgeliefert wird v-calc.exe.
	$builtExe = Join-Path $PublishDir "Lueftungstool.Wpf.exe"
	if (Test-Path $builtExe) { Move-Item $builtExe $ExePath -Force }
	$readmeSrc = Join-Path $WpfDir "Distribution\README.txt"
	if (Test-Path $readmeSrc) { Copy-Item $readmeSrc (Join-Path $PublishDir "README.txt") -Force }
}
if (-not (Test-Path $ExePath)) { Write-Error "v-calc.exe nicht gefunden: $ExePath"; exit 1 }

# ── [2/5] App-EXE signieren ──────────────────────────────────────────────────
Write-Host "[2/5] App-EXE signieren..." -ForegroundColor White
Invoke-Sign $ExePath

# ── [3/5] Installer kompilieren ──────────────────────────────────────────────
Write-Host "[3/5] Inno Setup kompilieren..." -ForegroundColor White
$iscc = $null
foreach ($p in @(
	(Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
	"${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
	"$env:ProgramFiles\Inno Setup 6\ISCC.exe")) {
	if (Test-Path $p) { $iscc = $p; break }
}
if (-not $iscc) {
	$cmd = Get-Command iscc -ErrorAction SilentlyContinue
	if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) { Write-Error "ISCC.exe nicht gefunden. Inno Setup 6 installieren: winget install JRSoftware.InnoSetup"; exit 1 }

& $iscc $IssPath "/DAppVersion=$Version" "/DSourceDir=$PublishDir" "/DOutputDir=$OutputDir" /Qp
if ($LASTEXITCODE -ne 0) { Write-Error "Inno Setup fehlgeschlagen."; exit 1 }
$setupExe = Join-Path $OutputDir "v-calc-setup-$Version.exe"
if (-not (Test-Path $setupExe)) { Write-Error "Setup-EXE nicht gefunden: $setupExe"; exit 1 }
Write-Host "      [OK] $setupExe" -ForegroundColor Green

# ── [4/5] Installer signieren ────────────────────────────────────────────────
Write-Host "[4/5] Installer signieren..." -ForegroundColor White
Invoke-Sign $setupExe

# Zweite Kopie mit festem Namen: so bleibt der Direktlink
# .../releases/latest/download/v-calc-setup.exe ueber alle Versionen gleich.
$setupExeLatest = Join-Path $OutputDir "v-calc-setup.exe"
Copy-Item $setupExe $setupExeLatest -Force

# ── [5/5] SHA256 + Update-Manifest-Eintrag ───────────────────────────────────
Write-Host "[5/5] SHA256 + Update-Manifest..." -ForegroundColor White
$hash = (Get-FileHash $setupExe -Algorithm SHA256).Hash.ToLowerInvariant()
# Ohne -DownloadBaseUrl bleibt die Adresse leer (der Client bietet dann keinen
# In-App-Download an) statt eines unbrauchbaren relativen Pfads.
$downloadUrl = ""
if (-not [string]::IsNullOrWhiteSpace($DownloadBaseUrl)) {
	$downloadUrl = "$($DownloadBaseUrl.TrimEnd('/'))/v-calc-setup-$Version.exe"
} else {
	Write-Host "      [INFO] Kein -DownloadBaseUrl: downloadUrl im Manifest bleibt leer." -ForegroundColor Yellow
}
$manifest = [ordered]@{
	version      = $Version
	downloadUrl  = $downloadUrl
	sha256       = $hash
	releaseNotes = "v-calc $Version"
	isRequired   = $false
}
$manifestPath = Join-Path $OutputDir "update-manifest.json"
# BOM-frei schreiben: Out-File -Encoding utf8 setzt in PS 5.1 ein UTF-8-BOM,
# an dem manche JSON-Parser scheitern.
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json), (New-Object System.Text.UTF8Encoding($false)))
Write-Host "      [OK] SHA256: $hash" -ForegroundColor Green

$setupSize = [math]::Round((Get-Item $setupExe).Length / 1MB, 1)
Write-Host ""
Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "  [OK] Installer fertig" -ForegroundColor Green
Write-Host "  Setup:    $setupExe (${setupSize} MB)" -ForegroundColor White
Write-Host "  Kopie:    $setupExeLatest (fester Name fuer den Direktlink)" -ForegroundColor White
Write-Host "  Manifest: $manifestPath" -ForegroundColor White
Write-Host ""
Write-Host "  Veroeffentlichen: beide Setup-Dateien als Release-Dateien hochladen." -ForegroundColor White
Write-Host "  update-manifest.json dort ablegen, wo Update:CheckUrl hinzeigt." -ForegroundColor Gray
Write-Host "==================================================" -ForegroundColor Cyan
