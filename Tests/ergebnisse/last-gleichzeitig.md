# Lasttest Phase «gleichzeitig» (2026-12-20T16:10:23.9009644+00:00)

| Kriterium | Ergebnis |
|---|---|
| Alle 50 Benutzer gleichzeitig angemeldet (keine Fehler) | **nicht erfüllt** |
| 500 Einträge vollständig und korrekt | **nicht erfüllt** |
| p95 Speichern ≤ 2 s | **nicht erfüllt** |
| Wettlauf: höchstens 1 von 10 überschneidenden Buchungen gespeichert | erfüllt |

```json
{
  "phase": "gleichzeitig",
  "zeitpunkt": "2026-12-20T16:10:23.9009644+00:00",
  "benutzer": 47,
  "anmeldefehler": [
    "luca.meier: Anmeldung luca.meier fehlgeschlagen: HTTP 503 {\"error\":\"Datenbank momentan nicht verfügbar. Erneut versuchen.\"}",
    "andrea.schmid: Anmeldung andrea.schmid fehlgeschlagen: HTTP 503 {\"error\":\"Datenbank momentan nicht verfügbar. Erneut versuchen.\"}",
    "silvan.brunner: Anmeldung silvan.brunner fehlgeschlagen: HTTP 503 {\"error\":\"Datenbank momentan nicht verfügbar. Erneut versuchen.\"}"
  ],
  "anmeldungAlleMs": 26297,
  "gesendet": 470,
  "fehler": 0,
  "fehlerBeispiele": [],
  "gespeichert": 470,
  "falscheWerte": 0,
  "fremdeZuordnung": 0,
  "gesamtdauerMs": 3412,
  "aufgeraeumt": 471,
  "wettlauf": {
    "anfragen": 10,
    "statusCodes": [
      204,
      400,
      400,
      400,
      400,
      400,
      400,
      400,
      400,
      400
    ],
    "gespeichert": 1
  },
  "antwortzeitenMs": {
    "n": 470,
    "min": 37,
    "median": 1810,
    "p95": 3108,
    "max": 3352,
    "mittel": 1831
  },
  "bewertung": {
    "Alle 50 Benutzer gleichzeitig angemeldet (keine Fehler)": false,
    "500 Einträge vollständig und korrekt": false,
    "p95 Speichern ≤ 2 s": false,
    "Wettlauf: höchstens 1 von 10 überschneidenden Buchungen gespeichert": true
  }
}
```
