// TB-4 Last und Datenintegrität (PH NFA-LE-01..03, NFA-ZU-01/02; TK Kap. 4.3)
// Ersatz für JMeter (auf dem Testrechner ist kein Java vorhanden): gleiches Lastprofil als C#-Programm mit parallelen Tasks.
//
//   last gleichzeitig          50 Benutzer buchen gleichzeitig je 10 Einträge (= 500) + Wettlauf-Test
//   last auswertung            Auswertungen (HR-Stundenliste, Projektauswertung) unter paralleler Abfrage
//   last dauer [--minuten=60]  Dauerlast 50 Benutzer: Übersicht laden, buchen, löschen mit Denkzeit
//   last kurz [--minuten=5]    alle drei Phasen, Dauerlast nur kurz (Rauchtest)
//
// Alle erzeugten Daten tragen die Notiz «TVZES-LAST» und werden am Ende wieder gelöscht.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;
using static TvZes.Datum;

namespace TvZes.Werkzeuge;

public static class Lasttest
{
    const string Notiz = "TVZES-LAST";
    // Lastprofil «gleichzeitig» (Testkonzept 4.3): je Benutzer 10 Einträge à 45 min ab 07:00 im Abstand von 50 min
    const int EintraegeJeBenutzer = 10, ErsterBeginn = 7 * 60, Abstand = 50, Laenge = 45, WettlaufAnfragen = 10;
    // Testtage aus testdaten/lastkonten.json: Wochenenden ohne Bestandsbuchungen
    static readonly JsonNode Lastdaten = Konfiguration.Testdatei("lastkonten.json");
    static readonly string TagGleichzeitig = Lastdaten["tage"].S("gleichzeitig"), TagWettlauf = Lastdaten["tage"].S("wettlauf"), TagDauer = Lastdaten["tage"].S("dauer");
    static readonly JsonNode Ziel = Konfiguration.Referenz["TB-4"] ?? new JsonObject();
    static int P95Ms => Ziel.IOpt("p95_ms") ?? 2000;
    static double FehlerMaxProzent => (Ziel["fehlerquote_max"]?.GetValue<double>() ?? 0.01) * 100;
    static int DauerMin => Ziel.IOpt("dauer_min") ?? 60;
    static int AuswertungMs => Ziel.IOpt("auswertung_max_ms") ?? 5000;
    static List<string> Logins => Lastdaten["konten"].Liste().Select(k => k is JsonValue ? k.GetValue<string>() : k.S("login")).ToList();

    static JsonObject Stat(IEnumerable<double> werte)
    {
        var v = werte.OrderBy(x => x).ToList();
        double? Q(double p) => v.Count > 0 ? v[Math.Min(v.Count - 1, (int)Math.Ceiling(p / 100 * v.Count) - 1)] : null;
        return Json.O(new { n = v.Count, min = R(v.FirstOrDefault()), median = R(Q(50)), p95 = R(Q(95)), max = R(v.LastOrDefault()), mittel = v.Count > 0 ? R(v.Average()) : null });
    }
    static int? R(double? x) => x is null ? null : (int)Math.Round(x.Value);

    static async Task<(List<Sitzung> Sitzungen, List<string> Fehler, double Ms)> AlleAnmelden()
    {
        var uhr = Stopwatch.StartNew();
        var versuche = await Task.WhenAll(Logins.Select(async l => { try { return (S: await Sitzung.An(l), F: (string?)null); } catch (Exception e) { return (S: (Sitzung?)null, F: $"{l}: {e.Message}"); } }));
        return (versuche.Where(x => x.S is not null).Select(x => x.S!).ToList(), versuche.Where(x => x.F is not null).Select(x => x.F!).ToList(), uhr.Elapsed.TotalMilliseconds);
    }

    static async Task<int> Aufraeumen(IEnumerable<Sitzung> sitzungen, params string[] tage)
    {
        var n = 0;
        foreach (var s in sitzungen)
            foreach (var m in tage.Select(Monat).Distinct())
                foreach (var e in (await s.State(null, m)).L("entries").Where(e => e.S("note").StartsWith(Notiz))) { await s.Del($"api/entries/{e.I("id")}"); n++; }
        return n;
    }

    static bool Ok(Antwort r) => r.Status is 200 or 201 or 204;

    // ---------------- Phase 1: gleichzeitige Erfassung ----------------
    public static async Task<JsonObject> Gleichzeitig()
    {
        var (sitzungen, anmeldefehler, anmeldeMs) = await AlleAnmelden();
        await Aufraeumen(sitzungen, TagGleichzeitig, TagWettlauf);
        var zeiten = new ConcurrentBag<double>();
        var fehler = new ConcurrentBag<string>();
        var uhr = Stopwatch.StartNew();
        // alle Benutzer gleichzeitig, jeder sendet seine Einträge ebenfalls gleichzeitig
        await Task.WhenAll(sitzungen.Select((s, ui) => Task.WhenAll(Enumerable.Range(0, EintraegeJeBenutzer).Select(async i =>
        {
            var von = ErsterBeginn + i * Abstand;
            try
            {
                var r = await s.Buchen(new { day = TagGleichzeitig, from = HhMm(von), to = HhMm(von + Laenge), projectId = Projekte.P1, note = $"{Notiz} {ui}-{i}" });
                zeiten.Add(r.Ms);
                if (!Ok(r)) fehler.Add($"{s.Login} #{i}: HTTP {r.Status} {r.Text[..Math.Min(120, r.Text.Length)]}");
            }
            catch (Exception e) { zeiten.Add(0); fehler.Add($"{s.Login} #{i}: {e.Message}"); }
        }))));
        var dauer = uhr.Elapsed.TotalMilliseconds;
        // Integrität: jede Person hat genau ihre Einträge, Werte unverändert
        int gespeichert = 0, falsch = 0, fremd = 0;
        for (var ui = 0; ui < sitzungen.Count; ui++)
        {
            var e = (await sitzungen[ui].State(null, Monat(TagGleichzeitig))).L("entries").Where(x => x.S("day") == TagGleichzeitig && x.S("note").StartsWith(Notiz)).ToList();
            gespeichert += e.Count;
            foreach (var x in e)
            {
                var teile = x.S("note")[(Notiz.Length + 1)..].Split('-').Select(int.Parse).ToArray();
                if (teile[0] != ui) fremd++;
                else if (x.I("fromMin") != ErsterBeginn + teile[1] * Abstand || x.I("toMin") != ErsterBeginn + teile[1] * Abstand + Laenge) falsch++;
            }
        }
        // Wettlauf: mehrere gleichzeitige, sich überschneidende Buchungen derselben Person
        var w = sitzungen[0];
        var wr = await Task.WhenAll(Enumerable.Range(0, WettlaufAnfragen).Select(i => w.Buchen(new { day = TagWettlauf, from = "09:00", to = "10:00", projectId = Projekte.P1, note = $"{Notiz} Wettlauf {i}" })));
        var wGespeichert = (await w.State(null, Monat(TagWettlauf))).L("entries").Count(x => x.S("day") == TagWettlauf && x.S("note").StartsWith(Notiz));
        var geloescht = await Aufraeumen(sitzungen, TagGleichzeitig, TagWettlauf);
        await Task.WhenAll(sitzungen.Select(s => s.Abmelden()));
        var stat = Stat(zeiten);
        var erg = Json.O(new
        {
            phase = "gleichzeitig", zeitpunkt = DateTimeOffset.UtcNow.ToString("o"), benutzer = sitzungen.Count, anmeldefehler, anmeldungAlleMs = R(anmeldeMs),
            gesendet = sitzungen.Count * EintraegeJeBenutzer, fehler = fehler.Count, fehlerBeispiele = fehler.Take(5).ToList(), gespeichert, falscheWerte = falsch, fremdeZuordnung = fremd,
            gesamtdauerMs = R(dauer), aufgeraeumt = geloescht,
            wettlauf = new { anfragen = WettlaufAnfragen, statusCodes = wr.Select(r => r.Status).ToList(), gespeichert = wGespeichert },
        });
        erg["antwortzeitenMs"] = stat;
        erg["bewertung"] = Json.O(new Dictionary<string, bool>
        {
            // Soll bezieht sich auf alle Lastkonten, nicht nur auf die angemeldeten
            [$"Alle {Logins.Count} Benutzer gleichzeitig angemeldet (keine Fehler)"] = anmeldefehler.Count == 0,
            [$"{Logins.Count * EintraegeJeBenutzer} Einträge vollständig und korrekt"] = gespeichert == Logins.Count * EintraegeJeBenutzer && falsch == 0 && fremd == 0 && fehler.IsEmpty,
            [$"p95 Speichern ≤ {P95Ms / 1000.0:0.#} s"] = stat.IOpt("p95") <= P95Ms,
            [$"Wettlauf: höchstens 1 von {WettlaufAnfragen} überschneidenden Buchungen gespeichert"] = wGespeichert <= 1,
        });
        return erg;
    }

    // ---------------- Phase 2: Auswertungen ----------------
    public static async Task<JsonObject> Auswertung(string monat)
    {
        var hr = await Sitzung.An(Konfiguration.Login("TP-10"));
        var el = await Sitzung.An(Konfiguration.Login("TP-08"));
        var alle = new List<(string Art, Antwort R)>();
        for (var runde = 0; runde < 5; runde++)
            alle.AddRange(await Task.WhenAll(
                Enumerable.Range(0, 5).Select(async _ => ("HR-Stundenliste", await hr.Get($"api/hr/hours?month={monat}")))
                .Concat(Enumerable.Range(0, 5).Select(async _ => ("Projektauswertung", await el.Get($"api/project-report?month={monat}"))))));
        await hr.Abmelden(); await el.Abmelden();
        var arten = new JsonObject();
        var bewertung = new JsonObject();
        foreach (var g in alle.GroupBy(x => x.Art))
        {
            var st = Stat(g.Select(x => x.R.Ms));
            var fehler = g.Count(x => x.R.Status != 200);
            arten[g.Key] = Json.O(new { anfragen = g.Count(), fehler, bytes = g.First().R.Text.Length });
            arten[g.Key]!["antwortzeitenMs"] = st;
            bewertung[$"{g.Key}: max ≤ {AuswertungMs / 1000} s, keine Fehler"] = st.IOpt("max") <= AuswertungMs && fehler == 0;
        }
        var erg = Json.O(new { phase = "auswertung", zeitpunkt = DateTimeOffset.UtcNow.ToString("o"), monat, parallel = 5, runden = 5 });
        erg["arten"] = arten;
        erg["bewertung"] = bewertung;
        return erg;
    }

    // ---------------- Phase 3: Dauerlast ----------------
    public static async Task<JsonObject> Dauer(double minuten)
    {
        var ende = DateTime.UtcNow.AddMinutes(minuten);
        var proArt = new Dictionary<string, ConcurrentBag<double>> { ["anmeldung"] = [], ["uebersicht"] = [], ["buchen"] = [], ["loeschen"] = [] };
        var fehler = new ConcurrentQueue<JsonObject>();
        var verlauf = new JsonArray();
        var anfragen = 0;
        void Messen(string art, double ms, int status, bool ok, string? text = null)
        {
            Interlocked.Increment(ref anfragen);
            proArt[art].Add(ms);
            if (!ok) fehler.Enqueue(Json.O(new { t = DateTimeOffset.UtcNow.ToString("o"), art, status, text = text?[..Math.Min(100, text.Length)] }));
        }
        using var minute = new Timer(_ => { lock (verlauf) verlauf.Add(Json.O(new { t = DateTimeOffset.UtcNow.ToString("o"), anfragen, fehler = fehler.Count })); }, null, 60_000, 60_000);
        async Task Benutzer(string login, int ui)
        {
            await Task.Delay(ui * 600); // gestaffelter Start über 30 s
            Sitzung? s = null;
            var zyklus = 0;
            while (DateTime.UtcNow < ende)
            {
                try
                {
                    if (s is null || zyklus % 10 == 0)
                    {
                        if (s is not null) await s.Abmelden();
                        var uhr = Stopwatch.StartNew();
                        s = await Sitzung.An(login);
                        Messen("anmeldung", uhr.Elapsed.TotalMilliseconds, 204, true);
                    }
                    var st = await s.Get($"api/state?month={Monat(TagDauer)}");
                    Messen("uebersicht", st.Ms, st.Status, st.Status == 200, st.Text);
                    var von = 6 * 60 + zyklus % 20 * 30;
                    var b = await s.Buchen(new { day = TagDauer, from = HhMm(von), to = HhMm(von + 25), projectId = Projekte.P1, note = $"{Notiz} Dauer" });
                    Messen("buchen", b.Ms, b.Status, Ok(b), b.Text);
                    var id = (await s.State(null, Monat(TagDauer))).L("entries").FirstOrDefault(e => e.S("day") == TagDauer && e.I("fromMin") == von && e.S("note").StartsWith(Notiz))?.IOpt("id");
                    if (id is not null) { var d = await s.Del($"api/entries/{id}"); Messen("loeschen", d.Ms, d.Status, Ok(d), d.Text); }
                }
                catch (Exception e)
                {
                    fehler.Enqueue(Json.O(new { t = DateTimeOffset.UtcNow.ToString("o"), art = "ausnahme", status = 0, text = e.Message[..Math.Min(100, e.Message.Length)] }));
                    Interlocked.Increment(ref anfragen);
                    s = null;
                }
                zyklus++;
                await Task.Delay(5000 + Random.Shared.Next(10000)); // Denkzeit 5–15 s
            }
            if (s is not null) { try { await Aufraeumen([s], TagDauer); } catch { /* egal */ } await s.Abmelden(); }
        }
        var start = Stopwatch.StartNew();
        await Task.WhenAll(Logins.Select((l, i) => Benutzer(l, i)));
        var tatsaechlich = start.Elapsed.TotalMinutes;
        var gesamt = Stat(proArt.Values.SelectMany(x => x));
        var quote = anfragen > 0 ? (double)fehler.Count / anfragen * 100 : 0;
        var erg = Json.O(new
        {
            phase = "dauer", zeitpunkt = DateTimeOffset.UtcNow.ToString("o"), minutenGeplant = minuten, minutenTatsaechlich = Math.Round(tatsaechlich, 1), benutzer = Logins.Count,
            anfragen, fehler = fehler.Count, fehlerquoteProzent = Math.Round(quote, 2),
        });
        erg["fehlerBeispiele"] = new JsonArray(fehler.Take(10).Select(x => (JsonNode)x.DeepClone()).ToArray());
        erg["antwortzeitenMs"] = new JsonObject(proArt.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)Stat(kv.Value))));
        erg["gesamt"] = gesamt;
        lock (verlauf) erg["verlauf"] = verlauf.DeepClone();
        erg["bewertung"] = BewertungDauer(erg);
        return erg;
    }

    // NFA-LE-01: p95 ≤ 2 s für jede der drei genannten Aktionen einzeln; NFA-ZU-01: Fehlerquote; Laufzeit aus dem Testkonzept
    static readonly (string Art, string Name)[] AktionenLe01 = [("anmeldung", "Anmelden"), ("uebersicht", "Übersicht laden"), ("buchen", "Eintrag speichern")];
    static JsonObject BewertungDauer(JsonNode erg)
    {
        var b = new JsonObject();
        foreach (var (art, name) in AktionenLe01)
            b[$"p95 {name} ≤ {P95Ms / 1000.0:0.#} s"] = erg["antwortzeitenMs"]?[art].IOpt("p95") <= P95Ms;
        b[$"Fehlerquote < {FehlerMaxProzent} %"] = erg["fehlerquoteProzent"]!.GetValue<double>() < FehlerMaxProzent;
        // Soll aus dem Testkonzept, nicht aus --minuten: ein verkürzter Lauf erfüllt das Kriterium nicht
        b[$"Dauer ≥ {DauerMin} min"] = erg["minutenTatsaechlich"]!.GetValue<double>() >= DauerMin - 0.5;
        return b;
    }

    // gespeicherte Messung der Dauerlast mit derselben Regel neu bewerten, ohne neuen Lauf
    static JsonObject NeuBewertet()
    {
        var erg = JsonNode.Parse(File.ReadAllText(Path.Combine(Konfiguration.Ergebnisse, "last-dauer.json")))!.AsObject();
        erg["bewertung"] = BewertungDauer(erg);
        return erg;
    }

    /// <summary>Führt eine Phase aus und schreibt last-&lt;phase&gt;.json/.md. Rückgabe: Anzahl nicht erfüllter Kriterien.</summary>
    public static async Task<int> Ausfuehren(string phase, string[] args)
    {
        if (phase != "bewerten") await Projekte.Laden(); // Neubewertung braucht keinen Server
        string Arg(string n, string d) => args.FirstOrDefault(a => a.StartsWith($"--{n}="))?.Split('=', 2)[1] ?? d;
        var plan = phase switch
        {
            "gleichzeitig" => new Func<Task<JsonObject>>[] { Gleichzeitig },
            "auswertung" => [() => Auswertung(Arg("monat", "2026-11"))],
            "dauer" => [() => Dauer(double.Parse(Arg("minuten", DauerMin.ToString())))],
            "kurz" => [Gleichzeitig, () => Auswertung(Arg("monat", "2026-11")), () => Dauer(double.Parse(Arg("minuten", "5")))],
            "bewerten" => [() => Task.FromResult(NeuBewertet())],
            _ => throw new ArgumentException("Phase unbekannt: " + phase),
        };
        var nichtErfuellt = 0;
        Directory.CreateDirectory(Konfiguration.Ergebnisse);
        foreach (var f in plan)
        {
            var erg = await f();
            var bewertung = erg["bewertung"]!.AsObject();
            nichtErfuellt += bewertung.Count(b => b.Value?.GetValue<bool>() != true);
            var name = erg.S("phase");
            File.WriteAllText(Path.Combine(Konfiguration.Ergebnisse, $"last-{name}.json"), Json.Text(erg));
            var ohneVerlauf = (JsonObject)erg.DeepClone(); ohneVerlauf.Remove("verlauf");
            var zeilen = new List<string> { $"# Lasttest Phase «{name}» ({erg.S("zeitpunkt")})", "", "| Kriterium | Ergebnis |", "|---|---|" };
            zeilen.AddRange(bewertung.Select(b => $"| {b.Key} | {(b.Value?.GetValue<bool>() == true ? "erfüllt" : "**nicht erfüllt**")} |"));
            Console.WriteLine(string.Join("\n", zeilen));
            zeilen.AddRange(["", "```json", Json.Text(ohneVerlauf), "```", ""]);
            File.WriteAllText(Path.Combine(Konfiguration.Ergebnisse, $"last-{name}.md"), string.Join("\n", zeilen));
        }
        if (nichtErfuellt > 0) Console.Error.WriteLine($"\n{nichtErfuellt} Lastkriterium/-kriterien nicht erfüllt (Details in ergebnisse/last-*.md).");
        return nichtErfuellt;
    }
}
