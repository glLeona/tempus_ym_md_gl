# Fehlerberichte TV-ZES – Tempus

Softwareversion: 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) · Testumgebung https://g06.ina3c.gbssg.ch · Testlauf 19.12.2026, 21:48:20 · Tester MY (automatisiert)

Schweregrade gemäss PH Tab. 20 (kritisch / hoch / mittel / gering), Behebungspriorität «sofort» / «vor Einführung» / «später» (vom Auftraggeber mit dem Entwicklungsteam zu bestätigen).

| ID | Titel | Schweregrad | Priorität | Anforderung | Status |
|---|---|---|---|---|---|
| FB-01 | Feiertage werden nicht berücksichtigt: 25.12. hat Soll 8 h und wird als Ferientag angerechnet | kritisch | sofort | FA-AB-03, FA-AB-04 (Prio 1, Z2) | offen |
| FB-02 | Rolle Administration sieht und bearbeitet Personal-, Abrechnungs- und Gesundheitsdaten (Matrix F3, F5–F10) | kritisch | sofort | FA-BR-02, FA-BR-05 (Prio 1, Z3) | offen |
| FB-03 | Personalbüro kann Buchungen anderer Personen nicht korrigieren; Pensum nicht durch HR änderbar | hoch | vor Einführung | FA-ZE-06, FA-BR-02 F4/F9, FA-BR-07 (Prio 1, Z2/Z3) | offen |
| FB-04 | Änderungsprotokoll enthält keinen alten Wert und keine Begründung | hoch | vor Einführung | FA-ZE-06 (Prio 1, Z2) | offen |
| FB-05 | Abwesenheitstypen Unfall, Militär/Zivildienst/Zivilschutz, übrige bezahlte Abwesenheit und Halbtage fehlen | hoch | vor Einführung | FA-AB-01 (Prio 1, Z2) | offen |
| FB-20 | Personalbüro kann keine Abwesenheiten (z. B. Krankheit) für andere Personen erfassen | hoch | vor Einführung | FA-AB-07 (Prio 1, Z2) | offen |
| FB-06 | Keine Projektzuweisung: jede Person sieht und bebucht alle Projekte | hoch | vor Einführung | FA-ZE-03 (Prio 1) | offen |
| FB-07 | Kein Austrittsdatum und keine Kontodeaktivierung | hoch | vor Einführung | FA-BR-07, FA-BR-08 (Prio 1, Z3), FA-AR-05 (Prio 2) | offen |
| FB-08 | Last: Anmeldungen schlagen mit HTTP 503 fehl, Speichern bei Spitzenlast p95 > 11 s | hoch | vor Einführung | NFA-ZU-02 (Prio 1); Antwortzeit unter Spitzenlast über der 2-s-Grenze (das Abnahmekriterium von LE-01, die 60-min-Dauerlast, ist erfüllt) | offen |
| FB-09 | Gleichzeitige Bearbeitung: spätere Sitzung überschreibt Änderung ohne Hinweis (Lost Update) | mittel | vor Einführung | FA-VA-09 (Prio 2) | offen |
| FB-10 | Verbindungsabbruch zeigt «Failed to fetch» statt verständlicher Meldung | mittel | vor Einführung | NFA-ZU-03, FA-VA-06 (Prio 1) | offen |
| FB-11 | Fehlermeldungen nennen das Feld nicht; Pause als Text liefert leere Fehlermeldung | mittel | vor Einführung | FA-VA-01, FA-VA-04, FA-VA-06 (Prio 1) | offen |
| FB-12 | Smartphone (360 px): Schaltflächen «Ändern»/«Löschen» ausserhalb des sichtbaren Bereichs | mittel | vor Einführung | NFA-KO-02 (Prio 1) | offen |
| FB-13 | Gleichnamige Personen in HR-Auswahl und HR-Export nicht unterscheidbar | hoch | vor Einführung | FA-AR-10 (Prio 2), Q04 | offen |
| FB-14 | Sitzung läuft 12 h statt 30 min Inaktivität; Sperre erst nach 10 statt 5 Fehlversuchen | mittel | vor Einführung | NFA-SI-02, NFA-SI-03 (Prio 2) | offen |
| FB-15 | Keine Warnung bei Verstössen gegen das Arbeitsgesetz (Ruhezeit, 45-h-Woche) | mittel | später | FA-VA-08 (Prio 2) | offen |
| FB-16 | Abwesenheit kann an einem Tag mit Arbeitsbuchung nicht bewilligt werden | mittel | später | FA-AB-05 (Prio 2) | offen |
| FB-17 | Fehlende Funktionen Prio 2: Ferienguthaben, Wochenübersicht, Export Projektauswertung | mittel | später | FA-AB-06, FA-ZE-07, FA-PA-04 (Prio 2) | offen |
| FB-18 | Softwareversion in der Anwendung nicht ablesbar | gering | später | NFA-WA-01 (Prio 2) | offen |
| FB-19 | Projektleitung sieht nicht, wer aus dem Projekt abwesend ist (Matrix F7 «nur abwesend») | mittel | vor Einführung | FA-BR-02 F7 (Prio 1, Z3) | offen |

## FB-01 – Feiertage werden nicht berücksichtigt: 25.12. hat Soll 8 h und wird als Ferientag angerechnet

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **kritisch** / sofort |
| Anforderung / Risiko | FA-AB-03, FA-AB-04 (Prio 1, Z2) / RK-1 |
| Testfälle | TF-AB-03-01, TF-AB-04-01 (2 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Als TP-02 (olivia.zeller, 50 %) bzw. TP-01 anmelden. 2. Ferien 21.12.–27.12.2026 beantragen, als HR (TP-10) bewilligen. 3. Monatsauswertung Dezember öffnen, Tagesauswertung 25.12. und Gutschrift ablesen. |
| Testdaten | Wochenplan 480×5 (Vollzeit); Feiertag 25.12.2026 (Annahme A-05: gesetzliche Feiertage Kanton SG) |
| Erwartet | 25.12. Soll 0; Ferien 21.–27.12. = 4 Tage, Gutschrift 1920 min; Wochensoll 21.–25.12. = 32 h |
| Tatsächlich | 25.12. Soll 480 min; Gutschrift 2400 min (5 Tage); Wochensoll 40 h. Tempus hat keinen Feiertagskalender (Tempus-PH F08). |
| Auswirkung | Falsches Soll und falscher Saldo bei jeder Person in jedem Monat mit Feiertag → falsche Löhne/Saldi (Beispiel Tab. 20 «kritisch»). |
| Workaround | Kein gleichwertiger: HR müsste Feiertage pro Person als Abwesenheit erfassen; ergibt bei Ferien falsche Ferientage. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-02 – Rolle Administration sieht und bearbeitet Personal-, Abrechnungs- und Gesundheitsdaten (Matrix F3, F5–F10)

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **kritisch** / sofort |
| Anforderung / Risiko | FA-BR-02, FA-BR-05 (Prio 1, Z3) / RK-2 |
| Testfälle | TF-BR-02-03-R-AD, TF-BR-02-05-R-AD, TF-BR-02-06-R-AD, TF-BR-02-07-R-AD, TF-BR-02-08-R-AD, TF-BR-02-09-R-AD, TF-BR-02-10-R-AD (7 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Als TP-11 (andrea.schmid, Administration) anmelden. 2. GET /api/state?person=2 (oder Personenauswahl), GET /api/hr/hours, /api/project-report aufrufen. 3. Pensum einer anderen Person festlegen, Monatsabschluss auslösen. |
| Testdaten | Person 2 (luca.meier), Monat 2026-11 |
| Erwartet | Administration verwaltet nur Konten, Rollen, Projekte (Anhang B); kein Zugriff auf Arbeitszeiten, Saldi, Abwesenheitsgründe, Pensum, Abschluss anderer. |
| Tatsächlich | Alle Anfragen erlaubt (HTTP 200 bzw. fachliche 400 nach bestandener Berechtigungsprüfung); Abwesenheitsart «Krankheit» anderer Personen sichtbar. |
| Auswirkung | Unberechtigter Zugriff auf Personal- und Gesundheitsdaten (DSG). |
| Workaround | Organisatorisch: Admin-Rolle nur an HR vergeben – widerspricht der Rollentrennung. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-03 – Personalbüro kann Buchungen anderer Personen nicht korrigieren; Pensum nicht durch HR änderbar

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | FA-ZE-06, FA-BR-02 F4/F9, FA-BR-07 (Prio 1, Z2/Z3) / RK-1, RK-2 |
| Testfälle | TF-ZE-06-01, TF-BR-02-04-R-PB, TF-BR-02-09-R-PB (3 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Als TP-10 (HR) anmelden. 2. PUT /api/entries/{id} auf eine Buchung von TP-19 bzw. im Dialog einer anderen Person «Ändern» suchen. 3. POST /api/people/2/plan (Pensum). |
| Testdaten | Buchung von luca.meier; Monat abgeschlossen bzw. offen |
| Erwartet | HR korrigiert fremde Buchungen (auch im abgeschlossenen Monat) mit Protokoll; HR verwaltet Pensum mit Gültig-ab. |
| Tatsächlich | PUT → 400 «Buchung nicht gefunden.»; Pensum → 403 «Für diese Aktion fehlt die Berechtigung.» (nur Administration). |
| Auswirkung | Korrekturprozess der Abrechnung nicht wie gefordert möglich. |
| Workaround | HR öffnet Monat wieder, Person korrigiert selbst, HR schliesst erneut ab; Pensum durch Administration. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-04 – Änderungsprotokoll enthält keinen alten Wert und keine Begründung

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | FA-ZE-06 (Prio 1, Z2) / RK-1 |
| Testfälle | TF-ZE-06-02 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Als TP-01 Buchung 09:00–10:00 erfassen. 2. Auf 09:00–10:30 ändern. 3. Monatsauswertung → «Letzte Änderungen». |
| Testdaten | Notiz TVZES-ZE-06-02 |
| Erwartet | Protokoll mit Zeitpunkt, Person, altem Wert (09:00–10:00), neuem Wert und Begründung. |
| Tatsächlich | Nur «Arbeitszeit korrigiert · 09:00–10:30, 0 min Pause»; alter Wert und Begründung fehlen. |
| Auswirkung | Korrekturen nicht nachvollziehbar (Revisionssicherheit). |
| Workaround | Keiner im System. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-05 – Abwesenheitstypen Unfall, Militär/Zivildienst/Zivilschutz, übrige bezahlte Abwesenheit und Halbtage fehlen

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | FA-AB-01 (Prio 1, Z2) / RK-1, RK-2 |
| Testfälle | TF-AB-01-01, TF-AB-01-02 (2 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser); Büro · Microsoft Edge · 1920×1080; Homeoffice · Google Chrome · 1366×768; Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch) |
| Reproduktion | 1. Als TP-01 «Abwesenheit beantragen» öffnen bzw. POST /api/absences mit kind «Unfall». 2. Auswahl «Art» und Felder prüfen. |
| Testdaten | Arten laut PH; Halbtag 0,5 Tag |
| Erwartet | Alle fünf Typen ganz- oder halbtags erfassbar. |
| Tatsächlich | 400 «Abwesenheitsart unbekannt.»; vorhanden nur Ferien, Krankheit, Unbezahlter Urlaub, Sabbatical, Gleitzeitabbau; «Anträge gelten für ganze Tage». |
| Auswirkung | Unfall/Militär lassen sich nicht korrekt abrechnen (Versicherung, EO); Halbtage nur mit falschen Hilfsbuchungen. |
| Workaround | Unfall als Krankheit, Militär als Ferien erfassen und extern vermerken (fehleranfällig). |
| Beleg | `ergebnisse/artefakte/20-funktionsumfang-buero-T-060d4-wesenheit-halbtags-erfassen-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-060d4-wesenheit-halbtags-erfassen-buero-edge/trace.zip` |
| Status | offen |

## FB-20 – Personalbüro kann keine Abwesenheiten (z. B. Krankheit) für andere Personen erfassen

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | FA-AB-07 (Prio 1, Z2) / RK-1 |
| Testfälle | TF-AB-07-01 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Als TP-10 (HR) anmelden, Person TP-19 wählen, Register «Abwesenheiten». 2. Schaltfläche «Abwesenheit beantragen» suchen. 3. Per API POST /api/absences?person=2 {kind:Krankheit}. |
| Testdaten | Krankheit 11.01.2027, Notiz TVZES-AB-07 |
| Erwartet | HR erfasst, ändert und löscht Abwesenheiten aller Personen. |
| Tatsächlich | Schaltfläche nur im eigenen Konto; API legt den Antrag immer für das HR-Konto selbst an (HTTP 204, bei TP-19 nichts gespeichert). |
| Auswirkung | Krankmeldungen langzeitkranker oder abwesender Personen nicht erfassbar → Soll/Saldo falsch. |
| Workaround | Person beantragt selbst, HR bewilligt; bei Abwesenheit der Person nicht möglich. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-06 – Keine Projektzuweisung: jede Person sieht und bebucht alle Projekte

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | FA-ZE-03 (Prio 1) / RK-1 |
| Testfälle | TF-ZE-03-01 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Als Admin Projekt «TV-ZES Testprojekt P4» anlegen (TP-01 nicht zugewiesen). 2. Als TP-01 «Zeit erfassen» öffnen. 3. Auf P4 buchen. |
| Testdaten | P4, TP-01 |
| Erwartet | P4 erscheint nicht in der Auswahl; Buchung abgelehnt. |
| Tatsächlich | P4 in der Auswahl, Buchung HTTP 204 (Tempus F16: alle buchen auf alle Projekte). |
| Auswirkung | Fehlbuchungen auf fremde Projekte → falsche Projektabrechnung gegenüber Kunden. |
| Workaround | Kontrolle durch Projektleitung im Projektbericht. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-07 – Kein Austrittsdatum und keine Kontodeaktivierung

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | FA-BR-07, FA-BR-08 (Prio 1, Z3), FA-AR-05 (Prio 2) / RK-1, RK-2 |
| Testfälle | TF-AR-05-02, TF-BR-07-02, TF-BR-08-01 (3 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser); Büro · Microsoft Edge · 1920×1080; Homeoffice · Google Chrome · 1366×768; Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch) |
| Reproduktion | 1. Als TP-11 «Verwaltung» → «Konto anlegen» öffnen. 2. Felder und Schaltflächen prüfen. 3. Personendaten über /api/state ansehen. |
| Testdaten | Austritt 15.11.2026 (Referenz Soll bis Austritt) |
| Erwartet | Austritt erfassbar, Soll endet am Austrittstag; Konto deaktivierbar, Anmeldung danach abgelehnt, Daten bleiben. |
| Tatsächlich | Kein Feld Austritt, kein Ferienanspruch, keine Funktion Deaktivieren (nur Konto anlegen, Leitung zuweisen, Projekt anlegen, Pensum festlegen). |
| Auswirkung | Ausgetretene behalten Zugang; Soll läuft nach Austritt weiter → falscher Schlusssaldo. |
| Workaround | Pensum ab Austritt auf 0 setzen (Admin); Zugang durch Passwortwechsel nur mit Wissen des alten Passworts – kein echter Workaround. |
| Beleg | `ergebnisse/artefakte/20-funktionsumfang-buero-T-45007-nd-Ferienanspruch-erfassbar-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-45007-nd-Ferienanspruch-erfassbar-buero-edge/trace.zip`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-TF-BR-08-01-·-Konto-deaktivieren-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-TF-BR-08-01-·-Konto-deaktivieren-buero-edge/trace.zip` |
| Status | offen |

## FB-08 – Last: Anmeldungen schlagen mit HTTP 503 fehl, Speichern bei Spitzenlast p95 > 11 s

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | NFA-ZU-02 (Prio 1); Antwortzeit unter Spitzenlast über der 2-s-Grenze (das Abnahmekriterium von LE-01, die 60-min-Dauerlast, ist erfüllt) / RK-3 |
| Testfälle | TF-ZU-02-01 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | Lastprogramm C# (Ersatz JMeter) |
| Reproduktion | dotnet run --project TvZes.Werkzeuge -- last gleichzeitig (50 Konten melden sich gleichzeitig an und speichern je 10 Einträge gleichzeitig). |
| Testdaten | 50 Konten aus testdaten/lastkonten.json, Tag 13.12.2026, Notiz TVZES-LAST |
| Erwartet | Alle 50 angemeldet; 500 Einträge; p95 ≤ 2 s. |
| Tatsächlich | 2 Anmeldungen HTTP 503 «Datenbank momentan nicht verfügbar»; Anmeldung aller 29 s; 480/480 gesendete Einträge korrekt gespeichert (keine Verluste/Duplikate), aber Speichern Median 10,9 s, p95 11,2 s. |
| Auswirkung | Am Monatsende abgewiesene Anmeldungen und lange Wartezeiten. |
| Workaround | Erneut versuchen (Meldung fordert dazu auf). |
| Beleg | `ergebnisse/last-gleichzeitig.json` |
| Status | offen |

## FB-09 – Gleichzeitige Bearbeitung: spätere Sitzung überschreibt Änderung ohne Hinweis (Lost Update)

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / vor Einführung |
| Anforderung / Risiko | FA-VA-09 (Prio 2) / RK-3 |
| Testfälle | TF-VA-09-01 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. TP-01 in zwei Sitzungen (PC, Smartphone) anmelden, dieselbe Buchung laden. 2. PC speichert 18:00–19:30. 3. Smartphone speichert seinen alten Stand mit anderer Notiz. |
| Testdaten | Notiz TVZES-VA-09 |
| Erwartet | Konflikthinweis, keine stille Überschreibung. |
| Tatsächlich | Beide 204; Endstand 18:00–19:00 (PC-Änderung verloren). |
| Auswirkung | Unbemerkter Datenverlust. |
| Workaround | Nur auf einem Gerät gleichzeitig arbeiten. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-10 – Verbindungsabbruch zeigt «Failed to fetch» statt verständlicher Meldung

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / vor Einführung |
| Anforderung / Risiko | NFA-ZU-03, FA-VA-06 (Prio 1) / RK-3 |
| Testfälle | TF-ZU-03-01 (3 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | Büro · Microsoft Edge · 1920×1080; Homeoffice · Google Chrome · 1366×768; Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch) |
| Reproduktion | 1. Als Geräte-Konto anmelden, «Zeit erfassen» ausfüllen. 2. Netzwerk trennen (Flugmodus). 3. «Speichern». |
| Testdaten | Notiz TVZES-ZU-03-01 |
| Erwartet | Deutsche Meldung mit Ursache und Hinweis; Eingaben bleiben; kein Teil-/Doppeleintrag. |
| Tatsächlich | Meldung «Failed to fetch» (englischer Browsertext). Eingaben bleiben, kein Eintrag; nach Wiederverbindung genau 1 Eintrag (Integrität erfüllt, Meldung nicht). |
| Auswirkung | Unterwegs unverständlich, ob gespeichert wurde. |
| Workaround | Nach Wiederverbindung Liste prüfen. |
| Beleg | `ergebnisse/artefakte/10-zeiterfassung-geraete-T-04651-eichern-Verbindung-offline--buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-04651-eichern-Verbindung-offline--buero-edge/trace.zip`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-04651-eichern-Verbindung-offline--homeoffice-chrome/test-failed-1.png`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-04651-eichern-Verbindung-offline--homeoffice-chrome/trace.zip`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-04651-eichern-Verbindung-offline--unterwegs-iphone/test-failed-1.png`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-04651-eichern-Verbindung-offline--unterwegs-iphone/trace.zip` |
| Status | offen |

## FB-11 – Fehlermeldungen nennen das Feld nicht; Pause als Text liefert leere Fehlermeldung

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / vor Einführung |
| Anforderung / Risiko | FA-VA-01, FA-VA-04, FA-VA-06 (Prio 1) / RK-4 |
| Testfälle | TF-VA-01-01, TF-VA-04-01 (2 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | POST /api/entries ohne Beginn bzw. ohne Ende; mit pause = "abc". |
| Testdaten | TP-01, freier Werktag |
| Erwartet | Meldung nennt Feld (Beginn/Ende/Pause), Ursache und Korrekturhinweis. |
| Tatsächlich | Beginn/Ende fehlen: beide «Zeit bitte als HH:mm eingeben.» (Feld nicht genannt); Pause Text: HTTP 400 ohne Inhalt. Speichern wird korrekt verhindert. |
| Auswirkung | Bedienung erschwert (Beispiel Tab. 20 «mittel»). |
| Workaround | In der Oberfläche verhindert das Zahlenfeld Text. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-12 – Smartphone (360 px): Schaltflächen «Ändern»/«Löschen» ausserhalb des sichtbaren Bereichs

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / vor Einführung |
| Anforderung / Risiko | NFA-KO-02 (Prio 1) / – |
| Testfälle | TF-KO-02-01 (3 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | Büro · Microsoft Edge · 1920×1080; Homeoffice · Google Chrome · 1366×768; Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch) |
| Reproduktion | 1. Fensterbreite 360 px. 2. «Arbeitszeiten» öffnen. 3. Position der Zeilen-Schaltflächen prüfen. |
| Testdaten | Buchung TVZES-KO-02 |
| Erwartet | Alle Bedienelemente ohne horizontales Scrollen erreichbar. |
| Tatsächlich | Seite selbst 360 px, aber Tabelle scrollt intern: «Ändern» bei x 551–609 px, «Löschen» bei 614–676 px. |
| Auswirkung | Unterwegs nur mit seitlichem Wischen in der Tabelle bedienbar. |
| Workaround | Tabelle seitlich wischen oder Gerät quer halten. |
| Beleg | `ergebnisse/artefakte/10-zeiterfassung-geraete-T-b495a--ohne-horizontales-Scrollen-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-b495a--ohne-horizontales-Scrollen-buero-edge/trace.zip`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-b495a--ohne-horizontales-Scrollen-homeoffice-chrome/test-failed-1.png`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-b495a--ohne-horizontales-Scrollen-homeoffice-chrome/trace.zip`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-b495a--ohne-horizontales-Scrollen-unterwegs-iphone/test-failed-1.png`<br>`ergebnisse/artefakte/10-zeiterfassung-geraete-T-b495a--ohne-horizontales-Scrollen-unterwegs-iphone/trace.zip` |
| Status | offen |

## FB-13 – Gleichnamige Personen in HR-Auswahl und HR-Export nicht unterscheidbar

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **hoch** / vor Einführung |
| Anforderung / Risiko | FA-AR-10 (Prio 2), Q04 / RK-1 |
| Testfälle | TF-AR-10-01, TF-AR-10-02 (2 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | Büro · Microsoft Edge · 1920×1080; Homeoffice · Google Chrome · 1366×768; Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch) |
| Reproduktion | 1. Als TP-10 anmelden. 2. Auswahl «Person» öffnen. 3. Personalbüro → «Stundenliste als CSV». |
| Testdaten | Martina Müller (martina.mueller / martina.mueller2), Stefan Meier (stefan.meier / stefan.meier2) |
| Erwartet | Eindeutige Kennung (Login oder Personalnummer) in Auswahl und Export. |
| Tatsächlich | Je zwei identische Einträge «Martina Müller» und «Stefan Meier»; CSV enthält nur den Namen. Werte selbst stimmen mit der API überein (0 Abweichungen). |
| Auswirkung | Risiko, Stunden/Lohn der falschen Person zuzuordnen. |
| Workaround | Reihenfolge/ID abgleichen (fehleranfällig). |
| Beleg | `ergebnisse/artefakte/20-funktionsumfang-buero-T-46d1d-erte-entspricht-der-Anzeige-buero-edge/attachments/HR-Export-935657259d383159cfa43f42deb1b63a3d3d42bf.csv`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-46d1d-erte-entspricht-der-Anzeige-buero-edge/test-failed-2.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-46d1d-erte-entspricht-der-Anzeige-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-46d1d-erte-entspricht-der-Anzeige-buero-edge/trace.zip`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-b29b6-eidet-gleichnamige-Personen-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-b29b6-eidet-gleichnamige-Personen-buero-edge/trace.zip` |
| Status | offen |

## FB-14 – Sitzung läuft 12 h statt 30 min Inaktivität; Sperre erst nach 10 statt 5 Fehlversuchen

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / vor Einführung |
| Anforderung / Risiko | NFA-SI-02, NFA-SI-03 (Prio 2) / RK-2 |
| Testfälle | TF-SI-02-01, TF-SI-03-01 (2 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Anmelden, Set-Cookie prüfen. 2. TP-16: 5 falsche Passwörter, dann richtiges. |
| Testdaten | TP-16 eva.hartmann |
| Erwartet | Ablauf nach 30 min Inaktivität; Sperre nach 5 Fehlversuchen. |
| Tatsächlich | max-age=43200 (12 h, absolut); 6. Versuch erfolgreich (204), Sperre erst nach 10. |
| Auswirkung | Offene Sitzung an geteilten Geräten; mehr Rateversuche. |
| Workaround | Abmelden schulen. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-15 – Keine Warnung bei Verstössen gegen das Arbeitsgesetz (Ruhezeit, 45-h-Woche)

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / später |
| Anforderung / Risiko | FA-VA-08 (Prio 2) / – |
| Testfälle | TF-VA-08-01 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | TP-01 bucht Tag 1 bis 23:00 und Tag 2 ab 06:00. |
| Testdaten | Ruhezeit 7 h |
| Erwartet | Warnhinweis Ruhezeit < 11 h. |
| Tatsächlich | Beide gespeichert (204), keine Warnung. |
| Auswirkung | Verstösse bleiben unbemerkt. |
| Workaround | Manuelle Kontrolle HR. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-16 – Abwesenheit kann an einem Tag mit Arbeitsbuchung nicht bewilligt werden

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / später |
| Anforderung / Risiko | FA-AB-05 (Prio 2) / RK-1 |
| Testfälle | TF-AB-05-01 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | TP-01 bucht 08:00–12:00 und beantragt am selben Tag Ferien; HR bewilligt. |
| Testdaten | freier Werktag |
| Erwartet | Arbeit und Abwesenheit werden zusammengezählt. |
| Tatsächlich | 400 «Im Zeitraum bestehen Arbeitsbuchungen …». |
| Auswirkung | Halbtagsabwesenheit mit Arbeit nicht abbildbar (vgl. FB-05). |
| Workaround | Gleitzeitabbau/keine Abwesenheit erfassen. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |

## FB-17 – Fehlende Funktionen Prio 2: Ferienguthaben, Wochenübersicht, Export Projektauswertung

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / später |
| Anforderung / Risiko | FA-AB-06, FA-ZE-07, FA-PA-04 (Prio 2) / – |
| Testfälle | TF-AB-06-01, TF-ZE-07-01, TF-PA-04-01 (3 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | Büro · Microsoft Edge · 1920×1080; Homeoffice · Google Chrome · 1366×768; Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch) |
| Reproduktion | Ansichten Übersicht, Arbeitszeiten, Abwesenheiten, Monatsauswertung, Projektstunden durchsehen. |
| Testdaten | TP-01, Gerätekonto, TP-08 |
| Erwartet | Ferienguthaben (Anspruch/bezogen/Rest), Wochenansicht, CSV/Excel-Export der Projektauswertung. |
| Tatsächlich | Nicht vorhanden (nur Tagesauswertung je Monat; Projektstunden ohne Export). |
| Auswirkung | Zusatzaufwand HR/PL. |
| Workaround | Monats-CSV der Person, Projektzahlen manuell übertragen. |
| Beleg | `ergebnisse/artefakte/20-funktionsumfang-buero-T-25a77-pruch-bezogen-Rest-sichtbar-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-25a77-pruch-bezogen-Rest-sichtbar-buero-edge/trace.zip`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-83818-estotal-Tagessoll-Differenz-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-83818-estotal-Tagessoll-Differenz-buero-edge/trace.zip`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-1aec0-rojektauswertung-CSV-Excel--buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-1aec0-rojektauswertung-CSV-Excel--buero-edge/trace.zip` |
| Status | offen |

## FB-18 – Softwareversion in der Anwendung nicht ablesbar

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **gering** / später |
| Anforderung / Risiko | NFA-WA-01 (Prio 2) / RK-4 |
| Testfälle | TF-WA-01-01 (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | Büro · Microsoft Edge · 1920×1080; Homeoffice · Google Chrome · 1366×768; Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch) |
| Reproduktion | Anmeldeseite und Anwendung nach Versionsangabe durchsuchen. |
| Testdaten | – |
| Erwartet | Version und Build-Datum sichtbar. |
| Tatsächlich | Keine Angabe; Version 1.1.0 nur aus dem Hersteller-Pflichtenheft bekannt (Protokoll nutzt Last-Modified und Hash der Dateien). |
| Auswirkung | Protokolle nicht eindeutig einer Version zuordenbar. |
| Workaround | Hash der Frontenddateien protokollieren (umgesetzt). |
| Beleg | `ergebnisse/artefakte/20-funktionsumfang-buero-T-88b8e-n-in-der-Anwendung-ablesbar-buero-edge/test-failed-1.png`<br>`ergebnisse/artefakte/20-funktionsumfang-buero-T-88b8e-n-in-der-Anwendung-ablesbar-buero-edge/trace.zip` |
| Status | offen |

## FB-19 – Projektleitung sieht nicht, wer aus dem Projekt abwesend ist (Matrix F7 «nur abwesend»)

| Feld | Inhalt |
|---|---|
| Schweregrad / Priorität | **mittel** / vor Einführung |
| Anforderung / Risiko | FA-BR-02 F7 (Prio 1, Z3) / RK-2 |
| Testfälle | TF-BR-02-07-R-PL (1 Durchführungen nicht bestanden) |
| Softwareversion | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Umgebung | API (HTTP, ohne Browser) |
| Reproduktion | 1. Als TP-06 (samira.frei, PL Kundenportal) anmelden. 2. GET /api/state?person=<Projektmitarbeiter> bzw. Projektstunden öffnen. |
| Testdaten | Ferien einer Person mit Buchungen auf Kundenportal |
| Erwartet | PL sieht für Personen der eigenen Projekte den Status «abwesend» (ohne Grund). |
| Tatsächlich | state?person → 403; Projektbericht enthält keine Abwesenheitsangaben. |
| Auswirkung | Einsatzplanung ohne Abwesenheitsinformation; kein Datenschutzproblem (restriktiver als gefordert). |
| Workaround | Abwesenheiten bei HR erfragen. |
| Beleg | Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht |
| Status | offen |
