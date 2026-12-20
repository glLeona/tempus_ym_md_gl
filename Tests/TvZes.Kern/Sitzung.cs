// HTTP-Client für die Tempus-Testumgebung: Eingangsschutz (HTTP Basic), Tempus-Sitzung (Cookie) und Kopfzeile X-Tempus.
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace TvZes;

/// <summary>Antwort von Tempus: Status, Text, JSON (falls lesbar), Antwortzeit und Kopfzeilen (Namen klein geschrieben).</summary>
public sealed record Antwort(int Status, string Text, JsonNode? Json, double Ms, IReadOnlyDictionary<string, string> Kopf)
{
    public string Fehler => Json is JsonObject o ? o.S("error") : "";
    /// <summary>Kurzbeleg für das Ist-Ergebnis, z. B. «400 «Ende muss nach dem Beginn liegen.»».</summary>
    public string Beleg => Fehler.Length > 0 ? $"{Status} «{Fehler}»" : Status.ToString();
    public string? KopfWert(string name) => Kopf.TryGetValue(name.ToLowerInvariant(), out var v) ? v : null;
}

public sealed class Sitzung : IAsyncDisposable
{
    readonly CookieContainer kekse = new();
    readonly HttpClient http;
    HttpClient? ohneXTempus;
    public string Login { get; }
    public Antwort? LoginAntwort { get; private set; }

    Sitzung(string login, bool mitXTempus = true) { http = NeuerClient(mitXTempus, kekse); Login = login; }

    /// <summary>Neuer HTTP-Client mit Eingangsschutz, ohne Tempus-Sitzung.</summary>
    public static HttpClient NeuerClient(bool mitXTempus = true, CookieContainer? kekse = null)
    {
        var h = new HttpClientHandler { CookieContainer = kekse ?? new CookieContainer(), UseCookies = true };
        var c = new HttpClient(h) { BaseAddress = new Uri(Konfiguration.Url + "/"), Timeout = TimeSpan.FromSeconds(90) };
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Konfiguration.EingangBenutzer}:{Konfiguration.EingangPasswort}")));
        if (mitXTempus) c.DefaultRequestHeaders.Add("X-Tempus", "1");
        return c;
    }

    /// <summary>Nicht angemeldet: Eingangsschutz gesetzt, Tempus-Sitzung fehlt.</summary>
    public static Sitzung Anonym(bool mitXTempus = true) => new("(anonym)", mitXTempus);

    /// <summary>Meldet eine Testperson (TP-xx) oder einen Login an; wirft bei HTTP ≠ 204.</summary>
    public static async Task<Sitzung> An(string tpOderLogin, string? passwort = null)
    {
        var name = Konfiguration.Login(tpOderLogin);
        var s = new Sitzung(name);
        var r = await s.Post("api/login", new { login = name, password = passwort ?? Konfiguration.Passwort });
        if (r.Status != 204)
        {
            await s.DisposeAsync();
            throw new InvalidOperationException($"Anmeldung {name} fehlgeschlagen: HTTP {r.Status} {r.Text}");
        }
        s.LoginAntwort = r;
        return s;
    }

    /// <summary>Anmeldeversuch ohne Ausnahme (für Sperr- und Fehlertests).</summary>
    public Task<Antwort> Anmelden(string login, string passwort) => Post("api/login", new { login, password = passwort });

    /// <summary>Anfrage mit derselben Sitzung; ohneXTempus lässt die Anwendungskopfzeile weg (CSRF-Probe), kopf ergänzt Kopfzeilen.</summary>
    public async Task<Antwort> Senden(HttpMethod methode, string url, object? daten = null, IDictionary<string, string>? kopf = null, bool ohneXTempus = false)
    {
        var client = ohneXTempus ? (this.ohneXTempus ??= NeuerClient(false, kekse)) : http;
        using var anfrage = new HttpRequestMessage(methode, url.TrimStart('/'));
        if (daten is not null)
        {
            var body = daten as JsonNode ?? Json.O(daten);
            anfrage.Content = new StringContent(Json.Kompakt(body), Encoding.UTF8, "application/json");
        }
        if (kopf is not null)
            foreach (var (k, v) in kopf) anfrage.Headers.TryAddWithoutValidation(k, v);
        var uhr = Stopwatch.StartNew();
        using var r = await client.SendAsync(anfrage);
        var text = await r.Content.ReadAsStringAsync();
        uhr.Stop();
        JsonNode? json = null;
        try { if (text.Length > 0) json = JsonNode.Parse(text); } catch { /* keine JSON-Antwort */ }
        var kopfzeilen = r.Headers.Concat(r.Content.Headers)
            .GroupBy(h => h.Key.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => string.Join(g.Key == "set-cookie" ? "\n" : ", ", g.SelectMany(x => x.Value)));
        return new Antwort((int)r.StatusCode, text, json, uhr.Elapsed.TotalMilliseconds, kopfzeilen);
    }

    public Task<Antwort> Get(string url) => Senden(HttpMethod.Get, url);
    public Task<Antwort> Post(string url, object? daten = null) => Senden(HttpMethod.Post, url, daten ?? new JsonObject());
    public Task<Antwort> Put(string url, object? daten = null) => Senden(HttpMethod.Put, url, daten ?? new JsonObject());
    public Task<Antwort> Del(string url) => Senden(HttpMethod.Delete, url);

    /// <summary>GET /api/state (eigene Sicht oder mit person= die Sicht auf eine andere Person); wirft bei HTTP ≠ 200.</summary>
    public async Task<JsonNode> State(int? person = null, string? monat = null)
    {
        var q = new List<string>();
        if (person is not null) q.Add($"person={person}");
        if (monat is not null) q.Add($"month={monat}");
        var r = await Get("api/state" + (q.Count > 0 ? "?" + string.Join("&", q) : ""));
        if (r.Status != 200 || r.Json is null) throw new InvalidOperationException($"state {Login} person={person} month={monat}: HTTP {r.Status} {r.Text}");
        return r.Json;
    }

    public async Task<JsonNode> Ich() => (await State())["actor"]!;

    /// <summary>Neue Buchung; Pause 0 und leere Notiz, falls nicht angegeben.</summary>
    public Task<Antwort> Buchen(object buchung) => Post("api/entries", Json.O(new { pause = 0, note = "" }).Mit(buchung));

    public async Task Abmelden() { try { await Post("api/logout"); } catch { /* egal */ } await DisposeAsync(); }
    public ValueTask DisposeAsync() { http.Dispose(); ohneXTempus?.Dispose(); return ValueTask.CompletedTask; }
}
