# TV-ZES – automatisierte Tests für Tempus (C#)

Testvorhaben Zeiterfassungssystem (M306/M450, Team DM/MY/LG). Grundlage: eigenes Pflichtenheft (TV-ZES-P2-PH v1.2),
Projektauftrag und Testkonzept. Testobjekt ist Tempus 1.1.0 in der Testumgebung `https://g06.ina3c.gbssg.ch`.
Die Tests sind in **C# / .NET 10** geschrieben: xUnit v3 als Testrahmen, `HttpClient` für die API-Tests,
**Microsoft.Playwright für .NET** für die Browser-Tests.

## Inhalt

| Ordner / Datei | Zweck |
|---|---|
| `TvZes.slnx` | Solution mit den drei Projekten (öffnen in Visual Studio / Rider) |
| `TvZes.Kern/` | gemeinsame Bibliothek: Konfiguration (`.env`), HTTP-Sitzung mit Anmeldung, Datumshilfen, **unabhängiges Rechenorakel** für Soll/Ist/Saldo (`Orakel.cs`), Aufräumen, Ergebnisablage, Schwärzen |
| `TvZes.Tests/Api/` | TB-1 Abrechnung, Lohn · TB-2 Berechtigungen (Rollenmatrix 60 Zellen), Sicherheit · TB-3 Zeiterfassung, Eingabeprüfung (über die HTTP-Schnittstelle) |
| `TvZes.Tests/Ui/Ui1Geraete.cs` | TB-3 in den drei Nutzungsumgebungen (Büro/Edge, Homeoffice/Chrome, unterwegs/Smartphone) |
| `TvZes.Tests/Ui/Ui2Funktionsumfang.cs` | Funktionsumfang laut Pflichtenheft in der Oberfläche (Büro/Edge) |
| `TvZes.Tests/Infrastruktur/` | Testfall-Rahmen (Soll/Ist, weiche und harte Prüfungen, Protokollzeile je Durchführung), Testlauf (Aufräumen vor/nach dem Lauf, Browser), Reihenfolge |
| `TvZes.Werkzeuge/` | Konsolenprogramm: TB-4 Lasttest (Ersatz für JMeter), Protokollgenerator, Nachtest, Aufräumen, Schwärzen |
| `testdaten/` | Testpersonen (TP-01…TP-19), Referenzwerte (von Hand gerechnet), Lastkonten, Ausgangsstand, Anforderungskatalog |
| `ergebnisse/` | wird beim Lauf erzeugt: Protokoll (MD, CSV, XLSX), Rückverfolgbarkeit, Screenshots, Last-Ergebnisse |
| `berichte/` | Abschlussbericht mit Einführungsempfehlung je Risiko, Fehlerberichte (`fehler.json` → `Fehlerberichte.md`), manuelle Testfälle, Vorabmeldung |
| `berichte/word/` | dieselben Berichte als Word-Dokumente für die Abgabe |
| `dokumente/` | Testkonzept TV-ZES (Grundlage der Tests) |
| `ergebnisse/nachtest/` | Nachtest-Protokolle nach Korrekturen |

## Voraussetzungen

- .NET SDK 10, Microsoft Edge und Google Chrome installiert
- Zugang zur Testumgebung: Eingangsschutz und Passwort der Testkonten erhält das Team von der Lehrperson; sie gehören nur in `.env`

Im Ordner `Tests`:

```powershell
dotnet build TvZes.slnx
copy .env.example .env    # danach .env mit den Zugangsdaten füllen – die Datei nie weitergeben oder einchecken
```

Edge und Chrome werden direkt verwendet. Nur für die Firefox-Stichprobe einmalig
`pwsh TvZes.Tests/bin/Debug/net10.0/playwright.ps1 install firefox` ausführen.

## Ausführen

| Befehl | Was | Dauer |
|---|---|---|
| `dotnet test TvZes.Tests --logger "trx;LogFileName=testlauf.trx" --results-directory ergebnisse` | alle Funktionstests: API + drei Nutzungsumgebungen | ca. 5 min |
| `dotnet test TvZes.Tests --filter "FullyQualifiedName~.Api."` | nur API-Tests (TB-1, TB-2, TB-3) | ca. 2 min |
| `dotnet test TvZes.Tests --filter "FullyQualifiedName~.Ui."` | nur Oberflächentests | ca. 3 min |
| `$env:TVZES_FIREFOX=1; dotnet test TvZes.Tests --filter "DisplayName~stichprobe-firefox"` | Firefox-Stichprobe (NFA-KO-03, Prio 2), wo Firefox starten darf | 1 min |
| `dotnet run --project TvZes.Werkzeuge -- last gleichzeitig` | 50 Benutzer × 10 Einträge gleichzeitig, Wettlauf | 1 min |
| `dotnet run --project TvZes.Werkzeuge -- last auswertung` | Auswertungen unter paralleler Last | < 1 min |
| `dotnet run --project TvZes.Werkzeuge -- last dauer` | Dauerlast 50 Benutzer, 60 min (`--minuten=N` für kürzer) | 60 min |
| `dotnet run --project TvZes.Werkzeuge -- last bewerten` | bewertet die gespeicherte Dauerlast (`ergebnisse/last-dauer.json`) nach den aktuellen Kriterien neu, ohne neue Messung | wenige Sekunden |
| `dotnet run --project TvZes.Werkzeuge -- protokoll` | erzeugt `ergebnisse/Testprotokoll.md/.csv`, `TV-ZES_Testfaelle_und_Protokoll.xlsx`, `Rueckverfolgbarkeit.csv` und `berichte/Fehlerberichte.md` | Sekunden |
| `dotnet run --project TvZes.Werkzeuge -- aufraeumen` | stellt den Ausgangszustand wieder her | Sekunden |
| `dotnet run --project TvZes.Werkzeuge -- nachtest FB-01 [FB-02 …]` | Nachtest nach einer Korrektur: nur die Testfälle dieser Fehlerberichte (`alle` = alle) | 1–3 min |

Einzelner Testfall: `dotnet test TvZes.Tests --filter "DisplayName~TF-AR-03-01"`.
Alle Fälle auflisten: `dotnet test TvZes.Tests --list-tests`.

**Reihenfolge:** zuerst `dotnet test`, danach die Lasttests (TP-17 ist nach dem Sperrtest 2 min gesperrt; Last während
Funktionstests verfälscht Messungen), zum Schluss `protokoll`. Die Tests laufen nacheinander in der Reihenfolge des
Testkonzepts (Smoke → TB-1 → TB-2 → TB-3 → Oberfläche), weil sie dieselbe Testumgebung verwenden.

## Wie ein Testfall aufgebaut ist

Jeder Testfall heisst wie im Testkonzept (`TF-<Bereich>-<Anforderung>-<lfd. Nr.> · Titel`), trägt Anforderung, Prio,
Methode, Testperson und Soll-Ergebnis und hält das beobachtete Ist-Ergebnis fest:

```csharp
[Fact(DisplayName = "TF-AB-04-01 · Feiertag 25.12.2026 reduziert die Sollzeit auf 0")]
public Task TF_AB_04_01()
{
    var r = Ref("TF-AB-04-01");                      // Handrechnung aus testdaten/referenzwerte.json
    return Faelle.Ausfuehren(new Meta { Anforderung = "FA-AB-04", Prio = 1, Soll = "…" }, async f =>
    {
        …
        f.Ist($"Soll 25.12. = {fe.I("soll")} min, …");                    // Ist-Ergebnis fürs Protokoll
        f.Weich.Gleich(fe.I("soll"), r.I("soll_feiertag"), "Soll am Feiertag");  // weiter prüfen, Fall wird trotzdem rot
        f.Hart.Gleich(woche, r.I("soll_woche_21_25"), "Wochensoll");      // bricht den Fall sofort ab
    });
}
```

Erwartete Werte kommen nie aus Tempus selbst, sondern aus `testdaten/referenzwerte.json` (von Hand gerechnet) und aus
dem Orakel `Orakel.Monat()`, das Soll/Ist/Saldo unabhängig vom Tempus-Code aus Wochenplan, Abwesenheiten und
Buchungen berechnet. Weicht Tempus ab, ist der Testfall **rot** – Fehler in Tempus werden nicht korrigiert, sondern mit
einem Fehlerbericht (`berichte/fehler.json`) belegt.

## Nachtest nach einer Korrektur

```powershell
dotnet run --project TvZes.Werkzeuge -- nachtest FB-01 FB-02 --version="1.1.1 (Korrektur Feiertage und Admin-Rechte)"
```

Das Programm sucht in `berichte/fehler.json` die Testfälle der genannten Fehlerberichte, führt nur diese aus (Lastfälle
über das Lastprogramm) und schreibt alles nach `ergebnisse/nachtest/<Zeitstempel>/`. Die Hauptergebnisse bleiben
unverändert. `Nachtest.md` hält Version, Prüfsumme des Frontends (zeigt, ob tatsächlich eine neue Version läuft) und das
Urteil je Fehlerbericht fest: **behoben** nur, wenn alle zugehörigen Testfälle bestanden haben. Danach den vollständigen
Regressionstest ausführen und erst dann den Fehlerbericht schliessen.

## Ausgangszustand und Aufräumen

- Alle Testbuchungen und -anträge tragen eine Bemerkung, die mit `TVZES` beginnt. Das Aufräumen (`TvZes.Kern/Aufraeumen.cs`)
  läuft vor und nach jedem Testlauf automatisch: es löscht diese Daten, öffnet Abschlüsse und Lohnblätter von TP-13/TP-14,
  setzt das Passwort von TP-15 zurück und stellt Projektleitungen und Wochenpläne gemäss `testdaten/ausgangsstand.json`
  wieder her.
- Feste Testwerte stehen in `testdaten/`, nicht im Code: Testpersonen und Projekte (`testpersonen.json`; die Projekt-IDs
  liest `TvZes.Kern/Projekte.cs` zur Laufzeit über den Namen), Handrechnungen (`referenzwerte.json`), Lastkonten und
  Lasttage (`lastkonten.json`). Daten in der Zukunft berechnen die Tests aus dem Server-Datum.
- Nicht löschbar (Tempus kennt kein Löschen von Personen und Projekten): die Testkonten `tvzes.eintritt`, `tvzes.lohn`
  und das Projekt «TV-ZES Testprojekt P4». Sie werden wiederverwendet, falls vorhanden.

## Weitergabe der Ergebnisse

Es werden bewusst keine Playwright-Traces aufgezeichnet, weil sie den Eingangsschutz-Header enthalten würden.
`protokoll`, `nachtest` und das Ende jedes Testlaufs schwärzen Zugangsdaten in `ergebnisse/` zusätzlich automatisch.
Für die Abgabe genügen Protokoll (MD/CSV/XLSX), Last-Ergebnisse, Screenshots und Fehlerberichte.
