# Lasttest Phase «auswertung» (2026-12-20T16:10:32.8707863+00:00)

| Kriterium | Ergebnis |
|---|---|
| HR-Stundenliste: max ≤ 5 s, keine Fehler | erfüllt |
| Projektauswertung: max ≤ 5 s, keine Fehler | erfüllt |

```json
{
  "phase": "auswertung",
  "zeitpunkt": "2026-12-20T16:10:32.8707863+00:00",
  "monat": "2026-11",
  "parallel": 5,
  "runden": 5,
  "arten": {
    "HR-Stundenliste": {
      "anfragen": 25,
      "fehler": 0,
      "bytes": 8145,
      "antwortzeitenMs": {
        "n": 25,
        "min": 115,
        "median": 495,
        "p95": 2111,
        "max": 2186,
        "mittel": 719
      }
    },
    "Projektauswertung": {
      "anfragen": 25,
      "fehler": 0,
      "bytes": 7468,
      "antwortzeitenMs": {
        "n": 25,
        "min": 271,
        "median": 492,
        "p95": 2104,
        "max": 2106,
        "mittel": 799
      }
    }
  },
  "bewertung": {
    "HR-Stundenliste: max ≤ 5 s, keine Fehler": true,
    "Projektauswertung: max ≤ 5 s, keine Fehler": true
  }
}
```
