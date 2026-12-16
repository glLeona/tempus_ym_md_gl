using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Tempus.Tests.Infrastruktur;

/// <summary>Antwort des Servers: HTTP-Status, Fehlermeldung (falls vorhanden), Inhalt und gemessene Antwortzeit.</summary>
public record Antwort(int Status, string? Fehler, JsonElement? Daten, TimeSpan Dauer)
{
    public override string ToString() => $"HTTP {Status}{(Fehler is null ? "" : $" «{Fehler}»")} in {Dauer.TotalMilliseconds:0} ms";
}

/// <summary>Arbeitszeitbuchung, wie sie Tempus im Journal zurückgibt.</summary>
public record Eintrag(int Id, string Day, int FromMin, int ToMin, int Pause, int ProjectId, string Project, string Note)
{
    public int Netto => ToMin - FromMin - Pause;
}

/// <summary>
/// Greift wie der Browser auf Tempus zu: eigene Sitzung (Cookie), Kopfzeile X-Tempus und JSON.
/// Jede Instanz entspricht einer angemeldeten Person an einem Gerät.
/// </summary>
public sealed class TempusClient(Uri basis) : IDisposable
{
    static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;
    readonly HttpClient http = Erstellen(basis);

    static HttpClient Erstellen(Uri basis)
    {
        var c = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), UseCookies = true }) { BaseAddress = basis };
        c.DefaultRequestHeaders.Add("X-Tempus", "1");
        return c;
    }

    public async Task<Antwort> SendenAsync(HttpMethod methode, string pfad, object? daten = null)
    {
        using var anfrage = new HttpRequestMessage(methode, "api/" + pfad);
        if (daten != null) anfrage.Content = JsonContent.Create(daten, options: Json);
        var uhr = Stopwatch.StartNew();
        using var antwort = await http.SendAsync(anfrage);
        var text = await antwort.Content.ReadAsStringAsync();
        uhr.Stop();
        JsonElement? inhalt = null;
        string? fehler = null;
        if (text.Length > 0 && antwort.Content.Headers.ContentType?.MediaType == "application/json")
        {
            inhalt = JsonDocument.Parse(text).RootElement.Clone();
            if (inhalt.Value.ValueKind == JsonValueKind.Object && inhalt.Value.TryGetProperty("error", out var e)) fehler = e.GetString();
        }
        return new Antwort((int)antwort.StatusCode, fehler, inhalt, uhr.Elapsed);
    }

    public Task<Antwort> AnmeldenAsync(string login, string passwort = Testdaten.Passwort) =>
        SendenAsync(HttpMethod.Post, "login", new { login, password = passwort });

    public Task<Antwort> AbmeldenAsync() => SendenAsync(HttpMethod.Post, "logout");

    /// <summary>Neue Arbeitszeit buchen (Formular «Zeit erfassen»).</summary>
    public Task<Antwort> BuchenAsync(string? tag, string? von, string? bis, int pause, int projekt, string? notiz = "") =>
        SendenAsync(HttpMethod.Post, "entries", new { day = tag, from = von, to = bis, pause, projectId = projekt, note = notiz });

    /// <summary>Bestehende Buchung ändern (Formular «Buchung ändern»).</summary>
    public Task<Antwort> AendernAsync(int id, string tag, string von, string bis, int pause, int projekt, string notiz = "") =>
        SendenAsync(HttpMethod.Put, $"entries/{id}", new { day = tag, from = von, to = bis, pause, projectId = projekt, note = notiz });

    public Task<Antwort> LoeschenAsync(int id) => SendenAsync(HttpMethod.Delete, $"entries/{id}");

    public Task<Antwort> AbwesenheitBeantragenAsync(string von, string bis, string art, string notiz = "") =>
        SendenAsync(HttpMethod.Post, "absences", new { von, bis, kind = art, note = notiz });

    /// <summary>Monat einer Person abschliessen oder wieder öffnen (nur HR/Administration).</summary>
    public Task<Antwort> MonatAbschliessenAsync(int person, string monat, bool abschliessen = true) =>
        SendenAsync(HttpMethod.Post, $"people/{person}/close", new { month = monat, closed = abschliessen });

    /// <summary>Gesamter Zustand der Ansicht (Journal, Tageswerte, Summen, Projektstunden) für Person und Monat.</summary>
    public async Task<JsonElement> ZustandAsync(string monat, int? person = null)
    {
        var a = await SendenAsync(HttpMethod.Get, $"state?month={monat}" + (person is null ? "" : $"&person={person}"));
        if (a.Status != 200) throw new InvalidOperationException($"Zustand nicht lesbar: {a}");
        return a.Daten!.Value;
    }

    public async Task<Eintrag[]> BuchungenAsync(string monat, int? person = null) =>
        (await ZustandAsync(monat, person)).GetProperty("entries").Deserialize<Eintrag[]>(Json)!;

    /// <summary>Unveränderlicher Abzug von Journal, Tageswerten und Summen, um den Datenbestand vor und nach einer Aktion zu vergleichen.</summary>
    public async Task<string> DatenbestandAsync(string monat)
    {
        var s = await ZustandAsync(monat);
        return string.Join("\n", s.GetProperty("entries").GetRawText(), s.GetProperty("days").GetRawText(), s.GetProperty("summary").GetRawText(), s.GetProperty("stats").GetRawText());
    }

    public async Task<int> PersonIdAsync() => (await ZustandAsync(Testdaten.Monat)).GetProperty("actor").GetProperty("id").GetInt32();

    public void Dispose() => http.Dispose();
}
