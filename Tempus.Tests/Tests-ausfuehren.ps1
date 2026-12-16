# Führt die automatisierten Tests von TV-ZES aus und legt das Testprotokoll ab.
# Aufruf im Projektstamm:   ./Tempus.Tests/Tests-ausfuehren.ps1
# Nur ein Testbereich:      ./Tempus.Tests/Tests-ausfuehren.ps1 -Filter "Testbereich=TB-3"
# Browser sichtbar:         ./Tempus.Tests/Tests-ausfuehren.ps1 -Sichtbar
param(
    [string]$Filter = "",
    [switch]$Sichtbar
)
$ErrorActionPreference = "Stop"
$stamm = Split-Path -Parent $PSScriptRoot
$lauf = Get-Date -Format "yyyy-MM-dd_HHmm"
$ziel = Join-Path $PSScriptRoot "Testprotokolle\$lauf"
New-Item -ItemType Directory -Force $ziel | Out-Null

if ($Sichtbar) { $env:TEMPUS_SICHTBAR = "1" }
$argumente = @("test", (Join-Path $stamm "Tempus.Tests"), "--results-directory", $ziel,
    "--logger", "trx;LogFileName=Testprotokoll.trx",
    "--logger", "html;LogFileName=Testprotokoll.html",
    "--logger", "console;verbosity=normal")
if ($Filter) { $argumente += @("--filter", $Filter) }

$commit = & { $ErrorActionPreference = "Continue"; git -C $stamm rev-parse --short HEAD 2>$null }
if (-not $commit) { $commit = "unbekannt (kein Git-Repository)" }
elseif (& { $ErrorActionPreference = "Continue"; git -C $stamm status --porcelain 2>$null }) { $commit += " mit lokalen Änderungen" }
@"
Testlauf     $lauf
Rechner      $env:COMPUTERNAME, $([Environment]::OSVersion.VersionString)
.NET SDK     $(dotnet --version)
Quellstand   $commit
Filter       $(if ($Filter) { $Filter } else { "alle Tests" })
"@ | Set-Content -Encoding utf8 (Join-Path $ziel "Testlauf.txt")

# Fehlgeschlagene Tests sind ein Ergebnis und kein Skriptfehler: Ausgabe von dotnet nicht als Fehler behandeln.
$ErrorActionPreference = "Continue"
try { dotnet @argumente; $code = $LASTEXITCODE } finally { Remove-Item Env:\TEMPUS_SICHTBAR -ErrorAction SilentlyContinue }
# Testprotokoll pro Testfall als CSV für Excel (LO-03): Testfall, Status, Ist-Ergebnis, Umgebung und Version
$trx = [xml](Get-Content -Encoding utf8 (Join-Path $ziel "Testprotokoll.trx"))
$status = @{ Passed = "bestanden"; Failed = "nicht bestanden"; NotExecuted = "blockiert" }
$trx.TestRun.Results.UnitTestResult | Sort-Object testName | ForEach-Object {
    $ausgabe = "$($_.Output.StdOut)" -split "`r?`n"
    [pscustomobject]@{
        Testfall    = $_.testName
        Status      = $status[$_.outcome]
        Zeitpunkt   = ([datetime]$_.startTime).ToString("yyyy-MM-dd HH:mm:ss")
        DauerMs     = [int]([timespan]$_.duration).TotalMilliseconds
        IstErgebnis = (($ausgabe | Where-Object { $_ -like "Ist:*" }) -replace "^Ist: ", "") -join " | "
        Abweichung  = "$($_.Output.ErrorInfo.Message)".Trim()
        Umgebung    = (($ausgabe | Where-Object { $_ -like "Umgebung:*" }) -replace "^Umgebung: ", "") -join ""
    }
} | Export-Csv -Encoding utf8 -NoTypeInformation -Delimiter ";" (Join-Path $ziel "Testprotokoll.csv")

Write-Host "`nTestprotokoll: $ziel" -ForegroundColor Cyan
exit $code
