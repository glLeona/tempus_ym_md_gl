// Einmal je Testlauf: Umgebung festhalten, Reste früherer Läufe entfernen (Ausgangszustand), am Ende wieder aufräumen.
// Alle Tests laufen nacheinander (gemeinsame Testdaten), in der Reihenfolge Smoke → TB-1 → TB-2 → TB-3 → Oberfläche.
using Microsoft.Playwright;
using TvZes.Tests.Infrastruktur;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(Testlauf))]
[assembly: TestCollectionOrderer(typeof(Reihenfolge))]
[assembly: TestClassOrderer(typeof(Reihenfolge))]
[assembly: TestMethodOrderer(typeof(Reihenfolge))]

namespace TvZes.Tests.Infrastruktur;

public sealed class Testlauf : IAsyncLifetime
{
    IPlaywright? playwright;
    readonly Dictionary<string, IBrowser> browser = [];
    readonly SemaphoreSlim sperre = new(1, 1);

    public async ValueTask InitializeAsync()
    {
        Ablage.NeuerLauf();
        var u = await Ablage.UmgebungFesthalten();
        Console.WriteLine($"Testumgebung {u.S("url")} · Frontend {u.S("tempus_js_sha256")} · Stand {u.S("index_last_modified")}");
        await Aufraeumen.Ausfuehren();
        await Projekte.Laden();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var b in browser.Values) await b.CloseAsync();
        playwright?.Dispose();
        await Aufraeumen.Ausfuehren();
        Ablage.Schwaerzen();
    }

    /// <summary>Browser je Kanal (msedge, chrome, firefox), einmal je Lauf gestartet.</summary>
    public async Task<IBrowser> Browser(string kanal)
    {
        await sperre.WaitAsync();
        try
        {
            playwright ??= await Microsoft.Playwright.Playwright.CreateAsync();
            if (!browser.TryGetValue(kanal, out var b))
                browser[kanal] = b = kanal == "firefox"
                    ? await playwright.Firefox.LaunchAsync()
                    : await playwright.Chromium.LaunchAsync(new() { Channel = kanal });
            return b;
        }
        finally { sperre.Release(); }
    }

    public IPlaywright Playwright => playwright ?? throw new InvalidOperationException("Playwright noch nicht gestartet");
}

/// <summary>Feste Reihenfolge: Klassen nach Name (Tb0Smoke, Tb1…, Ui1…), Methoden in der Reihenfolge im Quelltext.</summary>
public sealed class Reihenfolge : ITestCollectionOrderer, ITestClassOrderer, ITestMethodOrderer
{
    public IReadOnlyCollection<T> OrderTestCollections<T>(IReadOnlyCollection<T> c) where T : notnull, ITestCollection =>
        c.OrderBy(x => x.TestCollectionDisplayName, StringComparer.Ordinal).ToList();

    public IReadOnlyCollection<T?> OrderTestClasses<T>(IReadOnlyCollection<T?> c) where T : notnull, ITestClass =>
        c.OrderBy(x => x?.TestClassSimpleName, StringComparer.Ordinal).ToList();

    public IReadOnlyCollection<T?> OrderTestMethods<T>(IReadOnlyCollection<T?> c) where T : notnull, ITestMethod =>
        c.OrderBy(x => x is IXunitTestMethod m ? m.Method.MetadataToken : 0).ToList();
}
