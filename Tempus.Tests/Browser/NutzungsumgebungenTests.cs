using Microsoft.Playwright;
using Tempus.Tests.Infrastruktur;
using static Microsoft.Playwright.Assertions;
using static Tempus.Tests.Infrastruktur.Testdaten;

namespace Tempus.Tests.Browser;

/// <summary>
/// Testbereich TB-3 im Browser: Zeiterfassung aus Anwendersicht in den drei Nutzungsumgebungen
/// Büro, Homeoffice und unterwegs (NFA-KO-01, NFA-KO-02, NFA-ZU-03, FA-VA-07).
/// Die Netzanbindung über VPN ist nicht Teil der Testumgebung, geprüft werden Gerät und Browser.
/// </summary>
[Trait("Testbereich", "TB-3")]
[Trait("Art", "Browser")]
public class NutzungsumgebungenTests(TempusServer server, BrowserFixture browser, ITestOutputHelper ausgabe)
    : IClassFixture<TempusServer>, IClassFixture<BrowserFixture>
{
    readonly Protokoll log = new(ausgabe, server);

    async Task<(IBrowser, Oberflaeche)> StartenAsync(Geraet g, string login)
    {
        var (b, seite) = await browser.OeffnenAsync(g);
        log.Schritt($"Gerät {g} ({b.Version}), Anmeldung als {login}");
        var ui = new Oberflaeche(seite, server.Adresse);
        await ui.AnmeldenAsync(login);
        await ui.JournalOeffnenAsync(Monat);
        return (b, ui);
    }

    [Theory(DisplayName = "TF-KO-01 [FA-ZE-01, FA-ZE-04, NFA-KO-01 · Prio 1] Arbeitszeit im Browser erfassen und ändern, bleibt nach Neuladen gespeichert")]
    [Trait("Anforderung", "NFA-KO-01")]
    [InlineData("Büro", "team20")]
    [InlineData("Homeoffice", "team21")]
    [InlineData("Unterwegs", "team22")]
    public async Task ErfassenUndAendern(string umgebung, string login)
    {
        var (b, ui) = await StartenAsync(Geraet.Nach(umgebung), login);
        await using var _ = b;
        var notiz = $"Erfasst {umgebung}";

        log.Schritt($"Zeit erfassen: {Montag}, Kundenportal, 08:00–12:15, 15 min Pause, «{notiz}»");
        await ui.ZeitErfassenAsync(Montag, Kundenportal, "08:00", "12:15", 15, notiz);
        await Expect(ui.Hinweis).ToHaveTextAsync("Änderung gespeichert.");
        await Expect(ui.Zeile(notiz)).ToContainTextAsync("08:00");
        await Expect(ui.Zeile(notiz)).ToContainTextAsync("12:15");
        await Expect(ui.Zeile(notiz)).ToContainTextAsync("4:00");

        log.Schritt("Buchung über «Ändern» auf Ende 12:45 korrigieren");
        await ui.Zeile(notiz).GetByRole(AriaRole.Button, new() { Name = "Ändern" }).ClickAsync();
        await ui.Seite.Locator("#editor input[name=to]").FillAsync("12:45");
        await ui.Seite.Locator("#submit").ClickAsync();
        await Expect(ui.Zeile(notiz)).ToContainTextAsync("12:45");

        log.Schritt("Seite neu laden (F5) und Journal erneut öffnen");
        await ui.Seite.ReloadAsync();
        await ui.JournalOeffnenAsync(Monat);
        var zeile = await ui.Zeile(notiz).InnerTextAsync();
        log.Ist($"Journalzeile nach Neuladen: {zeile.Replace('\t', ' ')}");
        await Expect(ui.Zeile(notiz)).ToHaveCountAsync(1);
        await Expect(ui.Zeile(notiz)).ToContainTextAsync("12:45");
        await Expect(ui.Zeile(notiz)).ToContainTextAsync("4:30");
    }

    [Fact(DisplayName = "TF-KO-02 [NFA-KO-02 · Prio 1] Ab 360 px Breite sind alle Bedienelemente ohne horizontales Scrollen sichtbar")]
    [Trait("Anforderung", "NFA-KO-02")]
    public async Task ResponsiveDesign()
    {
        var (b, ui) = await StartenAsync(Geraet.Unterwegs with { Breite = 360, Hoehe = 740 }, "team23");
        await using var _ = b;
        foreach (var (name, id) in new[] { ("Übersicht", "0"), ("Arbeitszeiten", "1"), ("Abwesenheiten", "2"), ("Monatsauswertung", "3") })
        {
            await ui.Seite.Locator($"nav [data-action=tab][data-id='{id}']").ClickAsync();
            await ui.Seite.Locator(".heading h1", new() { HasText = name }).WaitForAsync();
            var breite = await ui.Seite.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, window.innerWidth]");
            log.Ist($"{name}: Seitenbreite {breite[0]} px bei {breite[1]} px Bildschirm");
            Assert.True(breite[0] <= breite[1], $"{name}: horizontales Scrollen nötig ({breite[0]} px > {breite[1]} px).");
        }
    }

    [Fact(DisplayName = "TF-ZU-01 [NFA-ZU-03, FA-VA-06 · Prio 1] Funkloch beim Speichern: verständliche Meldung, Eingaben bleiben, kein Teil- oder Doppeleintrag")]
    [Trait("Anforderung", "NFA-ZU-03")]
    public async Task VerbindungsabbruchBeimSpeichern()
    {
        var (b, ui) = await StartenAsync(Geraet.Unterwegs, "team24");
        await using var _ = b;
        const string notiz = "Funkloch-Test";

        log.Schritt("Formular ausfüllen, Verbindung trennen (Flugmodus), Speichern klicken");
        await ui.Seite.GetByRole(AriaRole.Button, new() { Name = "Zeit erfassen" }).ClickAsync();
        await ui.FormularAusfuellenAsync(Dienstag, BetriebSupport, "09:00", "11:30", 0, notiz);
        var vorher = await ui.FormularwerteAsync();
        await ui.Seite.Context.SetOfflineAsync(true);
        await ui.Seite.Locator("#submit").ClickAsync();
        await Expect(ui.Formularfehler).Not.ToBeEmptyAsync();
        var meldung = await ui.Formularfehler.InnerTextAsync();
        var nachher = await ui.FormularwerteAsync();
        log.Ist($"Meldung «{meldung}»; Formular {(vorher.SequenceEqual(nachher) ? "unverändert befüllt" : "VERÄNDERT")}");

        log.Schritt("Verbindung wiederherstellen und Journal neu laden");
        await ui.Seite.Context.SetOfflineAsync(false);
        await ui.Seite.ReloadAsync();
        await ui.JournalOeffnenAsync(Monat);
        var anzahl = await ui.Zeile(notiz).CountAsync();
        log.Ist($"Einträge «{notiz}» nach Wiederverbindung: {anzahl}");

        Assert.Equal(vorher, nachher);
        Assert.Equal(0, anzahl);
        Assert.True(System.Text.RegularExpressions.Regex.IsMatch(meldung, "Verbindung|Netz|offline", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
            $"Abweichung zu FA-VA-06: Die Meldung «{meldung}» nennt den Verbindungsabbruch nicht verständlich auf Deutsch.");
    }

    [Fact(DisplayName = "TF-VA-09 [FA-VA-07, FA-VA-06 · Prio 1] Bei abgelehnter Eingabe bleiben die Werte im Formular, die Meldung nennt die Ursache")]
    [Trait("Anforderung", "FA-VA-07")]
    public async Task FormularBleibtBeiFehler()
    {
        var (b, ui) = await StartenAsync(Geraet.Buero, "team25");
        await using var _ = b;
        log.Schritt("Vorhanden: 08:00–10:00");
        await ui.ZeitErfassenAsync(Mittwoch, Kundenportal, "08:00", "10:00", 0, "bestehend");
        await Expect(ui.Zeile("bestehend")).ToHaveCountAsync(1);

        log.Schritt("Überschneidende Buchung 09:30–11:00 erfassen");
        await ui.Seite.GetByRole(AriaRole.Button, new() { Name = "Zeit erfassen" }).ClickAsync();
        await ui.FormularAusfuellenAsync(Mittwoch, BetriebSupport, "09:30", "11:00", 0, "überschneidend");
        var vorher = await ui.FormularwerteAsync();
        await ui.Seite.Locator("#submit").ClickAsync();
        await Expect(ui.Formularfehler).Not.ToBeEmptyAsync();
        var meldung = await ui.Formularfehler.InnerTextAsync();
        var nachher = await ui.FormularwerteAsync();
        log.Ist($"Meldung «{meldung}»; Dialog offen: {await ui.Dialog.IsVisibleAsync()}; Formular {(vorher.SequenceEqual(nachher) ? "unverändert befüllt" : "VERÄNDERT")}");

        Assert.Contains("überschneidet", meldung);
        Assert.True(await ui.Dialog.IsVisibleAsync());
        Assert.Equal(vorher, nachher);
        await ui.Seite.Keyboard.PressAsync("Escape");
        await Expect(ui.Zeile("überschneidend")).ToHaveCountAsync(0);
        await Expect(ui.Zeile("bestehend")).ToHaveCountAsync(1);
    }
}
