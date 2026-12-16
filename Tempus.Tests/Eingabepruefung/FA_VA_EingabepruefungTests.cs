using System.Net.Http;
using Tempus.Tests.Infrastruktur;
using static Tempus.Tests.Infrastruktur.Testdaten;

namespace Tempus.Tests.Eingabepruefung;

/// <summary>
/// Testbereich TB-3 Eingabeprüfung und Fehlerbehandlung, Pflichtenheft TV-ZES Kapitel 6.1.2 (FA-VA).
/// Jeder Negativtest prüft drei Dinge: Die Eingabe wird abgelehnt, die Meldung nennt die Ursache
/// verständlich (FA-VA-06) und der Datenbestand ist vor und nach dem Fehlversuch identisch (FA-VA-07).
/// </summary>
[Trait("Testbereich", "TB-3")]
public class FA_VA_EingabepruefungTests(TempusServer server, ITestOutputHelper ausgabe) : IClassFixture<TempusServer>
{
    readonly Protokoll log = new(ausgabe, server);

    /// <summary>Führt eine ungültige Eingabe aus und prüft Meldung und unveränderten Datenbestand.</summary>
    async Task AbgelehntAsync(TempusClient person, string beschreibung, Func<Task<Antwort>> aktion, string ursache)
    {
        var vorher = await person.DatenbestandAsync(Monat);
        log.Schritt(beschreibung);
        var antwort = await aktion();
        var nachher = await person.DatenbestandAsync(Monat);
        log.Ist($"{antwort}; Datenbestand {(vorher == nachher ? "unverändert" : "VERÄNDERT")}");
        Meldung.IstVerstaendlich(antwort, ursache);
        Assert.Equal(vorher, nachher);
    }

    [Theory(DisplayName = "TF-VA-01 [FA-VA-01 · Prio 1] Fehlendes Pflichtfeld verhindert das Speichern")]
    [Trait("Anforderung", "FA-VA-01")]
    [InlineData("Datum", null, "08:00", "12:00", Kundenportal, "Datum")]
    [InlineData("Projekt", Montag, "08:00", "12:00", 0, "Projekt")]
    [InlineData("Beginn", Montag, null, "12:00", Kundenportal, "Zeit")]
    [InlineData("Ende", Montag, "08:00", null, Kundenportal, "Zeit")]
    public async Task PflichtfeldFehlt(string feld, string? tag, string? von, string? bis, int projekt, string ursache)
    {
        using var team10 = await server.AnmeldenAsync("team10");
        await AbgelehntAsync(team10, $"Buchung ohne {feld} speichern", () => team10.BuchenAsync(tag, von, bis, 0, projekt), ursache);
        Assert.Empty(await team10.BuchungenAsync(Monat));
    }

    [Theory(DisplayName = "TF-VA-02 [FA-VA-02 · Prio 1] Ende vor oder gleich Beginn wird abgelehnt (Grenzwerte)")]
    [Trait("Anforderung", "FA-VA-02")]
    [InlineData("08:00", "08:00")]
    [InlineData("08:00", "07:59")]
    public async Task EndeNichtNachBeginn(string von, string bis)
    {
        using var team11 = await server.AnmeldenAsync("team11");
        await AbgelehntAsync(team11, $"Buchung {von}–{bis} speichern", () => team11.BuchenAsync(Montag, von, bis, 0, Kundenportal), "Ende");
        Assert.Empty(await team11.BuchungenAsync(Monat));
    }

    [Fact(DisplayName = "TF-VA-03 [FA-VA-02 · Prio 1] Grenzwert 08:00–08:01 wird mit Dauer 1 Minute gespeichert")]
    [Trait("Anforderung", "FA-VA-02")]
    public async Task EineMinuteGueltig()
    {
        using var team12 = await server.AnmeldenAsync("team12");
        log.Schritt("Buchung 08:00–08:01 speichern");
        var antwort = await team12.BuchenAsync(Montag, "08:00", "08:01", 0, Kundenportal);
        var b = Assert.Single(await team12.BuchungenAsync(Monat));
        log.Ist($"{antwort}; Dauer {b.Netto} min");
        Assert.Equal(204, antwort.Status);
        Assert.Equal(1, b.Netto);
    }

    [Fact(DisplayName = "TF-VA-04 [FA-VA-03 · Prio 1] Überschneidung 09:30–11:00 mit 08:00–10:00 wird abgelehnt, angrenzend 10:00–11:00 gespeichert")]
    [Trait("Anforderung", "FA-VA-03")]
    public async Task Ueberschneidung()
    {
        using var team13 = await server.AnmeldenAsync("team13");
        log.Schritt("Vorhanden: 08:00–10:00");
        Assert.Equal(204, (await team13.BuchenAsync(Dienstag, "08:00", "10:00", 0, Kundenportal)).Status);

        await AbgelehntAsync(team13, "Neuer Eintrag 09:30–11:00", () => team13.BuchenAsync(Dienstag, "09:30", "11:00", 0, BetriebSupport), "überschneidet");

        log.Schritt("Angrenzender Eintrag 10:00–11:00");
        var angrenzend = await team13.BuchenAsync(Dienstag, "10:00", "11:00", 0, BetriebSupport);
        log.Ist(angrenzend.ToString());
        Assert.Equal(204, angrenzend.Status);
        Assert.Equal(2, (await team13.BuchungenAsync(Monat)).Length);
    }

    [Theory(DisplayName = "TF-VA-05 [FA-VA-04 · Prio 1] Ungültiges Datumsformat wird abgelehnt")]
    [Trait("Anforderung", "FA-VA-04")]
    [InlineData("2026-02-31")]
    [InlineData("31.02.2026")]
    [InlineData("2026-13-01")]
    [InlineData("abc")]
    public async Task UngueltigesDatum(string tag)
    {
        using var team14 = await server.AnmeldenAsync("team14");
        await AbgelehntAsync(team14, $"Buchung mit Datum «{tag}»", () => team14.BuchenAsync(tag, "08:00", "12:00", 0, Kundenportal), "Datum");
    }

    [Theory(DisplayName = "TF-VA-06 [FA-VA-04 · Prio 1] Ungültiges Uhrzeitformat wird abgelehnt")]
    [Trait("Anforderung", "FA-VA-04")]
    [InlineData("08:00", "24:60")]
    [InlineData("08:00", "25:00")]
    [InlineData("ab:cd", "12:00")]
    [InlineData("8 Uhr", "12:00")]
    public async Task UngueltigeUhrzeit(string von, string bis)
    {
        using var team15 = await server.AnmeldenAsync("team15");
        await AbgelehntAsync(team15, $"Buchung {von}–{bis}", () => team15.BuchenAsync(Montag, von, bis, 0, Kundenportal), "HH:mm");
    }

    [Fact(DisplayName = "TF-VA-07 [FA-VA-05 · Prio 2] Arbeitszeit für morgen wird abgelehnt, Ferien im nächsten Monat werden gespeichert")]
    [Trait("Anforderung", "FA-VA-05")]
    public async Task ZukunftArbeitszeitUndAbwesenheit()
    {
        using var team16 = await server.AnmeldenAsync("team16");
        await AbgelehntAsync(team16, $"Arbeitszeit für morgen ({Morgen})", () => team16.BuchenAsync(Morgen, "08:00", "12:00", 0, Kundenportal), "Zeitraum");

        log.Schritt($"Ferientag {ErsterTagNaechsterMonat} beantragen");
        var ferien = await team16.AbwesenheitBeantragenAsync(ErsterTagNaechsterMonat, ErsterTagNaechsterMonat, "Ferien");
        var gespeichert = (await team16.ZustandAsync(Monat)).GetProperty("absences").EnumerateArray()
            .Any(a => a.GetProperty("von").GetString() == ErsterTagNaechsterMonat && a.GetProperty("kind").GetString() == "Ferien");
        log.Ist($"Ferien: {ferien}; in der Abwesenheitsliste: {gespeichert}");
        Assert.Equal(204, ferien.Status);
        Assert.True(gespeichert);
    }

    [Fact(DisplayName = "TF-VA-08 [FA-VA-07 · Prio 1] Fehlgeschlagene Korrekturen lassen bestehende Buchungen unverändert")]
    [Trait("Anforderung", "FA-VA-07")]
    public async Task BestehendeDatenBleibenErhalten()
    {
        using var team17 = await server.AnmeldenAsync("team17");
        log.Schritt("Ausgangslage: zwei Buchungen 08:00–12:00 und 13:00–17:00");
        Assert.Equal(204, (await team17.BuchenAsync(Donnerstag, "08:00", "12:00", 0, Kundenportal, "Vormittag")).Status);
        Assert.Equal(204, (await team17.BuchenAsync(Donnerstag, "13:00", "17:00", 0, BetriebSupport, "Nachmittag")).Status);
        var vormittag = (await team17.BuchungenAsync(Monat)).Single(b => b.Note == "Vormittag").Id;

        await AbgelehntAsync(team17, "Vormittag auf 11:00–14:00 ändern (Überschneidung mit Nachmittag)",
            () => team17.AendernAsync(vormittag, Donnerstag, "11:00", "14:00", 0, Kundenportal, "Vormittag"), "überschneidet");
        await AbgelehntAsync(team17, "Vormittag mit Ende 25:00 ändern",
            () => team17.AendernAsync(vormittag, Donnerstag, "08:00", "25:00", 0, Kundenportal, "Vormittag"), "HH:mm");
        await AbgelehntAsync(team17, "Vormittag auf ein nicht bestehendes Projekt ändern",
            () => team17.AendernAsync(vormittag, Donnerstag, "08:00", "12:00", 0, 999, "Vormittag"), "Projekt");
        await AbgelehntAsync(team17, "Nicht vorhandene Buchung löschen",
            () => team17.LoeschenAsync(999999), "Buchung");

        Assert.Equal(2, (await team17.BuchungenAsync(Monat)).Length);
    }
}
