# Manuelle Testfälle TV-ZES (wiederholbar)

Diese Testfälle lassen sich nicht sinnvoll automatisieren: Sie brauchen Menschen, echte Geräte oder Unterlagen des
Betreibers. Sie sind so beschrieben, dass jedes Teammitglied sie gleich durchführen kann. **Stand 20.12.2026: TF-ZU-04-01 und TF-SI-09-01
durchgeführt, die übrigen noch nicht.** Im Abschlussbericht stehen sie als offene Prüfungen. Die Ergebnisse tragt ihr in die Protokolltabelle am
Ende ein (Status: bestanden / nicht bestanden / blockiert).

Allgemeine Vorbedingungen: Testumgebung `https://g06.ina3c.gbssg.ch`, Software 1.1.0 (Frontend-Stand 26.11.2026,
tempus.js-Hash `fe03e9264b4702ee`). Vor dem Test `dotnet run --project TvZes.Werkzeuge -- aufraeumen` ausführen. Alle Bemerkungen beginnen mit `TVZES-M`.

---

## TF-IF-01-01 · Erfassungsdauer eingearbeiteter Personen (NFA-IF-01, Prio 1)

| | |
|---|---|
| Methode | Zeitmessung mit Stoppuhr, 3 Tester × 3 Durchläufe × 2 Geräte (Desktop Edge, Smartphone) |
| Testperson | Gerätekonten aus `testdaten/testpersonen.json → geraete` (je Tester ein eigenes Konto) |
| Vorbedingung | Jede Person hat die Erfassung vorher mindestens dreimal geübt (Einarbeitung). Angemeldet, Startseite «Übersicht» offen. |
| Schritte | 1. Stoppuhr starten. 2. «Zeit erfassen». 3. Datum (letzter Werktag), Projekt «Kundenportal», 08:00–12:00, Pause 15, Bemerkung `TVZES-M-IF01`. 4. «Speichern». 5. Stoppuhr stoppen, sobald «Änderung gespeichert.» erscheint. 6. Buchung wieder löschen. |
| Soll | Jede der 18 Messungen ≤ 60 s. |
| Hinweis | Die Automatisierung (TF-KO-01-01) braucht 3–4 s von der Anmeldung bis zur Bestätigung. Das ist nur die technische Untergrenze, keine Messung der Bedienbarkeit. |

## TF-IF-02-01 · Bedienung ohne Schulung (NFA-IF-02, Prio 2)

| | |
|---|---|
| Methode | Beobachtungstest (Thinking aloud) mit 3 Personen ohne Tempus-Kenntnis |
| Schritte | Aufgabe mündlich stellen: «Erfasse deine Arbeit von gestern 08:00–12:00 auf Kundenportal und beantrage Ferien für den 11.01.2027.» Keine Hilfe geben. Beobachten und notieren, wo die Person stockt. |
| Soll | Alle 3 lösen beide Aufgaben ohne Hilfe. |
| Aufräumen | Ferienantrag zurückziehen, Buchung löschen. |

## TF-KO-01-02 · Echtes Smartphone iOS/Safari und Android/Chrome (NFA-KO-01, Prio 1)

| | |
|---|---|
| Grund | Automatisiert wurde «unterwegs» nur mit der Smartphone-Emulation von Chrome geprüft. Die Windows-Sicherheit auf dem Testrechner blockiert die Programme von Playwright-WebKit und -Firefox. |
| Schritte | Auf einem iPhone (aktuelles iOS, Safari) und einem Android-Gerät (Chrome) über Mobilfunk (WLAN aus) die Schritte von TF-KO-01-01 durchführen: anmelden, Buchung erfassen, neu laden, ändern, löschen. Danach TF-ZU-03-01 mit dem Flugmodus während «Speichern» durchführen. Browser- und OS-Version notieren. |
| Soll | Wie TF-KO-01-01 / TF-ZU-03-01. |

## TF-KO-03-01 · Stichprobe Firefox (NFA-KO-03, Prio 2)

| | |
|---|---|
| Automatisch | `TVZES_FIREFOX=1 dotnet test TvZes.Tests --filter "DisplayName~stichprobe-firefox"` auf einem Rechner, auf dem Firefox starten darf (TF-KO-01-01 und TF-RE-01-01 in der Umgebung stichprobe-firefox). |
| Manuell | Alternativ TF-KO-01-01 im aktuellen Firefox und in der Vorgängerversion von Hand durchführen. |

## TF-ZU-04-01 · Hinweis nach automatischer Abmeldung (NFA-ZU-04, Prio 2)

| | |
|---|---|
| Schritte | 1. Anmelden, «Zeit erfassen» öffnen, Felder ausfüllen und **nicht** speichern. 2. In einem zweiten Tab abmelden (beendet die Sitzung). 3. Im ersten Tab «Speichern». |
| Soll | Ein Hinweis erscheint, dass die Sitzung abgelaufen ist. Die Eingaben gehen nicht stillschweigend verloren, und zuvor gespeicherte Buchungen sind unverändert. |
| Beobachtung im Code | Bei HTTP 401 wechselt Tempus sofort zur Anmeldeseite («Bitte erneut anmelden.»). Die Eingaben im Dialog gehen dabei voraussichtlich verloren. Das ist mit diesem Test zu bestätigen. |

## TF-RE-02-01 · Aufbewahrung 5 Jahre (NFA-RE-02, Prio 1)

| | |
|---|---|
| Methode | Dokumentenprüfung und Interview mit dem Betreiber (LME AG / Entwicklungsteam) |
| Prüfpunkte | 1. Gibt es eine Lösch- oder Archivfunktion? (In der Oberfläche fehlt sie, es gibt kein Löschen von Personen.) 2. Backup-Konzept und Aufbewahrungsdauer der SQLite-Datenbank. 3. Ist ein Datum vor dem Eintritt bzw. bis 2000 abrufbar (Monatsauswahl 2000-01 bis 2099-12)? |
| Soll | Schriftlich bestätigt: Arbeitszeitdaten sind mindestens 5 Jahre nach Ablauf abrufbar (ArGV 1 Art. 73). |

## TF-SI-09-01 · Mitternacht und Zeitumstellung (Tempus-PH F05, ergänzend)

| | |
|---|---|
| Schritte | Buchung 22:00–02:00 versuchen. Danach am 28.03.2027 (Sommerzeit) 01:30–03:30 erfassen. |
| Soll | Klare Meldung bzw. richtige Dauer. Tempus lässt nur Buchungen innerhalb eines Tages zu. Wer über Mitternacht arbeitet, muss die Zeit auf zwei Buchungen aufteilen. Das ist mit dem Auftraggeber zu klären. |

---

## Protokoll manuelle Durchführung

| Datum | Tester | TF-ID | Gerät / Browser / Version | Ist-Ergebnis | Status | Fehler-ID |
|---|---|---|---|---|---|---|
| | | TF-IF-01-01 | | | | |
| | | TF-IF-02-01 | | | | |
| | | TF-KO-01-02 | | | | |
| | | TF-KO-03-01 | | | | |
| 20.12.2026, 22:25 | GL | TF-ZU-04-01 | Microsoft Edge 1920×1080 (Playwright), Konto chiara.bernasconi | Formular ausgefüllt (19.12., 08:00–12:00, Pause 15), im zweiten Tab abgemeldet, im ersten Tab «Speichern»: Tempus wechselt ohne Hinweis zur Anmeldeseite, die Eingaben sind verloren, keine Buchung gespeichert (Buchungen des Kontos im Dezember vorher 0, nachher 0). Beleg: ergebnisse/artefakte/manuell/TF-ZU-04-01-nach-speichern.png | nicht bestanden | – (Fehlerbericht noch nicht erfasst) |
| | | TF-RE-02-01 | | | | |
| 20.12.2026, 22:25 | GL | TF-SI-09-01 | API (HTTP), Konto TP-01 | 22:00–02:00: HTTP 400 «Das Ende muss am selben Tag nach dem Beginn liegen.»; Aufteilung 22:00–24:00: HTTP 204 (danach gelöscht). Zeitumstellung 28.03.2027 nicht prüfbar: HTTP 400 «Arbeitstag liegt ausserhalb des zulässigen Zeitraums.» (Datum in der Zukunft). Beleg: ergebnisse/artefakte/manuell/manuell-20-12-2026.log | bestanden (Mitternacht); Zeitumstellung blockiert | – |
