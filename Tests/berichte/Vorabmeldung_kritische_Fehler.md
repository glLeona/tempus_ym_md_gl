# Vorabmeldung kritischer Abweichungen – Tempus 1.1.0

**An:** Auftraggeber (Geschäftsleitung) und Entwicklungsteam Tempus
**Von:** Testteam TV-ZES (DM / MY / LG)
**Testumgebung:** https://g06.ina3c.gbssg.ch · Frontend-Prüfsumme fe03e9264b4702ee · Stand 26.11.2026
**Gefunden im Testlauf:** 19.12.2026 (Lauf 1 und Lauf 2), am 20.12.2026 mit der C#-Testsuite und im Nachtest-Probelauf bestätigt
**Status:** Entwurf, Versand durch das Team

> Diese Meldung geht vor dem Abschlussbericht hinaus, weil beide Fehler nach PH Tab. 20 «kritisch» sind und eine
> Einführung allein schon verhindern (Freigabekriterium PH Tab. 21: keine offenen kritischen Fehler).
> Die vollständigen Berichte stehen in `berichte/Fehlerberichte.md`.

## FB-01 · Feiertage werden nicht berücksichtigt (RK-1, Abrechnung)

| | |
|---|---|
| Anforderung | FA-AB-03, FA-AB-04 (Prio 1) |
| Reproduktion | Als TP-01 (Vollzeit) Ferien 21.–27.12.2026 beantragen, als HR (TP-10) bewilligen, Monatsauswertung Dezember öffnen. |
| Erwartet | 25.12. Soll 0; Ferien = 4 Tage, Gutschrift 1920 min; Wochensoll 21.–25.12. = 32 h |
| Tatsächlich | 25.12. Soll 480 min; Gutschrift 2400 min (5 Tage); Wochensoll 40 h. Kein Feiertagskalender vorhanden. |
| Folge | Falsches Soll und falscher Gleitzeitsaldo für **alle** Mitarbeitenden in jedem Monat mit Feiertag; zu viele Ferientage abgebucht. |
| Testfälle | TF-AB-03-01, TF-AB-04-01 |

## FB-02 · Rolle Administration sieht Personal-, Abrechnungs- und Gesundheitsdaten (RK-2, Berechtigungen)

| | |
|---|---|
| Anforderung | FA-BR-02, FA-BR-05 (Prio 1) |
| Reproduktion | Als TP-11 (Administration) anmelden, Personenauswahl bzw. `GET /api/state?person=2`, `GET /api/hr/hours` aufrufen; Pensum einer anderen Person setzen. |
| Erwartet | Administration verwaltet nur Konten, Rollen und Projekte; kein Zugriff auf Arbeitszeiten, Saldi, Abwesenheitsgründe, Pensum anderer. |
| Tatsächlich | Alle Zugriffe erlaubt; Abwesenheitsart «Krankheit» anderer Personen sichtbar; Pensum änderbar. |
| Folge | Unberechtigter Zugriff auf Personal- und Gesundheitsdaten (Datenschutz, DSG). |
| Testfälle | TF-BR-02-03-R-AD, -05, -06, -07, -08, -09, -10 (je R-AD) |

## Bitte an das Entwicklungsteam

1. Korrektur mit eindeutiger Versionsangabe liefern (die Version ist in der Anwendung nicht ablesbar, FB-18).
2. Wir testen sofort nach: `dotnet run --project TvZes.Werkzeuge -- nachtest FB-01 FB-02 --version="<gelieferte Version>"`, danach Regressionstest.
3. Rückfrage zu FB-01: Welcher Feiertagskalender gilt (Annahme A-05: gesetzliche Feiertage Kanton St.Gallen)?
