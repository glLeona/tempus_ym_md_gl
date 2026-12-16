using Microsoft.Playwright;

namespace Tempus.Tests.Infrastruktur;

/// <summary>
/// Referenzgeräte nach NFA-KO-01. Playwright steuert die auf dem Testrechner installierten Browser
/// (Microsoft Edge und Google Chrome), es ist kein zusätzlicher Browser-Download nötig.
/// Das Smartphone wird in Chrome mit Bildschirmgrösse, Touch und mobilem User-Agent emuliert.
/// </summary>
public record Geraet(string Umgebung, string Browser, string Kanal, int Breite, int Hoehe, bool Mobil)
{
    public static readonly Geraet Buero = new("Büro", "Microsoft Edge", "msedge", 1920, 1080, false);
    public static readonly Geraet Homeoffice = new("Homeoffice", "Google Chrome", "chrome", 1366, 768, false);
    public static readonly Geraet Unterwegs = new("Unterwegs", "Google Chrome (Android-Emulation)", "chrome", 412, 915, true);

    public static Geraet Nach(string umgebung) => umgebung switch
    {
        "Büro" => Buero,
        "Homeoffice" => Homeoffice,
        "Unterwegs" => Unterwegs,
        _ => throw new ArgumentException(umgebung),
    };

    public override string ToString() => $"{Umgebung}: {Browser}, {Breite}×{Hoehe}{(Mobil ? ", Touch" : "")}";
}

public sealed class BrowserFixture : IAsyncLifetime
{
    public IPlaywright Playwright { get; private set; } = null!;

    public async Task InitializeAsync() => Playwright = await Microsoft.Playwright.Playwright.CreateAsync();

    public Task DisposeAsync()
    {
        Playwright.Dispose();
        return Task.CompletedTask;
    }

    /// <summary>Öffnet den Browser des Geräts. Mit TEMPUS_SICHTBAR=1 läuft der Browser sichtbar statt im Hintergrund.</summary>
    public async Task<(IBrowser Browser, IPage Seite)> OeffnenAsync(Geraet g)
    {
        var browser = await Playwright.Chromium.LaunchAsync(new()
        {
            Channel = g.Kanal,
            Headless = Environment.GetEnvironmentVariable("TEMPUS_SICHTBAR") != "1",
        });
        var kontext = await browser.NewContextAsync(g.Mobil
            ? new() { ViewportSize = new() { Width = g.Breite, Height = g.Hoehe }, IsMobile = true, HasTouch = true, DeviceScaleFactor = 2.625f, Locale = "de-CH",
                UserAgent = "Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36" }
            : new() { ViewportSize = new() { Width = g.Breite, Height = g.Hoehe }, Locale = "de-CH" });
        return (browser, await kontext.NewPageAsync());
    }
}
