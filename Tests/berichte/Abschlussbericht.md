# Abschlussbericht TV-ZES: Test des Zeiterfassungssystems Tempus

| | |
|---|---|
| Projekt | TV-ZES, Testvorhaben Zeiterfassungssystem LME AG (M306/M450) |
| Team | Davina Melzer (DM), Merve Yigit (MY), Leona Glanzmann (LG) |
| Testbasis | Pflichtenheft TV-ZES-P2-PH v1.2 (71 FA/NFA, davon 47 Prio 1), Projektauftrag v1.0, Testkonzept v0.3 |
| Testobjekt | Tempus 1.1.0 (Frontend-Stand 26.11.2026, tempus.js-Hash `fe03e9264b4702ee`), Testumgebung `https://g06.ina3c.gbssg.ch` |
| Testzeitraum | 20.12.2026 mit der C#-Testsuite: Funktionstests 22:40 (Grundlage dieses Berichts; Vorlauf 17:05 mit Testfall für Testfall demselben Ergebnis), Last gleichzeitig und Auswertung 17:10, Nachtest-Probelauf 17:11, Dauerlast 18:27–19:28 (Wiederholung, der erste Versuch ab 17:12 ist wegen WLAN-Ausfalls am Testrechner ungültig), manuelle Testfälle TF-ZU-04-01 und TF-SI-09-01 22:25. Vorläufe am 19.12.2026 mit der früheren JavaScript-Fassung der Testsuite |
| Stand | Entwurf zur Durchsicht durch das Team, vor der Abgabe am 20.12.2026 |

## 1 Empfehlung auf einen Blick

> **Keine Freigabe** (PH Tab. 21).
>
> Mehrere Prio-1-Anforderungen zu Abrechnung (Z2) und Berechtigungen (Z3) sind nicht erfüllt. Zwei Fehler sind
> «kritisch»: Feiertage werden nicht berücksichtigt (FB-01), und die Rolle Administration greift auf Personal- und
> Gesundheitsdaten zu (FB-02). Ausserdem sind drei Prio-1-Testfälle noch nicht durchgeführt (NFA-IF-01, NFA-RE-02, echte
> Smartphones). Schon eine dieser Bedingungen schliesst die Freigabe aus.

Der Berechnungskern ist dagegen belastbar. Soll bei Teilzeit, Pensumwechsel, Eintritt, Gleitzeitsaldo über drei Monate,
minutengenaue Summen, Monatsabschluss und Lohnblatt stimmen alle auf die Minute mit unserer unabhängigen
Referenzrechnung überein. Unter Last gingen keine Daten verloren. Die Abweichungen liegen fast alle bei Funktionen, die
Tempus laut Hersteller-Pflichtenheft bewusst nicht anbietet (kein Feiertagskalender F08, keine Projektzuweisung F16,
Sitzung 12 h Q01). Unser Pflichtenheft fordert sie aber.

## 2 Ergebnisse nach Testbereich

| Bereich | Durchführungen | bestanden | nicht bestanden | nicht anwendbar¹ | Kernaussage |
|---|---|---|---|---|---|
| TB-1 Abrechnung, Abwesenheiten, Lohn, Projektsummen | 25 | 13 | 12 | 0 | Berechnungen korrekt. Feiertage, Abwesenheitstypen, HR-Korrektur und Austritt fehlen. |
| TB-2 Berechtigungen, Datenschutz | 84 | 69 | 15 | 0 | MA, PL und EL wie gefordert. Admin hat zu viele Rechte, HR zu wenige. |
| TB-3 Zeiterfassung, drei Umgebungen | 31 | 18 | 13 | 0 | Erfassen, Ändern und Löschen in Edge, Chrome und Smartphone-Emulation in Ordnung. Meldungen, 360 px und Projektzuweisung mangelhaft. |
| TB-4 Last und Integrität | 3 | 1 | 2 | 0 | Keine Datenverluste, Dauerlast 60 min stabil (Fehlerquote 0,12 %), aber Anmeldung p95 4,7 s. Spitzenlast: HTTP 503 und p95 3,1 s. |
| **Total** | **143** | **101** | **42** | **0** | 0 blockiert, 0 nicht ausgeführt |

¹ Die C#-Testsuite legt Durchführungen nur für die Umgebungen an, in denen ein Testfall vorgesehen ist (z. B. Funktionsumfang nur in Edge, Verbindungsverlust nur unterwegs). Deshalb gibt es keine «nicht anwendbar»-Zeilen mehr (Lauf 19.12.: 20). Zuordnung: TB-1 = AR, AB, LO, ZE-06 · TB-2 = BR, SI, PA, RE · TB-3 = übrige ZE, VA, KO, ZU-03, WA, Smoke-Test.

Das vollständige Protokoll je Durchführung (Version, Umgebung, Soll, Ist, Status, Beleg) steht in
`ergebnisse/Testprotokoll.md|.csv` und `ergebnisse/TV-ZES_Testfaelle_und_Protokoll.xlsx`. Die Belege (Screenshots,
Exportdatei) liegen in `ergebnisse/artefakte`, der Bericht von `dotnet test` in `ergebnisse/testlauf.trx`.

Der C#-Lauf vom 20.12.2026 hat die beiden Läufe vom 19.12.2026 (JavaScript-Fassung) Testfall für Testfall bestätigt: Dieselben 40 Funktionstestfälle sind nicht bestanden, alle übrigen bestanden. Die Ergebnisse sind damit reproduzierbar und hängen nicht von der Programmiersprache der Testsuite ab.

## 3 Abdeckung der Anforderungen

| Prio | Anforderungen | erfüllt | nicht erfüllt | nicht getestet / nicht ausgeführt |
|---|---|---|---|---|
| 1 | 47 | 28 | 17 | 2 (NFA-IF-01, NFA-RE-02) |
| 2 | 19 | 5 | 12 | 2 (NFA-IF-02, NFA-KO-03) |
| 3 | 5 | 0 | 0 | 5 (Nicht-Ziel NZ-2) |

**Nicht erfüllte Prio-1-Anforderungen**

| Anforderung | Ziel | Fehler | Kurzbeschreibung |
|---|---|---|---|
| FA-AB-03, FA-AB-04 | Z2 | FB-01 kritisch | 25.12. hat 8 h Soll und wird als Ferientag angerechnet |
| FA-BR-02, FA-BR-05 | Z3 | FB-02 kritisch | Admin sieht Arbeitszeiten, Saldi, Krankheit; setzt Pensum, schliesst Monate ab |
| FA-BR-02 (F4, F9), FA-ZE-06 | Z2/Z3 | FB-03 hoch | HR kann fremde Buchungen nicht korrigieren und das Pensum nicht ändern |
| FA-ZE-06 | Z2 | FB-04 hoch | Änderungsprotokoll ohne alten Wert und ohne Begründung |
| FA-AB-01 | Z2 | FB-05 hoch | Unfall, Militär/ZS, übrige bezahlte Abwesenheit, Halbtage fehlen |
| FA-AB-07 | Z2 | FB-20 hoch | HR kann keine Abwesenheiten für andere erfassen |
| FA-ZE-03 | Z1 | FB-06 hoch | Alle Projekte für alle buchbar |
| FA-BR-07, FA-BR-08 | Z3 | FB-07 hoch | Kein Austritt, kein Ferienanspruch, keine Kontodeaktivierung |
| FA-BR-02 (F7 PL) | Z3 | FB-19 mittel | PL sieht nicht, wer abwesend ist |
| NFA-ZU-02 | Z6 | FB-08 hoch | Gleichzeitige Anmeldung: 3 × HTTP 503; Speichern unter Spitzenlast p95 3,1 s (19.12.: 2 × HTTP 503, p95 11,2 s) |
| NFA-LE-01 | Z6 | FB-08 hoch | Dauerlast: Anmeldung p95 4,7 s statt ≤ 2 s (Übersicht 1,6 s und Speichern 1,0 s erfüllt) |
| NFA-ZU-03, FA-VA-06 | Z1 | FB-10 mittel | Verbindungsabbruch: Meldung «Failed to fetch» |
| FA-VA-01, FA-VA-04, FA-VA-06 | Z1 | FB-11 mittel | Meldungen nennen das Feld nicht; Pause als Text ergibt leere Meldung |
| NFA-KO-02 | Z1 | FB-12 mittel | 360 px: «Ändern»/«Löschen» nur mit seitlichem Scrollen erreichbar |

**Nicht getestete Prio-1-Anforderungen:** NFA-IF-01 (Erfassung ≤ 1 min, braucht Testpersonen) und NFA-RE-02 (Aufbewahrung
5 Jahre, braucht Betreiberangaben). Beide sind als wiederholbare manuelle Testfälle vorbereitet
(`berichte/Manuelle_Testfaelle.md`). Von den Prio-2-Anforderungen ist NFA-ZU-04 manuell geprüft und nicht erfüllt (FB-21, TF-ZU-04-01).

## 4 Bewertung und Empfehlung je Risiko

### RK-1 Falsche Soll-, Ist- oder Saldowerte (RZ 9) → **nicht freigeben**

*Geprüft:* alle 52 Personen (50 + 2 Testkonten) × Okt–Dez gegen das unabhängige Orakel (Wochenplan, Abwesenheiten, Buchungen), Teilzeit 50 %
und 60 %, Pensumwechsel am 16.11., Eintritt am 16.11., Anfangssaldo, 20 Buchungen mit ungeraden Minuten, Korrektur
mit Nachführung von Projektsumme und Saldo, Monatsabschluss mit Sperre und Wiederöffnen, Lohnblatt (Abnahmebeispiel CHF
225.00) und ungültige Beträge.

*Ergebnis:* Der Berechnungskern ist fehlerfrei (0 Minuten Abweichung). Falsche Werte entstehen jedoch fachlich: Feiertage
haben Soll (FB-01), Ferien werden über Feiertage angerechnet, Austritte lassen sich nicht abbilden (FB-07), Unfall- und
Militärabsenzen fehlen (FB-05), und Krankmeldungen kann HR nicht stellvertretend erfassen (FB-20). Gleichnamige Personen
sind im HR-Export nicht unterscheidbar (FB-13), es droht also eine Lohnzuordnung zur falschen Person.

*Empfehlung:* Feiertagskalender (mindestens Kanton SG) und Austrittsdatum **vor** der Einführung nachrüsten, danach
TB-1 als Regressionstest wiederholen (`dotnet test TvZes.Tests --filter "FullyQualifiedName~Tb1Abrechnung"`, unter 1 min). Bis dahin keine Abrechnung über Tempus.

### RK-2 Unberechtigter Zugriff, Gesundheitsdaten (RZ 6) → **nicht freigeben**

*Geprüft:* alle 60 Zellen der Matrix (12 Funktionen × 5 Rollen) positiv und negativ über die Schnittstelle, URL- und
ID-Manipulation, Sichtbarkeit von «Krankheit», Sitzungscookie (HttpOnly, Secure, SameSite=Strict),
Sicherheitskopfzeilen, CSRF-Schutz (X-Tempus, Origin), HTTPS, Anmeldesperre, Passwortwechsel, Zurück-Taste nach dem
Abmelden, keine Standortdaten.

*Ergebnis:* Für Mitarbeitende, Projektleitung und Entwicklungsleitung sind die Rechte korrekt umgesetzt. Manipulierte
IDs werden abgewiesen, und Krankheit bleibt vor MA/PL/EL verborgen. Die Rolle Administration verletzt die Rollentrennung
aber in 7 Matrixzellen (FB-02, kritisch). HR fehlen dagegen Rechte, die die Rolle braucht (FB-03). Die Sitzung läuft 12 h
statt 30 min Inaktivität, und gesperrt wird erst nach 10 statt 5 Fehlversuchen (FB-14).

*Empfehlung:* Admin-Rechte auf Konten/Rollen/Projekte beschränken und HR-Rechte ergänzen, danach TB-2 wiederholen
(`dotnet test TvZes.Tests --filter "DisplayName~TF-BR|DisplayName~TF-SI"`). Vor dem Produktivbetrieb einen separaten Penetrationstest durchführen (NZ-1).

### RK-3 Langsame Antworten oder Datenverlust bei Monatsend-Last (RZ 6) → **Freigabe mit Auflagen** (für diesen Bereich)

*Geprüft (C#-Lastprogramm statt JMeter):* 50 Benutzer melden sich gleichzeitig an und speichern je 10 Einträge gleichzeitig.
Dazu ein Wettlauf mit 10 überlappenden Buchungen derselben Person, Auswertungen (HR-Stundenliste, Projektbericht) mit 5
parallelen Abfragen × 5 Runden und eine Dauerlast von 60 min mit 50 Benutzern (Anmelden, Übersicht, Buchen, Löschen,
Denkzeit 5–15 s).

*Ergebnis:*

| Messung | Ergebnis | Soll | Bewertung |
|---|---|---|---|
| Datenintegrität 50 × 10 gleichzeitig | 470/470 gesendete Einträge korrekt, 0 falsch, 0 Duplikate | 500 vollständig | **nicht erfüllt**: 3 Konten wegen HTTP 503 nicht angemeldet |
| Wettlauf 10 überlappende Buchungen | 1 gespeichert, 9 abgewiesen | ≤ 1 | erfüllt |
| Speichern unter Spitzenlast | Median 1,8 s, p95 3,1 s | p95 ≤ 2 s | nicht erfüllt |
| Auswertungen (5 parallel) | HR-Stundenliste max 2,2 s · Projektbericht max 2,1 s (je 25 Abfragen, 0 Fehler) | ≤ 5 s | erfüllt |
| Dauerlast 60 min | 60,2 min, 50 Benutzer, 47 625 Anfragen, 59 Fehler (0,12 %), p95 gesamt 1,34 s (Anmeldung 4,68 s · Übersicht 1,63 s · Buchen 0,98 s · Löschen 0,96 s), max 80,2 s | p95 je Aktion ≤ 2 s, Fehler < 1 % | **nicht erfüllt** (Anmeldung p95 4,68 s); Stabilität NFA-ZU-01 erfüllt² |

² Wiederholung. Der erste Versuch (17:12–18:12) ist ungültig: Der Testrechner hatte zwischen 18:03 und 18:08 kein WLAN, alle Anfragen scheiterten schon im Client («An error occurred while sending the request»), Fehlerquote 3,96 %. Auch im gültigen Lauf fallen die 59 Fehler gebündelt in drei kurze Zeitfenster (18:37, 19:03–19:04, 19:07–19:08); die aufgezeichneten Beispiele sind alle Verbindungsfehler auf der Seite des Testrechners (vermutlich WLAN), keine Fehlerantworten des Servers. NFA-LE-01 verlangt p95 ≤ 2 s je Aktion (Anmelden, Übersicht laden, Eintrag speichern); die Anmeldung liegt mit p95 4,68 s darüber.

*Empfehlung:* Unter realistischer Dauerlast (Denkzeit) ist Tempus stabil (NFA-ZU-01 erfüllt), Übersicht und Speichern sind schnell genug. Die Anmeldung braucht aber auch ohne Spitze p95 4,7 s (NFA-LE-01 nicht erfüllt, FB-08). Die gleichzeitige Spitze (500 Schreibvorgänge innert 1 s) ist schärfer als der reale Monatsabschluss. Die
SQLite-Datenbank serialisiert Schreibzugriffe, und die PBKDF2-Anmeldung ist bewusst rechenintensiv. Auflagen: (1) Die
Meldung «Datenbank momentan nicht verfügbar» darf im Betrieb nicht auftreten; dazu sind Wartezeit/Retry im Server
anzupassen. (2) Anmeldung beschleunigen, z. B. PBKDF2-Aufwand prüfen oder parallele Anmeldungen begrenzen. (3) Messung auf der Produktivhardware wiederholen (`dotnet run --project TvZes.Werkzeuge -- last gleichzeitig`, `dotnet run --project TvZes.Werkzeuge -- last dauer`).

### RK-4 Unklare Anforderungen (RZ 6) → **Klärung mit dem Auftraggeber vor dem nächsten Testzyklus**

* **F-1 (Sollzeit):** Annahme A-04 (42 h/Woche, 8 h 24 min/Tag) ist durch das Tempus-Pflichtenheft F07 überholt. Tempus
  rechnet mit dem hinterlegten Wochenplan (40 h = 100 %). Alle Referenzwerte (`testdaten/referenzwerte.json`) beruhen
  auf dem Wochenplan. **Das Personalbüro muss das bestätigen**, sonst sind alle Sollwerte neu zu rechnen.
* **F-3 (Feiertage):** Annahme A-05 (gesetzliche Feiertage Kanton SG, keine halben Tage) ist bisher nicht bestätigt.
* Viele Abweichungen sind dokumentierte Produktentscheide des Herstellers (F08, F16, Q01). Der Auftraggeber muss
  entscheiden, ob unser Pflichtenheft gilt (dann sind es Fehler) oder ob er die Anforderungen zurücknimmt (dann
  Change Request im Pflichtenheft). Erst danach lässt sich die Freigabe neu beurteilen.
* Die Softwareversion ist in der Anwendung nicht ablesbar (FB-18). Wir haben die Version deshalb über Datei-Hash und
  Last-Modified protokolliert.

### RK-5 Erfassung im Homeoffice oder unterwegs scheitert (RZ 4) → **Freigabe mit Auflagen** (für diesen Bereich)

*Geprüft:* Erfassen, Ändern, Löschen und Neuladen in Edge (Büro), Chrome (Homeoffice) und Smartphone-Emulation
(unterwegs), Verbindungsabbruch beim Speichern, verlorene Antwort nach dem Speichern, Darstellung bei 360 px, keine
Standortdaten, Zurück-Taste nach dem Abmelden.

*Ergebnis:* Die Grundfunktionen arbeiten in allen drei Umgebungen, Buchungen bleiben nach dem Neuladen erhalten. Bei einem
Verbindungsabbruch bleiben die Eingaben stehen und es entstehen keine Duplikate, die Meldung lautet aber nur «Failed to
fetch» (FB-10). Bei 360 px liegen «Ändern» und «Löschen» ausserhalb des sichtbaren Bereichs (FB-12). Alle Personen können
auf alle Projekte buchen (FB-06), was zu falschen Projektsummen führen kann. Endet die Sitzung, während ein Eintrag offen ist,
springt Tempus beim Speichern ohne Hinweis zur Anmeldung und die Eingaben sind verloren (FB-21, manuell geprüft).

*Empfehlung:* FB-06, FB-10, FB-12 und FB-21 vor der Einführung beheben, danach die Oberflächentests wiederholen
(`dotnet test TvZes.Tests --filter "FullyQualifiedName~.Ui."`, ca. 3 min). Echte Smartphones manuell prüfen (TF-KO-01-02).

### RK-6 Fehleingaben unverständlich gemeldet oder Daten überschrieben (RZ 4) → **Freigabe mit Auflagen** (für diesen Bereich)

*Geprüft:* Pflichtfelder, Grenzwerte für Beginn, Ende und Pause, ungültige Datums- und Zeitformate, Überschneidungen,
Zukunft und Datum vor Eintritt, eine Serie von 12 Fehleingaben mit Datenvergleich vorher/nachher, Ruhezeit, gleichzeitige
Bearbeitung in zwei Sitzungen, Fehlermeldung im Formular.

*Ergebnis:* Alle ungültigen Eingaben werden abgelehnt, die gespeicherten Daten bleiben unverändert (TF-VA-07-01). Die
Meldungen nennen aber das Feld nicht, und «Pause» als Text ergibt eine leere Meldung (FB-11). Eine spätere Sitzung
überschreibt eine Änderung ohne Hinweis (FB-09). Eine Warnung bei Ruhezeit unter 11 h fehlt (FB-15).

*Empfehlung:* FB-09 und FB-11 vor der Einführung beheben, danach TB-3 wiederholen
(`dotnet test TvZes.Tests --filter "FullyQualifiedName~Tb3Zeiterfassung"`, ca. 1 min).

## 5 Offene Fehler nach Schweregrad

| Schweregrad | Anzahl | Fehler |
|---|---|---|
| kritisch | 2 | FB-01, FB-02 |
| hoch | 8 | FB-03, FB-04, FB-05, FB-06, FB-07, FB-08, FB-13, FB-20 |
| mittel | 10 | FB-09, FB-10, FB-11, FB-12, FB-14, FB-15, FB-16, FB-17, FB-19, FB-21 |
| gering | 1 | FB-18 |

Die vollständigen Berichte mit Reproduktion, Testdaten, Soll/Ist, Umgebung und Beleg stehen in
`berichte/Fehlerberichte.md`.

## 6 Nicht getestete Bereiche und Restrisiken

| Bereich | Grund | Restrisiko / nächster Schritt |
|---|---|---|
| Echte Smartphones (iOS/Safari, Android/Chrome) | Windows-Sicherheit blockiert Playwright-WebKit/-Firefox; geprüft mit Chrome-Emulation iPhone 13 | Darstellungsfehler in Safari möglich → TF-KO-01-02 manuell |
| Firefox-Stichprobe (NFA-KO-03) | wie oben | `$env:TVZES_FIREFOX=1; dotnet test TvZes.Tests --filter "DisplayName~stichprobe-firefox"` auf anderem Rechner |
| VPN im Homeoffice | kein VPN in der Testumgebung | Latenz-/Proxyeffekte ungeprüft |
| Bedienbarkeit (NFA-IF-01/02) | braucht Testpersonen | manuelle Testfälle vorbereitet |
| Aufbewahrung 5 Jahre (NFA-RE-02) | braucht Betreiberangaben | Interview/Dokumentenprüfung |
| Zeitumstellung (28.03.2027) | Tempus lehnt Buchungen in der Zukunft ab; über Mitternacht manuell geprüft (TF-SI-09-01): 22:00–02:00 abgelehnt, nur aufgeteilt buchbar (F05) | Arbeitsmodell der Nachtschicht klären, Zeitumstellung nach dem 28.03.2027 prüfen |
| Penetrationstest, SQL-Injection | Nicht-Ziel NZ-1 | separater Auftrag vor Produktivbetrieb |
| Prio-3-Anforderungen | Nicht-Ziel NZ-2 | – |
| Testumgebung ≠ Produktion | gleiche Software, Hardware unbekannt | Lastwerte auf Produktivhardware wiederholen |

## 7 Abweichungen vom Testkonzept

1. **Werkzeug Lasttest:** Statt JMeter setzt ein C#-Programm (`TvZes.Werkzeuge/Lasttest.cs`) das Lastprofil aus TK 4.3 um
   (gleiche Benutzerzahl, Dauer, Kennzahlen p95 und Fehlerquote). So sind alle Tests in C# geschrieben und laufen ohne zusätzliche Java-Installation.
   Die Ergebnisse liegen als JSON/MD vor.
2. **Automatisierungsgrad:** Das TK sieht vor allem manuelle Systemtests vor. Wir haben die wiederholbaren Prio-1-Fälle
   automatisiert (C# mit xUnit und Playwright für .NET). Damit kann jeder Testfall als Regressionstest erneut laufen, und jede Durchführung
   protokolliert Soll und Ist. Was nicht automatisierbar ist, steht als manueller Testfall bereit; TF-ZU-04-01 und TF-SI-09-01 sind am 20.12.2026 manuell durchgeführt.
3. **Smartphone:** Statt WebKit läuft die Smartphone-Emulation von Chrome (siehe Kapitel 6).
4. **Nicht löschbare Testdaten:** Tempus kennt kein Löschen von Personen und Projekten. Die Konten `tvzes.eintritt` und
   `tvzes.lohn` sowie das Projekt «TV-ZES Testprojekt P4» bleiben deshalb in der Testumgebung. Die HR-Stundenliste zeigt
   dadurch 51 bzw. 52 statt 50 Personen.
5. **Testkonten:** TP-05 (deaktiviert/Austritt) lässt sich in Tempus nicht herstellen (FB-07). Für R-AD (TP-11) und R-EL
   (TP-08) gibt es nur je ein Konto, Annahme TK-A3 ist für diese Rollen nicht erfüllt; fremde Daten werden mit Konten
   anderer Rollen geprüft. Projekte lassen sich nicht deaktivieren, P3 ist aktiv.
6. **Testmonate:** Oktober bis Dezember 2026 statt September bis November, weil die Buchungen der Testumgebung am
   1.10.2026 beginnen.
7. **Referenzwerte und Zurücksetzen:** Die Referenzwerte stehen in `testdaten/referenzwerte.json` und werden zusätzlich
   mit einem unabhängigen Rechenorakel geprüft (statt Excel); die Bestätigung durch das Personalbüro ist offen. Statt einer
   Datenbanksicherung (TK-A4) entfernt das Aufräumskript vor und nach jedem Lauf alle Testdaten und stellt den
   Ausgangsstand aus `testdaten/ausgangsstand.json` wieder her.
8. **Fehlerverwaltung:** Fehlerberichte in `berichte/fehler.json` / `Fehlerberichte.md` (FB-01 bis FB-21) statt Jira.
9. **Testzyklus 2:** Der geplante Zyklus (Nachtest nach Korrekturlieferung bis 15.12.2026) hat nicht stattgefunden, weil
   keine Korrektur geliefert wurde. Er folgt nach der Korrekturlieferung (Kapitel 9); der Nachtest-Ablauf ist mit einem
   Probelauf erprobt.

## 8 Vorkommnis während der Durchführung

Am 19.12.2026 um 20:04 hat eine erste Version unseres Aufräumskripts die Projektleitung von «Interne Weiterbildung»
irrtümlich auf Mara Vogel gesetzt. Grund waren fest einprogrammierte Zuordnungen aus der lokalen Demo-Datenbank. Wir haben
die Leitung sofort auf Rafael Costa zurückgestellt. Weil Tempus im Protokoll nur den neuen Wert festhält (vgl. FB-04),
lässt sich der ursprüngliche Wert nicht belegen. Rafael Costa ist die plausibelste Annahme, denn er ist die zusätzliche
Projektleitung im Server-Ausgangsstand. **Der Wert ist mit der Lehrperson zu bestätigen.** Das Skript liest den
Ausgangsstand inzwischen aus `testdaten/ausgangsstand.json`. Andere Daten waren nicht betroffen: Alle eigenen Testdaten
tragen die Bemerkung `TVZES…` und werden vor und nach jedem Lauf entfernt.

## 9 Nächste Schritte

1. Auftraggeber: Entscheid zu F-1, F-3 und den Herstellerabweichungen (Kapitel 4, RK-4), Projektleitung P3 bestätigen.
2. Team: manuelle Testfälle (Bedienbarkeit, echte Smartphones, Aufbewahrung) im 2. Zyklus bis 08.01.2027 durchführen.
3. Entwicklungsteam: FB-01 und FB-02 «sofort», die übrigen «hoch» vor der Einführung beheben. Für die beiden kritischen
   Fehler liegt eine Vorabmeldung bereit (`berichte/Vorabmeldung_kritische_Fehler.md`); sie ist vom Team zu versenden.
4. Nach jeder Korrektur: zuerst `dotnet run --project TvZes.Werkzeuge -- nachtest FB-xx` für die betroffenen Fehlerberichte, danach `dotnet test TvZes.Tests`,
   `dotnet run --project TvZes.Werkzeuge -- last gleichzeitig` und `dotnet run --project TvZes.Werkzeuge -- protokoll` als Regressionstest. Ein Probelauf des Nachtests vom 20.12.2026
   (ohne gelieferte Korrektur) bestätigt FB-01 und FB-19 als weiterhin offen (`ergebnisse/nachtest/`).
