// Gemeinsame Prüfungen und Kurzformen für die Testfälle.
global using System.Text.Json.Nodes;
global using TvZes;
global using TvZes.Tests.Infrastruktur;
global using Xunit;
global using static TvZes.Datum;
global using static TvZes.Json;
global using static TvZes.Konfiguration;

namespace TvZes.Tests.Infrastruktur;

public static class Pruefhilfen
{
    public static int P1 => Projekte.P1;
    public static int P2 => Projekte.P2;
    public static int P3 => Projekte.P3;

    // FA-VA-06: Meldung deutsch, ohne technische Details
    const string Technisch = @"exception|stack|trace|sqlite|sql|null reference|at [A-Z]\w+\.|\bline \d+|System\.|HTTP \d{3}|undefined|NaN";

    /// <summary>Fehleingabe: HTTP 400, verständliche Meldung ohne Technik, auf Wunsch mit Anlass. Weich, damit alle Fälle protokolliert werden.</summary>
    public static string PruefeMeldung(this Fallkontext f, Antwort a, string? enthaelt = null)
    {
        f.Weich.Gleich(a.Status, 400, $"HTTP-Status für Fehleingabe (Antwort: {(a.Text.Length > 0 ? a.Text : "leer")})");
        var msg = a.Fehler;
        f.Weich.Groesser(msg.Length, 5, $"Fehlermeldung vorhanden (Antwort: «{a.Text}»)");
        f.Weich.PasstNicht(msg, Technisch, "keine technischen Angaben in der Meldung");
        if (enthaelt is not null) f.Weich.Passt(msg, enthaelt, "Meldung nennt den Anlass");
        return msg;
    }

    public static bool Erlaubt(Antwort r) => r.Status is 200 or 204;

    /// <summary>Probe, die nach der Berechtigungsprüfung an einer fachlichen Regel scheitert: 400 = erlaubt, 403 = verweigert.</summary>
    public static bool Autorisiert400(Antwort r) => r.Status == 400 || (r.Status != 403 && Erlaubt(r));

    /// <summary>Anzeigename der Testperson, wie ihn der Server führt (nicht fest im Test).</summary>
    public static string Name(this IEnumerable<JsonNode> leute, string tp) => leute.First(p => p.S("login") == Login(tp)).S("name")!;
    public static int Id(this IEnumerable<JsonNode> leute, string tp) => leute.FirstOrDefault(p => p.S("login") == Login(tp))?.I("id") ?? 0;

    public static async Task<JsonNode> Projektbericht(Sitzung s, string monat)
    {
        var r = await s.Get($"api/project-report?month={monat}");
        if (r.Status != 200 || r.Json is null) throw new InvalidOperationException($"Projektbericht {monat}: {r.Text}");
        return r.Json;
    }

    public static int Beitrag(JsonNode rep, int projektId, int personId) =>
        rep.L("projekte").FirstOrDefault(p => p.I("id") == projektId)?.L("beteiligte").FirstOrDefault(b => b.I("id") == personId)?.I("minuten") ?? 0;

    public static int ProjektSumme(JsonNode rep, int projektId) => rep.L("projekte").FirstOrDefault(p => p.I("id") == projektId)?.I("minuten") ?? 0;
}
