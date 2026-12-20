// Nutzungsumgebungen (PH NFA-KO-01, TK 5.3) und Bedienschritte der Tempus-Oberfläche für die Browser-Tests (Playwright für .NET).
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace TvZes.Tests.Ui;

public sealed record Nutzungsumgebung(string Name, string Beschreibung, string Kanal, string Geraet, int? Breite = null, int? Hoehe = null)
{
    public static readonly Nutzungsumgebung Buero = new("buero-edge", "Büro · Microsoft Edge · 1920×1080", "msedge", "Desktop Edge", 1920, 1080);
    public static readonly Nutzungsumgebung Homeoffice = new("homeoffice-chrome", "Homeoffice · Google Chrome · 1366×768", "chrome", "Desktop Chrome", 1366, 768);
    // Abweichung (siehe Abschlussbericht): Auf dem Testrechner blockiert die Windows-Sicherheit Playwright-WebKit und -Firefox.
    // «Unterwegs» wird deshalb mit der Smartphone-Emulation von Chrome geprüft (iPhone-13-Bildschirm, Touch, Mobile-User-Agent).
    public static readonly Nutzungsumgebung Unterwegs = new("unterwegs-iphone", "Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch)", "chrome", "iPhone 13");
    // Stichprobe Firefox nur, wo Firefox starten darf (Umgebungsvariable TVZES_FIREFOX=1)
    public static readonly Nutzungsumgebung Firefox = new("stichprobe-firefox", "Stichprobe · Mozilla Firefox", "firefox", "Desktop Firefox");

    public static IEnumerable<Nutzungsumgebung> Drei => [Buero, Homeoffice, Unterwegs];
    public static IEnumerable<Nutzungsumgebung> MitStichprobe =>
        Environment.GetEnvironmentVariable("TVZES_FIREFOX") is { Length: > 0 } ? [.. Drei, Firefox] : Drei;
    public static Nutzungsumgebung Nach(string name) => new[] { Buero, Homeoffice, Unterwegs, Firefox }.Single(u => u.Name == name);

    /// <summary>Konto dieser Umgebung (testdaten/testpersonen.json → geraete).</summary>
    public string Konto => Personen["geraete"]![Name].S("login");
    public string Umgebungstext => Personen["geraete"]![Name].S("umgebung");
}

public static class Oberflaeche
{
    static Oberflaeche() => SetDefaultExpectTimeout(10_000);

    /// <summary>
    /// Öffnet einen frischen Browserkontext der Nutzungsumgebung, führt den Testfall aus und legt am Ende
    /// immer einen Screenshot als Beleg ab. Traces werden bewusst nicht aufgezeichnet (sie enthielten die Zugangsdaten).
    /// </summary>
    public static Task Ausfuehren(Testlauf lauf, Nutzungsumgebung u, Meta meta, Func<Fallkontext, IPage, Task> rumpf, bool standortZaehlen = false) =>
        Faelle.Ausfuehren(meta, async f =>
        {
            var browser = await lauf.Browser(u.Kanal);
            f.Browser = $"{(u.Kanal == "msedge" ? "Edge" : u.Kanal == "chrome" ? "Chrome" : "Firefox")} {browser.Version}";
            var o = new BrowserNewContextOptions(lauf.Playwright.Devices[u.Geraet])
            {
                BaseURL = Url,
                HttpCredentials = new HttpCredentials { Username = EingangBenutzer, Password = EingangPasswort, Send = HttpCredentialsSend.Always },
                Locale = "de-CH",
                TimezoneId = "Europe/Zurich",
                AcceptDownloads = true,
            };
            if (u.Breite is int b && u.Hoehe is int h) o.ViewportSize = new ViewportSize { Width = b, Height = h };
            await using var ctx = await browser.NewContextAsync(o);
            ctx.SetDefaultTimeout(30_000);
            var page = await ctx.NewPageAsync();
            if (standortZaehlen)
                // NFA-RE-01: Standortabfragen zählen
                await page.AddInitScriptAsync("""
                    window.__geo = 0;
                    if (navigator.geolocation) for (const f of ["getCurrentPosition", "watchPosition"]) navigator.geolocation[f] = () => { window.__geo++; };
                    """);
            try { await rumpf(f, page); }
            finally
            {
                try { await page.ScreenshotAsync(new() { Path = f.Belegpfad("ende.png"), FullPage = true }); } catch { /* Seite evtl. schon zu */ }
            }
        }, u.Name);

    public static async Task Anmelden(IPage page, string login)
    {
        await page.GotoAsync("/");
        await page.GetByLabel("Benutzername").FillAsync(login);
        await page.GetByLabel("Passwort").FillAsync(Passwort);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Übersicht" })).ToBeVisibleAsync();
    }

    public static async Task Tab(IPage page, string name)
    {
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.Locator("nav").GetByRole(AriaRole.Button, new() { Name = name }).ClickAsync();
        await Expect(page.Locator(".heading h1")).ToHaveTextAsync(name);
    }

    public static async Task MonatWaehlen(IPage page, string monat)
    {
        var feld = page.Locator("#month");
        if (await feld.InputValueAsync() != monat) { await feld.FillAsync(monat); await feld.DispatchEventAsync("change"); }
    }

    public static async Task ZeitErfassen(IPage page, string tag, string von, string bis, int pause, string projekt, string notiz)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Zeit erfassen" }).ClickAsync();
        var dlg = page.Locator("#dialog");
        await Expect(dlg).ToBeVisibleAsync();
        await dlg.Locator("input[name=day]").FillAsync(tag);
        await dlg.Locator("select[name=projectId]").SelectOptionAsync(new SelectOptionValue { Label = projekt });
        await dlg.Locator("input[name=from]").FillAsync(von);
        await dlg.Locator("input[name=to]").FillAsync(bis);
        await dlg.Locator("input[name=pause]").FillAsync(pause.ToString());
        await dlg.Locator("textarea[name=note]").FillAsync(notiz);
        await dlg.Locator("#submit").ClickAsync();
    }

    public static ILocator Zeile(IPage page, string notiz) => page.Locator("tbody tr", new() { HasText = notiz });
}
