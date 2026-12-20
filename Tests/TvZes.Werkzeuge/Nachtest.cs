// Nachtest nach einer Korrektur: führt nur die Testfälle der genannten Fehlerberichte erneut aus.
//
//   nachtest FB-01 FB-02                       bestimmte Fehlerberichte
//   nachtest alle                              alle offenen Fehlerberichte
//   nachtest FB-01 --version="1.1.1 (Korrektur Feiertage)"
//
// Die Hauptergebnisse (testergebnisse.jsonl, umgebung.json, last-*.json) bleiben unverändert.
// Alles landet unter ergebnisse/nachtest/<Zeitstempel>/, dazu Nachtest.md mit dem Urteil je Fehlerbericht:
// «behoben» nur, wenn alle zugehörigen Testfälle bestanden haben.
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace TvZes.Werkzeuge;

public static class Nachtest
{
    public static async Task<int> Ausfuehren(string[] args)
    {
        var fehler = JsonNode.Parse(File.ReadAllText(Path.Combine(Konfiguration.Wurzel, "berichte", "fehler.json"))).Liste();
        var version = args.FirstOrDefault(a => a.StartsWith("--version="))?[10..].Trim('"');
        var ids = args.Where(a => !a.StartsWith("--")).Select(a => a.ToUpperInvariant()).ToList();
        if (ids.Count == 0)
        {
            Console.WriteLine("Aufruf: dotnet run --project TvZes.Werkzeuge -- nachtest FB-01 [FB-02 …] | alle  [--version=\"…\"]");
            Console.WriteLine("Fehlerberichte: " + string.Join(", ", fehler.Select(f => f.S("id"))));
            return 1;
        }
        var auswahl = ids.Contains("ALLE") ? fehler : ids.Select(id => fehler.FirstOrDefault(x => x.S("id") == id) ?? throw new ArgumentException($"Unbekannter Fehlerbericht: {id}")).ToList();

        // Lasttest-Fälle laufen über das Lastprogramm, alle anderen über dotnet test.
        var last = Protokoll.Last.ToDictionary(l => l.Tf, l => l.Phase);
        var alleTf = auswahl.SelectMany(f => f.L("testfaelle").Select(t => t.GetValue<string>())).Distinct().ToList();
        var testTf = alleTf.Where(t => !last.ContainsKey(t)).ToList();
        var phasen = alleTf.Where(last.ContainsKey).Select(t => last[t]).Distinct().ToList();

        var stempel = DateTime.Now.ToString("yyyy-MM-ddTHH-mm-ss");
        var aus = Path.Combine(Konfiguration.Wurzel, "ergebnisse", "nachtest", stempel);
        Directory.CreateDirectory(aus);
        Environment.SetEnvironmentVariable("TVZES_OUT", aus);
        Console.WriteLine($"Nachtest {string.Join(", ", auswahl.Select(f => f.S("id")))}: {testTf.Count} Testfälle{(phasen.Count > 0 ? ", Lastphasen " + string.Join(", ", phasen) : "")}");

        if (testTf.Count > 0)
        {
            // Filter auf den Anzeigenamen: «TF-AB-03-01 ·» trifft genau diesen Fall, «TF-BR-02-03-R-AD ·» genau eine Matrixzelle
            var filter = string.Join("|", testTf.Select(t => $"DisplayName~{t} ·"));
            var psi = new ProcessStartInfo("dotnet", ["test", Path.Combine(Konfiguration.Wurzel, "TvZes.Tests"), "--filter", filter, "--logger", $"trx;LogFileName={Path.Combine(aus, "testlauf.trx")}"])
            { UseShellExecute = false, WorkingDirectory = Konfiguration.Wurzel };
            psi.Environment["TVZES_OUT"] = aus;
            using var p = Process.Start(psi)!;
            await p.WaitForExitAsync();
        }
        foreach (var phase in phasen) await Lasttest.Ausfuehren(phase, phase == "dauer" ? ["--minuten=60"] : []);

        // Ergebnisse je Testfall einsammeln: Status pro Umgebung (Gerät).
        var status = new Dictionary<string, List<(string Umgebung, string Status)>>();
        foreach (var e in Ablage.Lesen(Path.Combine(aus, "testergebnisse.jsonl")))
            (status.TryGetValue(e.Tf, out var l) ? l : status[e.Tf] = []).Add((e.Umgebung, e.Status));
        foreach (var (tf, phase) in last)
        {
            var datei = Path.Combine(aus, $"last-{phase}.json");
            if (!alleTf.Contains(tf) || !File.Exists(datei)) continue;
            var bew = JsonNode.Parse(File.ReadAllText(datei))!["bewertung"]!.AsObject();
            (status.TryGetValue(tf, out var l) ? l : status[tf] = []).Add(("last", bew.Count > 0 && bew.All(b => b.Value?.GetValue<bool>() == true) ? "bestanden" : "nicht bestanden"));
        }

        var umgebung = File.Exists(Path.Combine(aus, "umgebung.json")) ? JsonNode.Parse(File.ReadAllText(Path.Combine(aus, "umgebung.json")))! : new JsonObject();
        var z = new List<string>
        {
            $"# Nachtest {string.Join(", ", auswahl.Select(f => f.S("id")))}", "", "| Angabe | Wert |", "|---|---|",
            $"| Zeitpunkt | {DateTime.Now:dd.MM.yyyy, HH:mm:ss} |",
            $"| Version laut Lieferung | {version ?? "nicht angegeben (Option --version)"} |",
            $"| Version laut Umgebung | {(umgebung.S("version") is { Length: > 0 } v ? v : "–")} |",
            $"| Prüfsumme tempus.js | {(umgebung.S("tempus_js_sha256") is { Length: > 0 } h ? h : "–")} (Hauptlauf: fe03e9264b4702ee) |",
            $"| Server | {(umgebung.S("url") is { Length: > 0 } u ? u : "–")} |", "",
            "| Fehlerbericht | Schweregrad | Testfall | Ergebnis je Gerät | Urteil |", "|---|---|---|---|---|",
        };
        var urteile = new List<(string Id, string Urteil)>();
        foreach (var f in auswahl)
        {
            var reihen = f.L("testfaelle").Select(t => t.GetValue<string>()).Select(tf =>
            {
                var s = status.GetValueOrDefault(tf) ?? [];
                var relevant = s.Where(x => x.Status != "nicht anwendbar").ToList();
                return (Tf: tf, Ok: relevant.Count > 0 && relevant.All(x => x.Status == "bestanden"), Text: s.Count > 0 ? string.Join("; ", s.Select(x => $"{x.Umgebung}: {x.Status}")) : "nicht gelaufen");
            }).ToList();
            var urteil = reihen.All(r => r.Ok) ? "behoben" : reihen.Any(r => r.Text == "nicht gelaufen") ? "nicht geprüft" : "weiterhin offen";
            urteile.Add((f.S("id"), urteil));
            for (var i = 0; i < reihen.Count; i++)
                z.Add($"| {(i > 0 ? "" : f.S("id"))} | {(i > 0 ? "" : f.S("schweregrad"))} | {reihen[i].Tf} | {reihen[i].Text} | {(i > 0 ? "" : $"**{urteil}**")} |");
        }
        z.AddRange(["", "Nach einem Nachtest mit «behoben» zusätzlich den vollständigen Regressionstest ausführen:",
            "`dotnet test TvZes.Tests`, `dotnet run --project TvZes.Werkzeuge -- last gleichzeitig`, `dotnet run --project TvZes.Werkzeuge -- protokoll`. Erst dann den Fehlerbericht in `berichte/fehler.json` schliessen."]);
        File.WriteAllText(Path.Combine(aus, "Nachtest.md"), string.Join("\n", z) + "\n");
        Ablage.Schwaerzen();
        Console.WriteLine();
        foreach (var (id, urteil) in urteile) Console.WriteLine($"{id}: {urteil}");
        Console.WriteLine($"Protokoll: {Ablage.Relativ(Path.Combine(aus, "Nachtest.md"))}");
        return 0;
    }
}
