# Lasttest Phase «dauer» (2026-12-20T18:28:00.2863945+00:00)

| Kriterium | Ergebnis |
|---|---|
| p95 Anmelden ≤ 2 s | **nicht erfüllt** |
| p95 Übersicht laden ≤ 2 s | erfüllt |
| p95 Eintrag speichern ≤ 2 s | erfüllt |
| Fehlerquote < 1 % | erfüllt |
| Dauer ≥ 60 min | erfüllt |

```json
{
  "phase": "dauer",
  "zeitpunkt": "2026-12-20T18:28:00.2863945+00:00",
  "minutenGeplant": 60,
  "minutenTatsaechlich": 60.2,
  "benutzer": 50,
  "anfragen": 47625,
  "fehler": 59,
  "fehlerquoteProzent": 0.12,
  "fehlerBeispiele": [
    {
      "t": "2026-12-20T17:37:18.8083900+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:02:49.7179464+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:02:49.7781307+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:02:50.3270171+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:02:50.3275379+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:02:50.5443556+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:02:51.0264120+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:03:33.8225626+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:03:33.8514932+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    },
    {
      "t": "2026-12-20T18:03:34.0856203+00:00",
      "art": "ausnahme",
      "status": 0,
      "text": "An error occurred while sending the request."
    }
  ],
  "antwortzeitenMs": {
    "anmeldung": {
      "n": 1587,
      "min": 457,
      "median": 915,
      "p95": 4676,
      "max": 41679,
      "mittel": 1671
    },
    "uebersicht": {
      "n": 15343,
      "min": 32,
      "median": 142,
      "p95": 1630,
      "max": 80219,
      "mittel": 491
    },
    "buchen": {
      "n": 15333,
      "min": 27,
      "median": 67,
      "p95": 976,
      "max": 29830,
      "mittel": 283
    },
    "loeschen": {
      "n": 15322,
      "min": 24,
      "median": 63,
      "p95": 960,
      "max": 57784,
      "mittel": 269
    }
  },
  "gesamt": {
    "n": 47585,
    "min": 24,
    "median": 87,
    "p95": 1338,
    "max": 80219,
    "mittel": 392
  },
  "bewertung": {
    "p95 Anmelden ≤ 2 s": false,
    "p95 Übersicht laden ≤ 2 s": true,
    "p95 Eintrag speichern ≤ 2 s": true,
    "Fehlerquote < 1 %": true,
    "Dauer ≥ 60 min": true
  }
}
```
