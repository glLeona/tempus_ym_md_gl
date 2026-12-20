// Erzeugt aus den Ergebnissen eines Laufs das Testprotokoll (PH LO-03/LO-04):
//   ergebnisse/Testprotokoll.md, ergebnisse/Testprotokoll.csv, ergebnisse/TV-ZES_Testfaelle_und_Protokoll.xlsx,
//   ergebnisse/Rueckverfolgbarkeit.csv und berichte/Fehlerberichte.md
// Quellen: ergebnisse/testergebnisse.jsonl (dotnet test), ergebnisse/umgebung.json, ergebnisse/last-*.json, berichte/fehler.json,
//          testdaten/anforderungen.json
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace TvZes.Werkzeuge;

public sealed class Zeile
{
    public string Tf = "", Titel = "", Datei = "", Umgebung = "", Browser = "", Anforderung = "", Prio = "", Methode = "", Testperson = "", Vorbedingung = "", Soll = "", Ist = "", Status = "", Abweichung = "", Fehler = "", Start = "";
    public double DauerS;
    public List<string> Beleg = [];
}

public static class Protokoll
{
    public static readonly Dictionary<string, string> Umgebungen = new()
    {
        ["api"] = "API (HTTP, ohne Browser)",
        ["buero-edge"] = "Büro · Microsoft Edge · 1920×1080",
        ["homeoffice-chrome"] = "Homeoffice · Google Chrome · 1366×768",
        ["unterwegs-iphone"] = "Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch)",
        ["stichprobe-firefox"] = "Stichprobe · Mozilla Firefox",
        ["last"] = "Lastprogramm C# (Ersatz JMeter)",
    };

    /// <summary>Lastphasen als Testfälle: Phase, TF-ID, Titel, Anforderung, Soll.</summary>
    public static readonly (string Phase, string Tf, string Titel, string Anforderung, string Soll)[] Last =
    [
        ("gleichzeitig", "TF-ZU-02-01", "50 Benutzer erfassen gleichzeitig je 10 Einträge (500), Wettlauf überschneidender Buchungen", "NFA-ZU-02, NFA-LE-01, Q06", "Alle 50 angemeldet, 500 Einträge vollständig, korrekt und richtig zugeordnet; p95 ≤ 2 s; von 10 gleichzeitigen überschneidenden Buchungen höchstens 1 gespeichert."),
        ("auswertung", "TF-LE-02-01", "Auswertungen unter paralleler Abfrage (HR-Stundenliste, Projektauswertung)", "NFA-LE-02", "Jede Auswertung ≤ 5 s bei 5 parallelen Abfragen × 5 Runden, keine Fehler."),
        ("dauer", "TF-LE-01-01", "Dauerlast 50 Benutzer (Anmelden, Übersicht, Buchen, Löschen, Denkzeit 5–15 s)", "NFA-LE-01, NFA-ZU-01", "p95 je Aktion (Anmelden, Übersicht laden, Eintrag speichern) ≤ 2 s, Fehlerquote < 1 %, Laufzeit ≥ 60 min."),
    ];

    static JsonNode? Lies(string datei) => File.Exists(datei) ? JsonNode.Parse(File.ReadAllText(datei)) : null;

    public static int Erzeugen()
    {
        var E = Konfiguration.Ergebnisse;
        var ergebnisse = Ablage.Lesen(Ablage.ErgebnisDatei);
        if (ergebnisse.Count == 0) { Console.Error.WriteLine("ergebnisse/testergebnisse.jsonl fehlt oder ist leer – zuerst «dotnet test» ausführen."); return 1; }
        var umgebung = Lies(Path.Combine(E, "umgebung.json")) ?? new JsonObject();
        var fehlerListe = Lies(Path.Combine(Konfiguration.Wurzel, "berichte", "fehler.json")).Liste();

        var zeilen = ergebnisse.Select(e => new Zeile
        {
            Tf = e.Tf, Titel = e.Titel, Datei = e.Klasse, Umgebung = e.Umgebung, Browser = e.Browser, Anforderung = e.Anforderung, Prio = e.Prio > 0 ? e.Prio.ToString() : "",
            Methode = e.Methode, Testperson = e.Testperson, Vorbedingung = e.Vorbedingung, Soll = e.Soll, Ist = e.Ist, Status = e.Status, Abweichung = e.Abweichung,
            DauerS = e.DauerS, Start = e.Start.ToString("o"), Beleg = e.Beleg,
        }).ToList();

        // Lasttests als Testfälle; Prio aus dem Anforderungskatalog (erste Anforderung)
        var katalog = Konfiguration.Testdatei("anforderungen.json")["anforderungen"].Liste();
        foreach (var (phase, tf, titel, anforderung, soll) in Last)
        {
            var l = Lies(Path.Combine(E, $"last-{phase}.json"));
            var z = new Zeile { Tf = tf, Titel = titel, Umgebung = "last", Anforderung = anforderung, Prio = katalog.FirstOrDefault(k => k.S("id") == anforderung.Split(',')[0].Trim())?["prio"]?.ToString() ?? "", Methode = "Last-/Integritätstest (Programm)", Testperson = "50 Konten", Soll = soll };
            if (l is null) { z.Ist = "nicht ausgeführt"; z.Status = "nicht ausgeführt"; zeilen.Add(z); continue; }
            var bew = l["bewertung"]!.AsObject();
            z.Status = bew.All(b => b.Value?.GetValue<bool>() == true) ? "bestanden" : "nicht bestanden";
            z.Abweichung = string.Join("; ", bew.Where(b => b.Value?.GetValue<bool>() != true).Select(b => b.Key));
            z.Ist = phase switch
            {
                "gleichzeitig" => $"{l.I("benutzer")}/50 angemeldet ({l.L("anmeldefehler").Count} Anmeldefehler), Anmeldung aller {l.I("anmeldungAlleMs") / 1000.0:0.0} s; {l.I("gespeichert")}/{l.I("gesendet")} gespeichert, falsch {l.I("falscheWerte")}, fremd {l.I("fremdeZuordnung")}; Speichern Median {l["antwortzeitenMs"].IOpt("median")} ms, p95 {l["antwortzeitenMs"].IOpt("p95")} ms; Wettlauf: {l["wettlauf"].I("gespeichert")}/10 gespeichert.",
                "auswertung" => string.Join("; ", l["arten"]!.AsObject().Select(a => $"{a.Key}: max {a.Value!["antwortzeitenMs"].IOpt("max")} ms, p95 {a.Value!["antwortzeitenMs"].IOpt("p95")} ms, Fehler {a.Value.I("fehler")}")),
                _ => $"{l["minutenTatsaechlich"]} min, {l.I("anfragen")} Anfragen, Fehlerquote {l["fehlerquoteProzent"]} %, p95 gesamt {l["gesamt"].IOpt("p95")} ms (Anmeldung {l["antwortzeitenMs"]?["anmeldung"].IOpt("p95")}, Übersicht {l["antwortzeitenMs"]?["uebersicht"].IOpt("p95")}, Buchen {l["antwortzeitenMs"]?["buchen"].IOpt("p95")}, Löschen {l["antwortzeitenMs"]?["loeschen"].IOpt("p95")} ms).",
            };
            z.Start = l.S("zeitpunkt");
            z.Beleg = [$"ergebnisse/last-{phase}.json"];
            zeilen.Add(z);
        }

        // Fehler-IDs zuordnen
        foreach (var z in zeilen)
            z.Fehler = string.Join(", ", fehlerListe.Where(f => f.L("testfaelle").Any(t => z.Tf == t.GetValue<string>() || z.Tf.StartsWith(t.GetValue<string>() + "-"))).Select(f => f.S("id")));

        // ---------- Ausgabe ----------
        var browser = zeilen.Where(z => z.Browser.Length > 0).GroupBy(z => z.Umgebung).ToDictionary(g => g.Key, g => g.First().Browser);
        var kopf = new Dictionary<string, string>
        {
            ["Testlauf"] = umgebung.S("lauf_lokal"), ["Tester"] = umgebung.S("tester"), ["Testobjekt"] = umgebung.S("testobjekt"), ["Softwareversion"] = umgebung.S("version"),
            ["URL Testumgebung"] = umgebung.S("url"), ["Stand Frontend"] = $"{umgebung.S("index_last_modified")} · tempus.js {umgebung.S("tempus_js_sha256")}", ["Testrechner"] = umgebung.S("testrechner"),
            ["Werkzeuge"] = "C# / .NET 10, xUnit v3, Microsoft.Playwright für .NET",
            ["Browser"] = string.Join("; ", browser.Select(b => $"{b.Key}: {b.Value}")),
        };
        string[] stati = ["bestanden", "nicht bestanden", "blockiert", "nicht anwendbar", "nicht ausgeführt"];
        var summe = stati.ToDictionary(s => s, s => zeilen.Count(z => z.Status == s));
        var summeText = string.Join(" · ", summe.Select(s => $"{s.Value} {s.Key}"));
        static string Esc(string? s) => (s ?? "").Replace("|", "\\|").Replace("\n", " ");
        string Umg(string u) => Umgebungen.GetValueOrDefault(u, u);

        var md = new List<string> { "# Testprotokoll TV-ZES – Tempus", "" };
        md.AddRange(kopf.Select(k => $"- **{k.Key}:** {k.Value}"));
        md.AddRange(["", $"**Ergebnis:** {zeilen.Count} Durchführungen · {summeText}", "", "| TF-ID | Testfall | Umgebung | Anforderung | Prio | Ist-Ergebnis | Status | Fehler |", "|---|---|---|---|---|---|---|---|"]);
        md.AddRange(zeilen.Select(z => $"| {z.Tf} | {Esc(z.Titel)} | {Esc(Umg(z.Umgebung))} | {Esc(z.Anforderung)} | {z.Prio} | {Esc(z.Ist)}{(z.Abweichung.Length > 0 && z.Status != "bestanden" ? $"<br>*Abweichung:* {Esc(z.Abweichung)[..Math.Min(300, Esc(z.Abweichung).Length)]}" : "")} | **{z.Status}** | {z.Fehler} |"));
        md.AddRange(["", "Belege (Screenshots, Exportdateien): Ordner `ergebnisse/artefakte`; Rohdaten je Durchführung: `ergebnisse/testergebnisse.jsonl`; Testlauf-Bericht von `dotnet test`: `ergebnisse/testlauf.trx`.", ""]);
        File.WriteAllText(Path.Combine(E, "Testprotokoll.md"), string.Join("\n", md));

        static string Csv(object? v) => $"\"{Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)?.Replace("\"", "\"\"")}\"";
        static void CsvSchreiben(string datei, IEnumerable<IEnumerable<object?>> reihen) =>
            File.WriteAllText(datei, "\ufeff" + string.Join("\r\n", reihen.Select(r => string.Join(";", r.Select(Csv)))), new UTF8Encoding(false));
        CsvSchreiben(Path.Combine(E, "Testprotokoll.csv"),
            new[] { new object?[] { "Testlauf", "Tester", "Softwareversion", "TF-ID", "Testfall", "Umgebung", "Browser", "Anforderung", "Prio", "Methode", "Testperson", "Soll", "Ist", "Status", "Abweichung", "Fehler-ID", "Dauer s", "Beleg" } }
            .Concat(zeilen.Select(z => new object?[] { kopf["Testlauf"], kopf["Tester"], umgebung.S("version"), z.Tf, z.Titel, Umg(z.Umgebung), z.Browser, z.Anforderung, z.Prio, z.Methode, z.Testperson, z.Soll, z.Ist, z.Status, z.Abweichung, z.Fehler, z.DauerS, string.Join(" ", z.Beleg) })));

        // ---------- Rückverfolgbarkeit ----------
        // Hauptanforderung = erste ID eines Testfalls; weitere IDs sind «mitgeprüft».
        var anf = katalog.ToDictionary(k => k.S("id"), k => new Anf { Id = k.S("id"), Prio = k["prio"]?.ToString() ?? "", Text = k.S("anforderung") });
        foreach (var z in zeilen)
        {
            var ids = Regex.Split(z.Anforderung, @"[,/]\s*").Select(x => x.Trim()).Where(x => Regex.IsMatch(x, "^N?FA-")).ToList();
            for (var i = 0; i < ids.Count; i++)
            {
                if (!anf.TryGetValue(ids[i], out var a)) anf[ids[i]] = a = new Anf { Id = ids[i] };
                a.Tf.Add(z.Tf);
                (i == 0 ? a.Haupt : a.Neben).Add(z.Status);
                if (i == 0) foreach (var f in z.Fehler.Split(", ", StringSplitOptions.RemoveEmptyEntries)) a.Fehler.Add(f);
            }
        }
        // Ein mitgeprüfter Testfall macht die Anforderung nur dann «nicht erfüllt», wenn ein Fehlerbericht sie ausdrücklich nennt.
        List<string> NenntFehler(string id) => fehlerListe.Where(f => f.S("anforderung").Contains(id)).Select(f => f.S("id")).ToList();
        string Urteil(Anf e)
        {
            // nur manuell geprüft: ein Fehlerbericht zu einem manuellen Testfall nennt die Anforderung
            if (e.Tf.Count == 0 && NenntFehler(e.Id) is { Count: > 0 } manuell)
            {
                foreach (var t in fehlerListe.Where(f => manuell.Contains(f.S("id"))).SelectMany(f => f.L("testfaelle"))) e.Tf.Add($"{t.GetValue<string>()} (manuell)");
                foreach (var x in manuell) e.Fehler.Add(x);
                return "nicht erfüllt";
            }
            if (e.Neben.Contains("nicht bestanden") && NenntFehler(e.Id).Count > 0) { foreach (var x in NenntFehler(e.Id)) e.Fehler.Add(x); return "nicht erfüllt"; }
            // nur mitgeprüft und kein Fehlerbericht nennt sie: das Rot betrifft eine andere Anforderung des Testfalls
            var s = e.Haupt.Count > 0 ? e.Haupt : e.Neben.Select(x => x == "nicht bestanden" ? "bestanden" : x).ToList();
            return s.Contains("nicht bestanden") ? "nicht erfüllt" : s.Contains("bestanden") ? "erfüllt" : s.Count > 0 ? "nicht ausgeführt" : "nicht getestet";
        }
        var anfZeilen = anf.Values.OrderBy(a => a.Id, new NatuerlicheReihenfolge()).ToList();
        foreach (var a in anfZeilen) a.Ergebnis = Urteil(a);
        CsvSchreiben(Path.Combine(E, "Rueckverfolgbarkeit.csv"),
            new[] { new object?[] { "Anforderung", "Prio", "Text", "Testfälle", "Ergebnis", "Fehler" } }
            .Concat(anfZeilen.Select(a => new object?[] { a.Id, a.Prio, a.Text, string.Join(", ", a.Tf), a.Ergebnis, string.Join(", ", a.Fehler) })));

        // ---------- Excel ----------
        using var wb = new XLWorkbook();
        wb.Properties.Author = "TV-ZES (DM/MY/LG)";
        var info = wb.Worksheets.Add("Testlauf");
        var r0 = 1;
        foreach (var (k, v) in kopf) { info.Cell(r0, 1).Value = k; info.Cell(r0, 2).Value = v; r0++; }
        r0++;
        foreach (var (k, v) in summe) { info.Cell(r0, 1).Value = k; info.Cell(r0, 2).Value = v; r0++; }
        info.Column(1).Style.Font.Bold = true; info.Column(1).Width = 24; info.Column(2).Width = 110;

        var farbe = new Dictionary<string, XLColor>
        {
            ["bestanden"] = XLColor.FromHtml("#D9F2D9"), ["nicht bestanden"] = XLColor.FromHtml("#F8D7DA"), ["blockiert"] = XLColor.FromHtml("#FFF3CD"),
            ["nicht anwendbar"] = XLColor.FromHtml("#EDEDED"), ["nicht ausgeführt"] = XLColor.FromHtml("#EDEDED"), ["erfüllt"] = XLColor.FromHtml("#D9F2D9"), ["nicht erfüllt"] = XLColor.FromHtml("#F8D7DA"),
        };
        IXLWorksheet Blatt(string name, (string Kopf, double Breite)[] spalten, IEnumerable<object?[]> daten, int? farbSpalte = null)
        {
            var ws = wb.Worksheets.Add(name);
            for (var i = 0; i < spalten.Length; i++) { ws.Cell(1, i + 1).Value = spalten[i].Kopf; ws.Column(i + 1).Width = spalten[i].Breite; }
            var kopfzeile = ws.Range(1, 1, 1, spalten.Length);
            kopfzeile.Style.Font.Bold = true; kopfzeile.Style.Font.FontColor = XLColor.White; kopfzeile.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F3A5F");
            var r = 2;
            foreach (var d in daten)
            {
                for (var i = 0; i < d.Length; i++) ws.Cell(r, i + 1).Value = d[i] switch { null => "", double x => x, int x => x, _ => d[i]!.ToString() };
                ws.Row(r).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top; ws.Row(r).Style.Alignment.WrapText = true;
                if (farbSpalte is int c && farbe.TryGetValue(ws.Cell(r, c).GetString(), out var col)) ws.Cell(r, c).Style.Fill.BackgroundColor = col;
                r++;
            }
            ws.SheetView.FreezeRows(1);
            ws.Range(1, 1, Math.Max(1, r - 1), spalten.Length).SetAutoFilter();
            return ws;
        }
        var tfEinmal = zeilen.GroupBy(z => z.Tf).Select(g => g.First()).ToList();
        Blatt("Testfälle", [("TF-ID", 18), ("Testfall", 45), ("Anforderung", 24), ("Prio", 6), ("Methode", 30), ("Testperson / Daten", 28), ("Vorbedingung", 30), ("Soll-Ergebnis", 70), ("Testklasse", 34)],
            tfEinmal.Select(z => new object?[] { z.Tf, z.Titel, z.Anforderung, z.Prio, z.Methode, z.Testperson, z.Vorbedingung, z.Soll, z.Datei }));
        Blatt("Protokoll", [("Testlauf", 18), ("TF-ID", 18), ("Testfall", 40), ("Umgebung", 30), ("Browser", 18), ("Ist-Ergebnis", 80), ("Status", 16), ("Abweichung", 50), ("Fehler-ID", 14), ("Dauer s", 9), ("Beleg", 40)],
            zeilen.Select(z => new object?[] { kopf["Testlauf"], z.Tf, z.Titel, Umg(z.Umgebung), z.Browser, z.Ist, z.Status, z.Abweichung, z.Fehler, z.DauerS, string.Join("\n", z.Beleg) }), farbSpalte: 7);
        Blatt("Rückverfolgbarkeit", [("Anforderung", 14), ("Prio", 6), ("Anforderung (PH)", 60), ("Testfälle", 50), ("Durchf. bestanden", 10), ("Durchf. nicht bestanden (Haupt)", 12), ("Ergebnis", 16), ("Fehler", 22)],
            anfZeilen.Select(a => new object?[] { a.Id, a.Prio, a.Text, string.Join(", ", a.Tf), a.Haupt.Concat(a.Neben).Count(s => s == "bestanden"), a.Haupt.Count(s => s == "nicht bestanden"), a.Ergebnis, string.Join(", ", a.Fehler) }), farbSpalte: 7);
        if (fehlerListe.Count > 0)
            Blatt("Fehler", [("ID", 9), ("Titel", 50), ("Schweregrad", 13), ("Priorität", 10), ("Anforderung", 20), ("Testfälle", 28), ("Erwartet", 50), ("Tatsächlich", 50), ("Status", 10)],
                fehlerListe.Select(f => new object?[] { f.S("id"), f.S("titel"), f.S("schweregrad"), f.S("prioritaet"), f.S("anforderung"), string.Join(", ", f.L("testfaelle").Select(t => t.GetValue<string>())), f.S("erwartet"), f.S("tatsaechlich"), f.S("status") }));
        wb.SaveAs(Path.Combine(E, "TV-ZES_Testfaelle_und_Protokoll.xlsx"));
        Console.WriteLine($"Testprotokoll geschrieben: {zeilen.Count} Durchführungen · {summeText}");

        // ---------- Fehlerberichte (PH LO-04) ----------
        if (fehlerListe.Count > 0)
        {
            var fb = new List<string> { "# Fehlerberichte TV-ZES – Tempus", "", $"Softwareversion: {umgebung.S("version")} · Testumgebung {umgebung.S("url")} · Testlauf {kopf["Testlauf"]} · Tester {kopf["Tester"]}", "",
                "Schweregrade gemäss PH Tab. 20 (kritisch / hoch / mittel / gering), Behebungspriorität «sofort» / «vor Einführung» / «später» (vom Auftraggeber mit dem Entwicklungsteam zu bestätigen).", "",
                "| ID | Titel | Schweregrad | Priorität | Anforderung | Status |", "|---|---|---|---|---|---|" };
            fb.AddRange(fehlerListe.Select(f => $"| {f.S("id")} | {Esc(f.S("titel"))} | {f.S("schweregrad")} | {f.S("prioritaet")} | {Esc(f.S("anforderung"))} | {f.S("status")} |"));
            fb.Add("");
            foreach (var f in fehlerListe)
            {
                var betroffen = zeilen.Where(z => z.Fehler.Split(", ").Contains(f.S("id"))).ToList();
                // manuell durchgeführte Testfälle stehen nicht im Protokoll: Umgebung und Beleg dann aus fehler.json
                var umg = betroffen.Count > 0 ? string.Join("; ", betroffen.Select(z => Umg(z.Umgebung)).Distinct()) : f.S("umgebung");
                var belege = betroffen.Count > 0 ? betroffen.SelectMany(z => z.Beleg).Distinct().Take(6).ToList() : f.L("beleg").Select(b => b.GetValue<string>()).ToList();
                var tfs = string.Join(", ", f.L("testfaelle").Select(t => t.GetValue<string>()));
                fb.AddRange([$"## {f.S("id")} – {f.S("titel")}", "", "| Feld | Inhalt |", "|---|---|",
                    $"| Schweregrad / Priorität | **{f.S("schweregrad")}** / {f.S("prioritaet")} |", $"| Anforderung / Risiko | {Esc(f.S("anforderung"))} / {f.S("risiko")} |",
                    $"| Testfälle | {tfs} ({(betroffen.Count > 0 ? $"{betroffen.Count(z => z.Status == "nicht bestanden")} Durchführungen nicht bestanden" : "manuell, berichte/Manuelle_Testfaelle.md")}) |",
                    $"| Softwareversion | {Esc(umgebung.S("version"))} |", $"| Umgebung | {Esc(umg)} |",
                    $"| Reproduktion | {Esc(f.S("schritte"))} |", $"| Testdaten | {Esc(f.S("testdaten"))} |",
                    $"| Erwartet | {Esc(f.S("erwartet"))} |", $"| Tatsächlich | {Esc(f.S("tatsaechlich"))} |",
                    $"| Auswirkung | {Esc(f.S("folge"))} |", $"| Workaround | {Esc(f.S("workaround"))} |",
                    $"| Beleg | {(belege.Count > 0 ? string.Join("<br>", belege.Select(b => $"`{b}`")) : "Ist-Ergebnis im Testprotokoll")} |", $"| Status | {f.S("status")} |", ""]);
            }
            Directory.CreateDirectory(Path.Combine(Konfiguration.Wurzel, "berichte"));
            File.WriteAllText(Path.Combine(Konfiguration.Wurzel, "berichte", "Fehlerberichte.md"), string.Join("\n", fb));
            Console.WriteLine($"Fehlerberichte geschrieben: {fehlerListe.Count}");
        }
        Console.WriteLine($"Geschwärzt: {Ablage.Schwaerzen()} Dateien");
        return 0;
    }

    sealed class Anf
    {
        public string Id = "", Prio = "", Text = "", Ergebnis = "";
        public SortedSet<string> Tf = new(StringComparer.Ordinal);
        public List<string> Haupt = [], Neben = [];
        public SortedSet<string> Fehler = new(StringComparer.Ordinal);
    }

    /// <summary>Sortiert «FA-AR-2» vor «FA-AR-10» (wie localeCompare numeric).</summary>
    sealed class NatuerlicheReihenfolge : IComparer<string>
    {
        public int Compare(string? a, string? b)
        {
            var ta = Regex.Split(a ?? "", @"(\d+)"); var tb = Regex.Split(b ?? "", @"(\d+)");
            for (var i = 0; i < Math.Min(ta.Length, tb.Length); i++)
            {
                var c = int.TryParse(ta[i], out var x) && int.TryParse(tb[i], out var y) ? x.CompareTo(y) : string.CompareOrdinal(ta[i], tb[i]);
                if (c != 0) return c;
            }
            return ta.Length.CompareTo(tb.Length);
        }
    }
}
