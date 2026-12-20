# Nachtest FB-01, FB-19

| Angabe | Wert |
|---|---|
| Zeitpunkt | 20.12.2026, 17:11:24 |
| Version laut Lieferung | 1.1.0 (Probelauf ohne Korrektur) |
| Version laut Umgebung | 1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01) |
| Prüfsumme tempus.js | fe03e9264b4702ee (Hauptlauf: fe03e9264b4702ee) |
| Server | https://g06.ina3c.gbssg.ch |

| Fehlerbericht | Schweregrad | Testfall | Ergebnis je Gerät | Urteil |
|---|---|---|---|---|
| FB-01 | kritisch | TF-AB-03-01 | api: nicht bestanden | **weiterhin offen** |
|  |  | TF-AB-04-01 | api: nicht bestanden |  |
| FB-19 | mittel | TF-BR-02-07-R-PL | api: nicht bestanden | **weiterhin offen** |

Nach einem Nachtest mit «behoben» zusätzlich den vollständigen Regressionstest ausführen:
`dotnet test TvZes.Tests`, `dotnet run --project TvZes.Werkzeuge -- last gleichzeitig`, `dotnet run --project TvZes.Werkzeuge -- protokoll`. Erst dann den Fehlerbericht in `berichte/fehler.json` schliessen.
