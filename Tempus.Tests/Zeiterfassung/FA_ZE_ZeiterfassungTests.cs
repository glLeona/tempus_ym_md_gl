using Tempus.Tests.Infrastruktur;
using static Tempus.Tests.Infrastruktur.Testdaten;

namespace Tempus.Tests.Zeiterfassung;

/// <summary>
/// Testbereich TB-3 Zeiterfassung, Pflichtenheft TV-ZES Kapitel 6.1.1 (FA-ZE).
/// Zugriff über die HTTP-Schnittstelle der Oberfläche mit eigenen Testkonten (Rolle Mitarbeitende, R-MA).
/// </summary>
[Trait("Testbereich", "TB-3")]
public class FA_ZE_ZeiterfassungTests(TempusServer server, ITestOutputHelper ausgabe) : IClassFixture<TempusServer>
{
    readonly Protokoll log = new(ausgabe, server);

    [Fact(DisplayName = "TF-ZE-01 [FA-ZE-01 · Prio 1] Erfasste Arbeitszeit erscheint mit identischen Werten, Dauer = Ende − Beginn")]
    [Trait("Anforderung", "FA-ZE-01")]
    public async Task ArbeitszeitErfassen()
    {
        using var team01 = await server.AnmeldenAsync("team01");
        log.Schritt($"team01 bucht {Montag}, Kundenportal, 08:00–12:15, ohne Pause, Bemerkung «Workshop Kunde A»");
        var antwort = await team01.BuchenAsync(Montag, "08:00", "12:15", 0, Kundenportal, "Workshop Kunde A");
        log.Ist($"Speichern: {antwort}");
        Assert.Equal(204, antwort.Status);

        var b = Assert.Single(await team01.BuchungenAsync(Monat));
        log.Ist($"Journal: {b.Day} {b.FromMin}–{b.ToMin} min, Projekt {b.Project}, «{b.Note}», Dauer {b.Netto} min");
        Assert.Equal(Montag, b.Day);
        Assert.Equal(Kundenportal, b.ProjectId);
        Assert.Equal(Minuten("08:00"), b.FromMin);
        Assert.Equal(Minuten("12:15"), b.ToMin);
        Assert.Equal("Workshop Kunde A", b.Note);
        Assert.Equal(255, b.Netto);
    }

    [Fact(DisplayName = "TF-ZE-02 [FA-ZE-01 · Prio 1] Gespeicherte Buchung bleibt nach Abmelden und Neustart des Servers unverändert erhalten")]
    [Trait("Anforderung", "FA-ZE-01")]
    public async Task BuchungBleibtGespeichert()
    {
        using (var vorher = await server.AnmeldenAsync("team02"))
        {
            log.Schritt($"team02 bucht {Dienstag}, Betrieb & Support, 13:00–17:30");
            Assert.Equal(204, (await vorher.BuchenAsync(Dienstag, "13:00", "17:30", 0, BetriebSupport, "Support-Ticket 4711")).Status);
            await vorher.AbmeldenAsync();
        }
        log.Schritt("Abmelden, Tempus beenden und mit demselben Datenordner neu starten, erneut anmelden");
        await server.NeustartenAsync();

        using var nachher = await server.AnmeldenAsync("team02");
        var b = Assert.Single(await nachher.BuchungenAsync(Monat));
        log.Ist($"Nach Neustart: {b.Day} {b.FromMin}–{b.ToMin} min, {b.Project}, «{b.Note}»");
        Assert.Equal((Dienstag, Minuten("13:00"), Minuten("17:30"), BetriebSupport, "Support-Ticket 4711"), (b.Day, b.FromMin, b.ToMin, b.ProjectId, b.Note));
    }

    [Fact(DisplayName = "TF-ZE-03 [FA-ZE-02 · Prio 1] Drei Einträge auf drei Projekte am selben Tag, Tagestotal = Summe der Einträge")]
    [Trait("Anforderung", "FA-ZE-02")]
    public async Task MehrereProjekteProTag()
    {
        using var team03 = await server.AnmeldenAsync("team03");
        log.Schritt($"team03 bucht am {Mittwoch}: 08:00–10:00 Kundenportal, 10:00–12:30 Betrieb & Support, 13:15–16:00 Weiterbildung");
        Assert.Equal(204, (await team03.BuchenAsync(Mittwoch, "08:00", "10:00", 0, Kundenportal)).Status);
        Assert.Equal(204, (await team03.BuchenAsync(Mittwoch, "10:00", "12:30", 0, BetriebSupport)).Status);
        Assert.Equal(204, (await team03.BuchenAsync(Mittwoch, "13:15", "16:00", 0, Weiterbildung)).Status);

        var zustand = await team03.ZustandAsync(Monat);
        var buchungen = await team03.BuchungenAsync(Monat);
        var tag = zustand.GetProperty("days").EnumerateArray().Single(d => d.GetProperty("day").GetString() == Mittwoch);
        log.Ist($"{buchungen.Length} Einträge, Projekte {string.Join(", ", buchungen.Select(x => x.Project))}, Tagestotal {tag.GetProperty("arbeit").GetInt32()} min");

        Assert.Equal(3, buchungen.Length);
        Assert.Equal(3, buchungen.Select(x => x.ProjectId).Distinct().Count());
        Assert.Equal(120 + 150 + 165, tag.GetProperty("arbeit").GetInt32());
    }

    [Fact(DisplayName = "TF-ZE-04 [FA-ZE-04 · Prio 1] Eigene Buchung ändern: Tages-, Monats- und Projektsummen sind sofort nachgeführt")]
    [Trait("Anforderung", "FA-ZE-04")]
    public async Task EigeneBuchungAendern()
    {
        using var team05 = await server.AnmeldenAsync("team05");
        Assert.Equal(204, (await team05.BuchenAsync(Montag, "08:00", "12:00", 0, Kundenportal, "vorher")).Status);
        var id = Assert.Single(await team05.BuchungenAsync(Monat)).Id;

        log.Schritt("Buchung 08:00–12:00 Kundenportal ändern auf 07:30–12:30 Betrieb & Support");
        var antwort = await team05.AendernAsync(id, Montag, "07:30", "12:30", 0, BetriebSupport, "nachher");
        log.Ist($"Ändern: {antwort}");
        Assert.Equal(204, antwort.Status);

        var zustand = await team05.ZustandAsync(Monat);
        var b = Assert.Single(await team05.BuchungenAsync(Monat));
        var tag = zustand.GetProperty("days").EnumerateArray().Single(d => d.GetProperty("day").GetString() == Montag).GetProperty("arbeit").GetInt32();
        var monat = zustand.GetProperty("summary").GetProperty("actual").GetInt32();
        var projekte = zustand.GetProperty("stats").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("minutes").GetInt32());
        log.Ist($"Buchung {b.FromMin}–{b.ToMin} {b.Project}; Tag {tag} min, Monat {monat} min, Projekte {string.Join(", ", projekte)}");

        Assert.Equal((id, Minuten("07:30"), Minuten("12:30"), BetriebSupport, "nachher"), (b.Id, b.FromMin, b.ToMin, b.ProjectId, b.Note));
        Assert.Equal(300, tag);
        Assert.Equal(300, monat);
        Assert.Equal(new Dictionary<string, int> { ["Betrieb & Support"] = 300 }, projekte);
    }

    [Fact(DisplayName = "TF-ZE-05 [FA-ZE-04 · Prio 1] Eigene Buchung löschen: nur diese verschwindet, Summen sind sofort nachgeführt")]
    [Trait("Anforderung", "FA-ZE-04")]
    public async Task EigeneBuchungLoeschen()
    {
        using var team06 = await server.AnmeldenAsync("team06");
        Assert.Equal(204, (await team06.BuchenAsync(Montag, "08:00", "12:00", 0, Kundenportal, "bleibt")).Status);
        Assert.Equal(204, (await team06.BuchenAsync(Montag, "13:00", "15:00", 0, Weiterbildung, "wird gelöscht")).Status);
        var loeschen = (await team06.BuchungenAsync(Monat)).Single(b => b.Note == "wird gelöscht").Id;

        log.Schritt("Buchung 13:00–15:00 Weiterbildung löschen");
        var antwort = await team06.LoeschenAsync(loeschen);
        log.Ist($"Löschen: {antwort}");
        Assert.Equal(204, antwort.Status);

        var zustand = await team06.ZustandAsync(Monat);
        var rest = Assert.Single(await team06.BuchungenAsync(Monat));
        var monat = zustand.GetProperty("summary").GetProperty("actual").GetInt32();
        var projekte = zustand.GetProperty("stats").EnumerateArray().Select(p => p.GetProperty("name").GetString()!).ToArray();
        log.Ist($"Verbleibend «{rest.Note}», Monat {monat} min, Projekte {string.Join(", ", projekte)}");

        Assert.Equal("bleibt", rest.Note);
        Assert.Equal(240, monat);
        Assert.Equal(["Kundenportal"], projekte);
    }

    [Fact(DisplayName = "TF-ZE-06 [FA-ZE-05 · Prio 1] Nach dem Monatsabschluss durch das Personalbüro sind Ändern, Löschen und Erfassen gesperrt, die Daten bleiben unverändert")]
    [Trait("Anforderung", "FA-ZE-05")]
    public async Task AbgeschlossenerMonatGesperrt()
    {
        using var team07 = await server.AnmeldenAsync("team07");
        using var hr = await server.AnmeldenAsync("hr");
        var person = await team07.PersonIdAsync();

        log.Schritt("hr schliesst Oktober und November 2026 für team07 ab");
        Assert.Equal(204, (await hr.MonatAbschliessenAsync(person, Oktober)).Status);
        Assert.Equal(204, (await hr.MonatAbschliessenAsync(person, November)).Status);
        var zustand = await team07.ZustandAsync(November);
        Assert.True(zustand.GetProperty("closed").GetBoolean(), "November ist nicht als abgeschlossen markiert.");

        var vorher = await team07.DatenbestandAsync(November);
        var demo = (await team07.BuchungenAsync(November))[0];
        log.Schritt($"team07 versucht, die Demobuchung vom {demo.Day} zu ändern und zu löschen und am 26.11.2026 neu zu buchen");
        var aendern = await team07.AendernAsync(demo.Id, demo.Day, "09:00", "12:00", 0, demo.ProjectId);
        var loeschen = await team07.LoeschenAsync(demo.Id);
        var neu = await team07.BuchenAsync("2026-11-26", "08:00", "12:00", 0, Kundenportal);
        log.Ist($"Ändern: {aendern}; Löschen: {loeschen}; Neu: {neu}");

        Meldung.IstVerstaendlich(aendern, "abgeschlossen");
        Meldung.IstVerstaendlich(loeschen, "abgeschlossen");
        Meldung.IstVerstaendlich(neu, "abgeschlossen");
        Assert.Equal(vorher, await team07.DatenbestandAsync(November));

        log.Schritt("Gegenprobe: Dezember ist offen, Buchung möglich");
        Assert.Equal(204, (await team07.BuchenAsync(Montag, "08:00", "12:00", 0, Kundenportal)).Status);
    }
}
