# TV-ZES – automatisierte Tests für Tempus

Testvorhaben Zeiterfassungssystem (M306/M450, Team DM/MY/LG). Grundlage: eigenes Pflichtenheft (TV-ZES-P2-PH v1.2),
Projektauftrag und Testkonzept v0.2. Testobjekt ist Tempus 1.1.0 in der Testumgebung `https://g06.ina3c.gbssg.ch`.

## Inhalt

| Ordner / Datei | Zweck |
|---|---|
| `tests/api/` | TB-1 Abrechnung, Lohn · TB-2 Berechtigungen (Rollenmatrix 60 Zellen), Sicherheit · TB-3 Zeiterfassung, Eingabeprüfung (über die HTTP-Schnittstelle) |
| `tests/ui/10-…` | TB-3 in den drei Nutzungsumgebungen (Büro/Edge, Homeoffice/Chrome, unterwegs/Smartphone) |
| `tests/ui/20-…` | Funktionsumfang laut Pflichtenheft in der Oberfläche (Büro/Edge) |
| `last/lasttest.mjs` | TB-4 Last und Datenintegrität (Ersatz für JMeter, Begründung im Abschlussbericht) |
| `lib/tempus.js` | Anmeldung, HTTP-Client, Datumshilfen, **unabhängiges Rechenorakel** für Soll/Ist/Saldo |
| `testdaten/` | Testpersonen (TP-01…TP-19), Referenzwerte (von Hand gerechnet), Lastkonten, Ausgangsstand |
| `tools/` | Setup/Teardown, Aufräumen, Protokollgenerator, Nachtest, Schwärzen, Kurzübersicht |
| `ergebnisse/` | wird beim Lauf erzeugt: Protokoll (MD, CSV, XLSX), HTML-Bericht, Screenshots, Last-Ergebnisse |
| `berichte/` | Abschlussbericht mit Einführungsempfehlung je Risiko, Fehlerberichte, manuelle Testfälle, Vorabmeldung der kritischen Fehler (Markdown) |
| `berichte/word/` | dieselben Berichte als Word-Dokumente für die Abgabe |
| `dokumente/` | Testkonzept TV-ZES (Grundlage der Tests; Abweichungen im Abschlussbericht, Kapitel 7) |
| `ergebnisse/nachtest/` | Nachtest-Protokolle nach Korrekturen (`npm run nachtest`) |

## Voraussetzungen

- Node.js ≥ 20, Microsoft Edge und Google Chrome installiert
- Zugang zur Testumgebung (Eingangsschutz und Passwort der Testkonten, siehe `ina3c-g06.md`)

```powershell
npm install
npx playwright install chromium
copy .env.example .env    # danach .env mit den Zugangsdaten füllen – die Datei nie weitergeben oder einchecken
```

## Ausführen

| Befehl | Was | Dauer |
|---|---|---|
| `npm test` | alle Funktionstests: API + drei Nutzungsumgebungen | ca. 10 min |
| `npm run test:api` | nur API-Tests (TB-1, TB-2, TB-3) | ca. 7 min |
| `npm run test:ui` | nur Oberflächentests | ca. 3 min |
| `npm run test:firefox` | Firefox-Stichprobe (Prio 3), wo Firefox starten darf | 1 min |
| `npm run last:gleichzeitig` | 50 Benutzer × 10 Einträge gleichzeitig, Wettlauf | 1 min |
| `npm run last:auswertung` | Auswertungen unter paralleler Last | < 1 min |
| `npm run last:dauer` | Dauerlast 50 Benutzer, 60 min (`-- --minuten=N` für kürzer) | 60 min |
| `npm run protokoll` | erzeugt `ergebnisse/Testprotokoll.md/.csv` und `TV-ZES_Testfaelle_und_Protokoll.xlsx` | Sekunden |
| `npm run aufraeumen` | stellt den Ausgangszustand wieder her | Sekunden |
| `npm run nachtest -- FB-01 [FB-02 …]` | Nachtest nach einer Korrektur: nur die Testfälle dieser Fehlerberichte (`alle` = alle) | 1–3 min |
| `npx playwright show-report ergebnisse/html-report` | HTML-Bericht mit Screenshots und Traces öffnen | |

Einzelner Testfall: `npx playwright test -g "TF-AR-03-01"`.

**Reihenfolge:** zuerst `npm test`, danach die Lasttests (TP-17 ist nach dem Sperrtest 2 min gesperrt; Last während
Funktionstests verfälscht Messungen), zum Schluss `npm run protokoll`.

## Nachtest nach einer Korrektur

Liefert das Entwicklungsteam eine Korrektur, zuerst nur die betroffenen Fehlerberichte nachtesten:

```
npm run nachtest -- FB-01 FB-02 --version="1.1.1 (Korrektur Feiertage und Admin-Rechte)"
```

Das Skript sucht in `berichte/fehler.json` die Testfälle der genannten Fehlerberichte, führt nur diese aus (Lastfälle
über das Lastskript) und schreibt alles nach `ergebnisse/nachtest/<Zeitstempel>/`. Die Hauptergebnisse bleiben
unverändert. `Nachtest.md` hält Version, Prüfsumme des Frontends (zeigt, ob tatsächlich eine neue Version läuft) und das
Urteil je Fehlerbericht fest: **behoben** nur, wenn alle zugehörigen Testfälle bestanden haben. Danach den vollständigen
Regressionstest ausführen (`npm test`, `npm run last:gleichzeitig`, `npm run protokoll`) und erst dann den Fehlerbericht
schliessen. Ein Probelauf vom 19.12.2026 ohne Korrektur liegt unter `ergebnisse/nachtest/` (FB-01, FB-19: weiterhin offen).

## Ausgangszustand und Aufräumen

- Alle Testbuchungen und -anträge tragen eine Bemerkung, die mit `TVZES` beginnt. `tools/aufraeumen.js` läuft vor und nach
  jedem Lauf automatisch: es löscht diese Daten, öffnet Abschlüsse und Lohnblätter von TP-13/TP-14, setzt das Passwort von
  TP-15 zurück, stellt die Projektleitungen gemäss `testdaten/ausgangsstand.json` und den Plan von TP-03 wieder her.
- Nicht löschbar (Tempus kennt kein Löschen von Personen und Projekten): die Testkonten `tvzes.eintritt`, `tvzes.lohn`
  und das Projekt «TV-ZES Testprojekt P4». Sie werden wiederverwendet, falls vorhanden.
- Erwartete Werte stammen aus `testdaten/referenzwerte.json` (von Hand gerechnet) und aus dem Orakel `referenzMonat()`,
  das Soll/Ist/Saldo unabhängig vom Tempus-Code aus Wochenplan, Abwesenheiten und Buchungen berechnet.

## Bewertung

Testfall-IDs folgen dem Testkonzept (`TF-<Bereich>-<Anforderung>-<lfd. Nr.>`); jede Durchführung protokolliert Anforderung,
Prio, Soll, Ist und Status (Annotationen → Protokollgenerator). Schweregrade und Freigabekriterien gemäss PH Tab. 20/21.

## Weitergabe der Ergebnisse

Playwright schreibt die Konfiguration samt Zugangsdaten in seine Ergebnisdateien. `npm run protokoll` schwärzt sie
automatisch (`tools/schwaerzen.js`). Den HTML-Bericht (`ergebnisse/html-report`) und die Traces (`ergebnisse/artefakte/**/trace.zip`)
**nicht weitergeben**: Sie können den Eingangsschutz-Header enthalten. Für die Abgabe genügen Protokoll (MD/CSV/XLSX),
Last-Ergebnisse, Screenshots und Fehlerberichte.
