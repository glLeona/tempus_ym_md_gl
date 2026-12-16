# Automatisierte Tests TV-ZES · Ausführungshinweise

Testbasis ist das Pflichtenheft TV-ZES V1.2 (Kennungen FA-ZE, FA-VA, NFA-KO, NFA-ZU). Die Tests prüfen Tempus aus Anwendersicht: Sie starten die Anwendung als eigenen Prozess, melden sich mit den Testkonten an und arbeiten über dieselbe HTTP-Schnittstelle wie die Oberfläche (API-Tests) oder bedienen die Oberfläche im Browser (Playwright). Am Quellcode von Tempus wird nichts verändert.

## Voraussetzungen

- Windows mit .NET 10 SDK, beim ersten Build Internetzugang für NuGet
- Microsoft Edge und Google Chrome installiert (für die Browsertests, kein zusätzlicher Download)
- Projektordner mit **Demodaten/tempus.sqlite3** im Ausgangsstand

## Ausführen

Im Projektstamm in PowerShell:

```powershell
./Tempus.Tests/Tests-ausfuehren.ps1
```

Weitere Varianten:

```powershell
./Tempus.Tests/Tests-ausfuehren.ps1 -Filter "Testbereich=TB-3"        # nur ein Testbereich
./Tempus.Tests/Tests-ausfuehren.ps1 -Filter "Anforderung=FA-VA-03"    # nur eine Anforderung
./Tempus.Tests/Tests-ausfuehren.ps1 -Sichtbar                         # Browser sichtbar mitverfolgen
```

In Visual Studio erscheinen die Tests im Test-Explorer und lassen sich dort auch einzeln starten.

## Ausgangszustand und Testdaten

- Jede Testklasse startet Tempus mit einer **frischen Kopie** von Demodaten/tempus.sqlite3 in einem temporären Ordner und auf einem freien Port. Die Arbeitsdaten im Ordner **Daten** werden nicht berührt. Nach dem Lauf wird der temporäre Ordner gelöscht.
- Ausgangsstand: 50 fiktive Personen (Eintritt 01.10.2026), 3 Projekte, 1896 Demobuchungen vom 01.10. bis 25.11.2026, keine Abwesenheiten, keine Monatsabschlüsse. Das Protokoll hält dazu den SHA-256-Wert der Demodatenbank fest.
- Neue Testbuchungen werden im Dezember 2026 erfasst, wo der Ausgangsstand keine Buchungen enthält. Jeder Testfall verwendet ein eigenes Konto (team01 bis team25), damit sich die Fälle nicht beeinflussen.
- Passwort aller Testkonten: Tempus-Demo26!

| Konto | Rolle | Verwendet in |
| --- | --- | --- |
| team01–team07 | Mitarbeitende (R-MA) | TF-ZE-01 bis TF-ZE-06 |
| team10–team17 | Mitarbeitende (R-MA) | TF-VA-01 bis TF-VA-08 |
| team20–team25 | Mitarbeitende (R-MA) | Browsertests TF-KO, TF-ZU, TF-VA-09 |
| hr | Personalbüro (R-PB) | Monatsabschluss in TF-ZE-06 |

## Testprotokoll

Jeder Lauf legt unter **Tempus.Tests/Testprotokolle/JJJJ-MM-TT_HHMM** ab:

| Datei | Inhalt |
| --- | --- |
| Testlauf.txt | Zeitpunkt, Rechner, Betriebssystem, .NET-Version, Quellstand (Git-Commit) |
| Testprotokoll.csv | Pro Testfall: Status (bestanden / nicht bestanden / blockiert), Zeitpunkt, Dauer, Ist-Ergebnis, Abweichung, Umgebung mit Tempus-Version. Öffnet direkt in Excel. |
| Testprotokoll.html | Übersicht zum Anschauen im Browser |
| Testprotokoll.trx | Vollständiges Protokoll mit allen Prüfschritten (Visual Studio) |

## Testfälle Teil 1 · TB-3 Zeiterfassung und Eingabeprüfung

| Testfall | Anforderung | Prio | Prüfung (Soll) |
| --- | --- | --- | --- |
| TF-ZE-01 | FA-ZE-01 | 1 | Buchung erscheint mit identischen Werten, Dauer = Ende − Beginn (255 min) |
| TF-ZE-02 | FA-ZE-01 | 1 | Buchung ist nach Abmelden und Neustart des Servers unverändert vorhanden |
| TF-ZE-03 | FA-ZE-02 | 1 | 3 Einträge auf 3 Projekte, Tagestotal 435 min = Summe der Einträge |
| TF-ZE-04 | FA-ZE-04 | 1 | Nach dem Ändern stimmen Tag, Monat und Projektsumme sofort (300 min) |
| TF-ZE-05 | FA-ZE-04 | 1 | Nach dem Löschen bleibt nur die andere Buchung, Summen 240 min |
| TF-ZE-06 | FA-ZE-05 | 1 | Nach Abschluss durch hr: Ändern, Löschen, Erfassen abgelehnt, Daten unverändert |
| TF-VA-01 | FA-VA-01 | 1 | Ohne Datum, Projekt, Beginn oder Ende: Meldung, kein Eintrag |
| TF-VA-02 | FA-VA-02 | 1 | 08:00–08:00 und 08:00–07:59 abgelehnt |
| TF-VA-03 | FA-VA-02 | 1 | 08:00–08:01 gespeichert, Dauer 1 min |
| TF-VA-04 | FA-VA-03 | 1 | 09:30–11:00 gegen 08:00–10:00 abgelehnt, 10:00–11:00 gespeichert |
| TF-VA-05 | FA-VA-04 | 1 | 31.02.2026, 2026-13-01, Buchstaben als Datum abgelehnt |
| TF-VA-06 | FA-VA-04 | 1 | 24:60, 25:00, Buchstaben als Uhrzeit abgelehnt |
| TF-VA-07 | FA-VA-05 | 2 | Arbeitszeit für morgen abgelehnt, Ferien im nächsten Monat gespeichert |
| TF-VA-08 | FA-VA-07 | 1 | Vier fehlgeschlagene Korrekturen, bestehende Buchungen unverändert |
| TF-VA-09 | FA-VA-07 | 1 | Browser: nach Fehlermeldung bleiben alle Formularfelder befüllt |
| TF-KO-01 | NFA-KO-01 | 1 | Erfassen, Ändern, Neuladen in Büro (Edge), Homeoffice (Chrome), unterwegs (Smartphone) |
| TF-KO-02 | NFA-KO-02 | 1 | Bei 360 px kein horizontales Scrollen |
| TF-ZU-01 | NFA-ZU-03 | 1 | Verbindungsabbruch beim Speichern: verständliche Meldung, Eingaben bleiben, kein Teil- oder Doppeleintrag |

Jeder Negativtest prüft zusätzlich FA-VA-06: HTTP 400, die Meldung nennt die Ursache (Stichwort) und enthält keine technischen Angaben wie Exception, SQL oder Stacktrace. Der Datenbestand (Journal, Tageswerte, Summen, Projektstunden) wird vor und nach jedem Fehlversuch verglichen.

## Abgrenzung

- Die Netzanbindung über VPN ist nicht Teil der lokalen Testumgebung. Für Homeoffice und unterwegs werden Gerät, Browser und Bildschirm geprüft, ein Verbindungsabbruch wird mit dem Offline-Modus von Playwright nachgestellt.
- Ob eine Meldung zusätzlich das Feld und einen Korrekturhinweis nennt (FA-VA-06), wird beim manuellen Durchgang beurteilt. Die gesammelten Meldungen stehen im Testprotokoll.
