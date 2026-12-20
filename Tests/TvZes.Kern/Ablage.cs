// Ergebnisablage eines Testlaufs: Umgebung (umgebung.json) und je Testdurchführung eine Zeile in testergebnisse.jsonl.
// Daraus erzeugt «dotnet run --project TvZes.Werkzeuge -- protokoll» das Testprotokoll (PH LO-03/LO-04).
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TvZes;

public sealed record Testergebnis
{
    public required string Tf { get; init; }
    public required string Titel { get; init; }
    public string Klasse { get; init; } = "";
    public string Umgebung { get; init; } = "api";
    public string Browser { get; init; } = "";
    public string Anforderung { get; init; } = "";
    public int Prio { get; init; }
    public string Methode { get; init; } = "";
    public string Testperson { get; init; } = "";
    public string Vorbedingung { get; init; } = "";
    public string Soll { get; init; } = "";
    public string Ist { get; init; } = "";
    /// <summary>bestanden · nicht bestanden · blockiert</summary>
    public required string Status { get; init; }
    public string Abweichung { get; init; } = "";
    public double DauerS { get; init; }
    public DateTimeOffset Start { get; init; }
    public List<string> Beleg { get; init; } = [];
}

public static class Ablage
{
    static readonly object Sperre = new();
    public static string ErgebnisDatei => Path.Combine(Konfiguration.Ergebnisse, "testergebnisse.jsonl");
    public static string Artefakte => Path.Combine(Konfiguration.Ergebnisse, "artefakte");

    public static void NeuerLauf()
    {
        Directory.CreateDirectory(Konfiguration.Ergebnisse);
        File.WriteAllText(ErgebnisDatei, "");
    }

    public static void Schreiben(Testergebnis e)
    {
        var zeile = JsonSerializer.Serialize(e, new JsonSerializerOptions(Json.Optionen) { WriteIndented = false, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        lock (Sperre) File.AppendAllText(ErgebnisDatei, zeile + "\n");
    }

    public static List<Testergebnis> Lesen(string datei) =>
        File.Exists(datei)
            ? File.ReadAllLines(datei).Where(z => z.Trim().Length > 0)
                .Select(z => JsonSerializer.Deserialize<Testergebnis>(z, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!).ToList()
            : [];

    public static string Relativ(string pfad) => Path.GetRelativePath(Konfiguration.Wurzel, pfad).Replace('\\', '/');

    /// <summary>Hält vor jedem Testlauf Version, Konfiguration und Umgebung fest (RB-06, TK 5.3, LO-03).</summary>
    public static async Task<JsonObject> UmgebungFesthalten()
    {
        using var http = Sitzung.NeuerClient(mitXTempus: false);
        async Task<(HttpResponseMessage R, byte[] Daten)> Laden(string url) { var r = await http.GetAsync(url); return (r, await r.Content.ReadAsByteArrayAsync()); }
        var index = await Laden("");
        var js = await Laden("tempus.js");
        var css = await Laden("tempus.css");
        static string Sha(byte[] b) => Convert.ToHexStringLower(SHA256.HashData(b))[..16];
        var jetzt = DateTimeOffset.Now;
        var zuerich = TimeZoneInfo.ConvertTime(jetzt, TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich"));
        var u = Json.O(new
        {
            lauf = jetzt.ToUniversalTime().ToString("o"),
            lauf_lokal = zuerich.ToString("dd.MM.yyyy, HH:mm:ss"),
            tester = Konfiguration.Tester,
            testobjekt = "Tempus · Zeiterfassung",
            version = "1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01)",
            url = Konfiguration.Url,
            server = index.R.Headers.Server.ToString(),
            index_last_modified = index.R.Content.Headers.LastModified?.ToString("R") ?? "",
            tempus_js_sha256 = Sha(js.Daten),
            tempus_css_sha256 = Sha(css.Daten),
            testrechner = $"{RuntimeInformation.OSDescription} {RuntimeInformation.OSArchitecture}, {RuntimeInformation.FrameworkDescription}",
            zeitzone = TimeZoneInfo.Local.Id,
        });
        var datei = Environment.GetEnvironmentVariable("TVZES_UMGEBUNG") is { Length: > 0 } d ? d : Path.Combine(Konfiguration.Ergebnisse, "umgebung.json");
        Directory.CreateDirectory(Path.GetDirectoryName(datei)!);
        File.WriteAllText(datei, Json.Text(u));
        return u;
    }

    /// <summary>Entfernt Zugangsdaten aus allen Text-Ergebnisdateien (Sicherheitsnetz vor jeder Weitergabe von ergebnisse/).</summary>
    public static int Schwaerzen()
    {
        // ohne .env gibt es nichts zu schwärzen
        if (Konfiguration.Geheimnisse() is not { Length: > 0 } geheim) return 0;
        var n = 0;
        if (!Directory.Exists(Konfiguration.Ergebnisse)) return 0;
        foreach (var p in Directory.EnumerateFiles(Konfiguration.Ergebnisse, "*", SearchOption.AllDirectories)
                     .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".json" or ".jsonl" or ".md" or ".csv" or ".txt" or ".log" or ".trx"))
        {
            var t = File.ReadAllText(p);
            var neu = geheim.Where(g => g.Length >= 4).Aggregate(t, (x, g) => x.Replace(g, "***"));
            if (neu != t) { File.WriteAllText(p, neu); n++; }
        }
        return n;
    }
}
