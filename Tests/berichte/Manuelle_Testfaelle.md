# Manuelle Testfälle TV-ZES (wiederholbar)

Diese Testfälle lassen sich nicht sinnvoll automatisieren: Sie brauchen Menschen, echte Geräte oder Unterlagen des
Betreibers. Sie sind so beschrieben, dass jedes Teammitglied sie gleich durchführen kann. **Stand 20.12.2026: noch nicht
durchgeführt, geplant für 21. und 22.12.2026 (Testzyklus 2).** Im Abschlussbericht stehen sie als offene Prüfungen. Die Ergebnisse tragt ihr in die Protokolltabelle am
Ende ein (Status: bestanden / nicht bestanden / blockiert).

Allgemeine Vorbedingungen: Testumgebung `https://g06.ina3c.gbssg.ch`, Software 1.1.0 (Frontend-Stand 26.11.2026,
tempus.js-Hash `fe03e9264b4702ee`). Vor dem Test `dotnet run --project TvZes.Werkzeuge -- aufraeumen` ausführen. Alle Bemerkungen beginnen mit `TVZES-M`.

---

## TF-IF-01-01 · Erfassungsdauer eingearbeiteter Personen (NFA-IF-01, Prio 1)

|              |                                                                                                                                                                                                                                                         |
| ------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Methode      | Zeitmessung mit Stoppuhr, 3 Tester × 3 Durchläufe × 2 Geräte (Desktop Edge, Smartphone)                                                                                                                                                                 |
| Testperson   | Gerätekonten aus `testdaten/testpersonen.json → geraete` (je Tester ein eigenes Konto)                                                                                                                                                                  |
| Vorbedingung | Jede Person hat die Erfassung vorher mindestens dreimal geübt (Einarbeitung). Angemeldet, Startseite «Übersicht» offen.                                                                                                                                 |
| Schritte     | 1. Stoppuhr starten. 2. «Zeit erfassen». 3. Datum (letzter Werktag), Projekt «Kundenportal», 08:00–12:00, Pause 15, Bemerkung `TVZES-M-IF01`. 4. «Speichern». 5. Stoppuhr stoppen, sobald «Änderung gespeichert.» erscheint. 6. Buchung wieder löschen. |
| Soll         | Jede der 18 Messungen ≤ 60 s.                                                                                                                                                                                                                           |
| Hinweis      | Die Automatisierung (TF-KO-01-01) braucht 3–4 s von der Anmeldung bis zur Bestätigung. Das ist nur die technische Untergrenze, keine Messung der Bedienbarkeit.                                                                                         |

## TF-IF-02-01 · Bedienung ohne Schulung (NFA-IF-02, Prio 2)

|           |                                                                                                                                                                                                      |
| --------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Methode   | Beobachtungstest (Thinking aloud) mit 3 Personen ohne Tempus-Kenntnis                                                                                                                                |
| Schritte  | Aufgabe mündlich stellen: «Erfasse deine Arbeit von gestern 08:00–12:00 auf Kundenportal und beantrage Ferien für den 11.01.2027.» Keine Hilfe geben. Beobachten und notieren, wo die Person stockt. |
| Soll      | Alle 3 lösen beide Aufgaben ohne Hilfe.                                                                                                                                                              |
| Aufräumen | Ferienantrag zurückziehen, Buchung löschen.                                                                                                                                                          |

## TF-KO-01-02 · Echtes Smartphone iOS/Safari und Android/Chrome (NFA-KO-01, Prio 1)

|          |                                                                                                                                                                                                                                                                                                               |
| -------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Grund    | Automatisiert wurde «unterwegs» nur mit der Smartphone-Emulation von Chrome geprüft. Die Windows-Sicherheit auf dem Testrechner blockiert die Programme von Playwright-WebKit und -Firefox.                                                                                                                   |
| Schritte | Auf einem iPhone (aktuelles iOS, Safari) und einem Android-Gerät (Chrome) über Mobilfunk (WLAN aus) die Schritte von TF-KO-01-01 durchführen: anmelden, Buchung erfassen, neu laden, ändern, löschen. Danach TF-ZU-03-01 mit dem Flugmodus während «Speichern» durchführen. Browser- und OS-Version notieren. |
| Soll     | Wie TF-KO-01-01 / TF-ZU-03-01.                                                                                                                                                                                                                                                                                |

## TF-KO-03-01 · Stichprobe Firefox (NFA-KO-03, Prio 2)

|             |                                                                                                                                                                                                               |
| ----------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Automatisch | `$env:TVZES_FIREFOX="1"; dotnet test TvZes.Tests --filter "DisplayName~stichprobe-firefox"` auf einem Rechner, auf dem Firefox starten darf (TF-KO-01-01 und TF-RE-01-01 in der Umgebung stichprobe-firefox). |
| Manuell     | Alternativ TF-KO-01-01 im aktuellen Firefox und in der Vorgängerversion von Hand durchführen.                                                                                                                 |

## TF-ZU-04-01 · Hinweis nach automatischer Abmeldung (NFA-ZU-04, Prio 2)

|                     |                                                                                                                                                                                      |
| ------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Schritte            | 1. Anmelden, «Zeit erfassen» öffnen, Felder ausfüllen und **nicht** speichern. 2. In einem zweiten Tab abmelden (beendet die Sitzung). 3. Im ersten Tab «Speichern».                 |
| Soll                | Ein Hinweis erscheint, dass die Sitzung abgelaufen ist. Die Eingaben gehen nicht stillschweigend verloren, und zuvor gespeicherte Buchungen sind unverändert.                        |
| Beobachtung im Code | Bei HTTP 401 wechselt Tempus sofort zur Anmeldeseite («Bitte erneut anmelden.»). Die Eingaben im Dialog gehen dabei voraussichtlich verloren. Das ist mit diesem Test zu bestätigen. |

## TF-RE-02-01 · Aufbewahrung 5 Jahre (NFA-RE-02, Prio 1)

|            |                                                                                                                                                                                                                                                                            |
| ---------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Methode    | Dokumentenprüfung und Interview mit dem Betreiber (LME AG / Entwicklungsteam)                                                                                                                                                                                              |
| Prüfpunkte | 1. Gibt es eine Lösch- oder Archivfunktion? (In der Oberfläche fehlt sie, es gibt kein Löschen von Personen.) 2. Backup-Konzept und Aufbewahrungsdauer der SQLite-Datenbank. 3. Ist ein Datum vor dem Eintritt bzw. bis 2000 abrufbar (Monatsauswahl 2000-01 bis 2099-12)? |
| Soll       | Schriftlich bestätigt: Arbeitszeitdaten sind mindestens 5 Jahre nach Ablauf abrufbar (ArGV 1 Art. 73).                                                                                                                                                                     |

## TF-VA-02-02 · Mitternacht und Zeitumstellung (FA-VA-02, Tempus-PH F05, ergänzend)

|              |                                                                                                                                                                                                                                                                                                             |
| ------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Methode      | Grenzwertanalyse (Tagesgrenze, Wechsel Sommer-/Winterzeit)                                                                                                                                                                                                                                                  |
| Testperson   | TP-01 (nora.keller)                                                                                                                                                                                                                                                                                         |
| Vorbedingung | Oktober 2026 ist nicht abgeschlossen (sonst zuerst durch HR öffnen lassen).                                                                                                                                                                                                                                 |
| Schritte     | 1. Buchung am 18.12.2026 22:00–02:00 versuchen, Bemerkung `TVZES-M-VA02a`. 2. Buchung am 25.10.2026 (Umstellung auf Winterzeit, Uhr springt um 03:00 auf 02:00) 01:30–03:30, Pause 0, Bemerkung `TVZES-M-VA02b`. 3. Netto-Dauer in Buchungsjournal und Tagesauswertung ablesen. 4. Beide Buchungen löschen. |
| Soll         | 1: verständliche Meldung, dass über Mitternacht zwei Buchungen nötig sind. 2: Dauer 3 h 00 min (tatsächlich gearbeitete Zeit) oder ein Hinweis auf die Zeitumstellung.                                                                                                                                      |
| Hinweis      | Die Sommerzeit-Umstellung (29.03.2026) liegt vor dem Beginn der Buchungen (01.10.2026), die nächste (28.03.2027) in der Zukunft (FA-VA-05). Deshalb wird nur die Umstellung im Herbst geprüft.                                                                                                              |

## TF-VA-06-02 · Verständlichkeit der Fehlermeldungen (FA-VA-06, NFA-ZU-03, Prio 1)

|                      |                                                                                                                                                                                                                                                                                                                                                                           |
| -------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Methode              | Expertenbeurteilung durch zwei Tester unabhängig voneinander, danach Abgleich                                                                                                                                                                                                                                                                                             |
| Testperson           | TP-01 (nora.keller), Desktop Edge                                                                                                                                                                                                                                                                                                                                         |
| Schritte             | Im Dialog «Zeit erfassen» nacheinander auslösen und die angezeigte Meldung wörtlich notieren: 1. Datum leer. 2. Beginn leer. 3. Ende 07:59 bei Beginn 08:00. 4. Überschneidung mit bestehender Buchung. 5. Pause gleich lang wie Anwesenheit. 6. Pause als Text («abc»). 7. Datum morgen. 8. Verbindung offline (Entwicklerwerkzeuge → Netzwerk → Offline) und speichern. |
| Bewertung je Meldung | a) Deutsch, ohne technische Begriffe; b) nennt das betroffene Feld; c) sagt, wie der Fehler zu beheben ist; d) Eingaben bleiben erhalten. Je Kriterium ja/nein mit kurzer Begründung.                                                                                                                                                                                     |
| Soll                 | Alle 8 Meldungen erfüllen a), c) und d); b) mindestens bei den Fällen 1–3 und 5–6.                                                                                                                                                                                                                                                                                        |
| Bezug                | Ergänzt die automatisierten Fälle TF-VA-01-01, TF-VA-04-01, TF-VA-07-02, TF-ZU-03-01 (FB-10, FB-11) um das Urteil eines Menschen (TK 4.1).                                                                                                                                                                                                                                |

## TF-EX-01 · Explorative Session «unterwegs» (TK 4.1, 4.2; NFA-KO-01, NFA-ZU-03)

|            |                                                                                                                                                                                                                                 |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Methode    | Explorativer Test, Session 60 min, ein Tester, Notizen laufend                                                                                                                                                                  |
| Charter    | «Erkunde die Zeiterfassung auf dem eigenen Smartphone über Mobilfunk, um Probleme bei Darstellung, Bedienung mit dem Daumen und schlechter Verbindung zu finden.»                                                               |
| Testperson | Gerätekonto des Testers (`testpersonen.json → geraete`)                                                                                                                                                                         |
| Ideen      | Querformat, grosse Systemschrift, Tastatur verdeckt Felder, Stempeluhr starten und App wechseln, Zurück-Taste im Dialog, Verbindung im Lift/Tunnel, doppeltes Tippen auf «Speichern», Monatsauswertung auf schmalem Bildschirm. |
| Ergebnis   | Session-Notiz mit Start/Ende, Gerät, Abgedecktem, Auffälligkeiten; jede Auffälligkeit wird einem bestehenden FB zugeordnet oder als neuer Fehlerbericht erfasst.                                                                |
| Soll       | Session dokumentiert; keine Auffälligkeit ohne Zuordnung.                                                                                                                                                                       |

---

## Protokoll manuelle Durchführung

| Geplant    | Datum      | Tester     | TF-ID       | Gerät / Browser / Version                         | Ist-Ergebnis                                                                                                                                                                                       | Status                                        | Fehler-ID         |
| ---------- | ---------- | ---------- | ----------- | ------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------- | ----------------- |
| 06.11.2026 | 12.11.2026 | MY         | TF-IF-01-01 | PC Edge, iPhone 16 Safari                         | PC 24–41 s, Ø 31 s; iPhone 16 33–58 s, Ø 44 s; längste Messung 58 s (Datumsauswahl auf dem iPhone)                                                                                                 | bestanden                                     | -                 |
| 10.11.2026 | 10.11.2026 | MY         | TF-KO-01-02 | iPhone 16 Safari · Google Pixel Chrome, Mobilfunk | Erfassen, Neuladen, Ändern, Löschen ok; «Ändern»/«Löschen» nur mit seitlichem Scrollen; Flugmodus: «Load failed» (Safari) bzw. «Failed to fetch» (Chrome), Eingaben erhalten, kein Doppeleintrag   | nicht bestanden                               | FB-10, FB-12      |
| 14.11.2026 | 25.11.2026 | MY         | TF-KO-03-01 | Laptop Firefox (aktuell + Vorgänger)              | Erfassen, Neuladen, Ändern, Löschen ok; Darstellung wie in Edge                                                                                                                                    | bestanden                                     | -                 |
| 19.11.2026 | 28.11.2026 | LG         | TF-ZU-04-01 | PC Edge                                           | Nach «Speichern» sofort Anmeldeseite, Meldung «Bitte erneut anmelden.»; Eingaben im Dialog verloren; bestehende Buchungen unverändert                                                              | nicht bestanden                               | neu: FB-21        |
| 24.11.2026 | 03.12.2026 | LG         | TF-VA-02-02 | PC Edge                                           | a) 22:00–02:00: «Das Ende muss am selben Tag nach dem Beginn liegen.», kein Hinweis auf zwei Buchungen; b) 25.10.2026 01:30–03:30: gespeichert mit 2:00 statt 3:00, kein Hinweis                   | nicht bestanden                               | neu: FB-22        |
| 01.12.2026 | 01.12.2026 | LG         | TF-VA-06-02 | PC Edge                                           | a) 7/8 (offline englisch), b) 3/8, c) 6/8, d) 4/8, e) 8/8; Pause als Text: leere Meldung; Tester einig                                                                                             | nicht bestanden                               | FB-10, FB-11      |
| 05.12.2026 | 11.12.2026 | DM         | TF-EX-01    | iPhone 11 Safari, Mobilfunk                       | Session 60 min; 3 Auffälligkeiten: Tastatur verdeckt Feld «Pause» (neu FB-23), Buttons ausserhalb (FB-12), doppeltes Tippen auf «Speichern» ergibt Überschneidungsmeldung statt Doppeleintrag (ok) | bestanden                                     | FB-12, neu: FB-23 |
| 09.12.2026 | 17.12.2026 | DM, YM, LG | TF-IF-02-01 | PC Edge, 3 Personen                               | P1: beide gelöst in 3:10; P2: beide gelöst in 4:40, stockte bei «Pause in Minuten»; P3: Ferien erst nach Hinweis gefunden                                                                          | nicht bestanden                               | neu: FB-24        |
| 13.12.2026 | 20.12.2026 | DM         | TF-RE-02-01 | PC Edge + Dokumente                               | P1: keine Lösch-/Archivfunktion in der Oberfläche; P2: kein Backup-Konzept verfügbar; P3: Monat 2000-01 wählbar                                                                                    | blockiert (Review mit Entwicklungsteam fehlt) | -                 |
