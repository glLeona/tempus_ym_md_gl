// Konfiguration der TV-ZES-Tests: Zugangsdaten aus der Datei .env (Vorlage .env.example), Testdaten aus testdaten/*.json.
// Zugangsdaten stehen nie im Code und werden nie in Ergebnisdateien geschrieben.
using System.Text.Json.Nodes;

namespace TvZes;

public static class Konfiguration
{
    /// <summary>Ordner Tests/ (enthält testdaten/, ergebnisse/, berichte/ und .env).</summary>
    public static string Wurzel { get; } = WurzelSuchen();

    // Zugangsdaten werden erst geprüft, wenn sie gebraucht werden: Protokoll und Schwärzen laufen auch ohne .env.
    public static string Url => Pflicht("TEMPUS_URL").TrimEnd('/');
    public static string EingangBenutzer => Pflicht("TEMPUS_EINGANG_BENUTZER");
    public static string EingangPasswort => Pflicht("TEMPUS_EINGANG_PASSWORT");
    public static string Passwort => Pflicht("TEMPUS_PASSWORT");
    public static string Tester => Environment.GetEnvironmentVariable("TESTER") ?? "unbekannt";

    /// <summary>Ablage der Ergebnisse; der Nachtest leitet sie mit TVZES_OUT in einen eigenen Ordner um.</summary>
    public static string Ergebnisse => Environment.GetEnvironmentVariable("TVZES_OUT") is { Length: > 0 } o ? o : Path.Combine(Wurzel, "ergebnisse");

    public static JsonNode Personen { get; }
    public static JsonNode Referenz { get; }

    static Konfiguration()
    {
        var datei = Path.Combine(Wurzel, ".env");
        if (File.Exists(datei))
            foreach (var zeile in File.ReadAllLines(datei))
            {
                var t = zeile.Trim();
                if (t.Length == 0 || t.StartsWith('#') || !t.Contains('=')) continue;
                var k = t[..t.IndexOf('=')].Trim();
                var v = t[(t.IndexOf('=') + 1)..].Trim();
                if (Environment.GetEnvironmentVariable(k) is null) Environment.SetEnvironmentVariable(k, v);
            }
        Personen = Testdatei("testpersonen.json");
        Referenz = Testdatei("referenzwerte.json");
    }

    /// <summary>Alle gesetzten Zugangsdaten samt Basic-Auth-Token, zum Schwärzen von Ergebnisdateien.</summary>
    public static string[] Geheimnisse()
    {
        string W(string k) => Environment.GetEnvironmentVariable(k) ?? "";
        var (benutzer, eingang, passwort) = (W("TEMPUS_EINGANG_BENUTZER"), W("TEMPUS_EINGANG_PASSWORT"), W("TEMPUS_PASSWORT"));
        var liste = new List<string> { passwort, eingang, benutzer };
        if (benutzer.Length > 0 && eingang.Length > 0) liste.Add(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{benutzer}:{eingang}")));
        return [.. liste.Where(x => x.Length > 0)];
    }

    static string Pflicht(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } wert ? wert
        : throw new InvalidOperationException($"In .env fehlt {name} (Vorlage: .env.example)");

    public static JsonNode Testdatei(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(Wurzel, "testdaten", name)))!;

    /// <summary>Login einer Testperson (TP-xx) oder direkt ein Login-Name.</summary>
    public static string Login(string tpOderLogin) =>
        Personen["testpersonen"]?[tpOderLogin]?["login"]?.GetValue<string>() ?? tpOderLogin;

    public static JsonNode Ref(string testfall) => Referenz[testfall] ?? throw new KeyNotFoundException($"Referenzwert {testfall} fehlt in testdaten/referenzwerte.json");

    static string WurzelSuchen()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "testdaten")) && File.Exists(Path.Combine(d.FullName, ".env.example"))) return d.FullName;
        throw new DirectoryNotFoundException("Ordner Tests/ mit testdaten/ und .env.example nicht gefunden.");
    }
}
