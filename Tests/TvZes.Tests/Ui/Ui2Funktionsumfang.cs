// Funktionsumfang laut eigenem Pflichtenheft, geprüft in der Oberfläche (Referenzumgebung Büro / Edge).
// Diese Tests verändern keine Daten: Dialoge werden geöffnet, geprüft und mit «Abbrechen» geschlossen.
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static TvZes.Tests.Ui.Oberflaeche;

namespace TvZes.Tests.Ui;

public class Ui2Funktionsumfang(Testlauf lauf)
{
    static readonly Nutzungsumgebung Buero = Nutzungsumgebung.Buero;
    static string Geraet => Buero.Konto;
    const string Monat = "2026-11";
    static bool Treffer(string text, string muster) => Regex.IsMatch(text, muster, RegexOptions.IgnoreCase);

    Task Fall(Meta meta, Func<Fallkontext, IPage, Task> rumpf) => Ausfuehren(lauf, Buero, meta, rumpf);

    [Fact(DisplayName = "TF-AB-01-02 · Abwesenheit halbtags erfassen [buero-edge]")]
    public Task TF_AB_01_02() => Fall(new Meta
    {
        Anforderung = "FA-AB-01", Prio = 1, Methode = "Funktionsprüfung Oberfläche", Testperson = Geraet,
        Soll = "Im Antrag kann ein halber Tag (Vormittag/Nachmittag oder 50 %) gewählt werden.",
    }, async (f, page) =>
    {
        await Anmelden(page, Geraet);
        await Tab(page, "Abwesenheiten");
        await page.GetByRole(AriaRole.Button, new() { Name = "Abwesenheit beantragen" }).ClickAsync();
        var felder = await page.Locator("#fields").InnerTextAsync();
        var optionen = await page.Locator("#fields select[name=kind] option").AllTextContentsAsync();
        await page.ScreenshotAsync(new() { Path = f.Belegpfad("antrag.png") });
        await page.Locator("#dialog").GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();
        f.Ist($"Antragsfelder: {Regex.Replace(felder, @"\s+", " ").Trim()} · Arten: {string.Join(", ", optionen)} · Halbtagsoption: {(Treffer(felder, "halb|vormittag|nachmittag") ? "vorhanden" : "keine")}");
        f.Hart.Passt(felder, "halb|vormittag|nachmittag", "Halbtagsoption im Antrag");
    });

    [Fact(DisplayName = "TF-AB-06-01 · Ferienguthaben (Anspruch, bezogen, Rest) sichtbar [buero-edge]")]
    public Task TF_AB_06_01() => Fall(new Meta
    {
        Anforderung = "FA-AB-06", Prio = 2, Methode = "Funktionsprüfung Oberfläche", Testperson = Geraet,
        Soll = "Abwesenheiten oder Übersicht zeigen Ferienanspruch, bezogene Tage und Restguthaben des laufenden Jahres.",
    }, async (f, page) =>
    {
        await Anmelden(page, Geraet);
        var texte = new List<string>();
        foreach (var t in new[] { "Übersicht", "Abwesenheiten", "Monatsauswertung" }) { await Tab(page, t); texte.Add(await page.Locator("#view").InnerTextAsync()); }
        var treffer = Regex.Matches(string.Join(" ", texte), "(ferienguthaben|ferienanspruch|restguthaben|resttage)", RegexOptions.IgnoreCase).Select(m => m.Value).ToList();
        f.Ist($"Begriffe zu Ferienguthaben in Übersicht/Abwesenheiten/Monatsauswertung: {(treffer.Count > 0 ? string.Join(", ", treffer) : "keine")}");
        f.Hart.Groesser(treffer.Count, 0, "Angaben zum Ferienguthaben");
    });

    [Fact(DisplayName = "TF-ZE-07-01 · Wochenübersicht mit Tagestotal, Tagessoll, Differenz [buero-edge]")]
    public Task TF_ZE_07_01() => Fall(new Meta
    {
        Anforderung = "FA-ZE-07", Prio = 2, Methode = "Funktionsprüfung Oberfläche", Testperson = Login("TP-01"),
        Soll = "Eine Wochenansicht (KW) zeigt je Tag Total, Soll und Differenz.",
    }, async (f, page) =>
    {
        await Anmelden(page, Login("TP-01"));
        await MonatWaehlen(page, Monat);
        var gefunden = new List<string>();
        foreach (var t in new[] { "Übersicht", "Arbeitszeiten", "Monatsauswertung" })
        {
            await Tab(page, t);
            gefunden.Add($"{t}: {string.Join(" / ", await page.Locator("#view h2").AllTextContentsAsync())}");
        }
        var woche = gefunden.Any(x => Treffer(x, "woche|KW"));
        f.Ist($"Ansichten: {string.Join("; ", gefunden)}. Tageswerte (Soll/Arbeit/Differenz) gibt es nur als Monatsliste «Tagesauswertung»; Wochenansicht: {(woche ? "ja" : "keine")}.");
        f.Hart.Wahr(woche, "Wochenansicht vorhanden");
    });

    [Fact(DisplayName = "TF-AR-10-01 · HR-Export der Monatswerte entspricht der Anzeige [buero-edge]")]
    public Task TF_AR_10_01() => Fall(new Meta
    {
        Anforderung = "FA-AR-10, Q04", Prio = 2, Methode = "Vergleich Export ↔ API/Anzeige", Testperson = Login("TP-10"),
        Soll = "CSV enthält alle Personen der Stundenauswertung (50 + Testkonten), Werte identisch mit der Stundenauswertung; Personen eindeutig identifizierbar.",
    }, async (f, page) =>
    {
        List<JsonNode> zeilenApi;
        await using (var hr = await Sitzung.An(Login("TP-10"))) zeilenApi = (await hr.Get($"api/hr/hours?month={Monat}")).Json.Liste();
        await Anmelden(page, Login("TP-10"));
        await MonatWaehlen(page, Monat);
        await Tab(page, "Personalbüro");
        var download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Stundenliste als CSV" }).ClickAsync());
        var datei = f.Belegpfad(download.SuggestedFilename);
        await download.SaveAsAsync(datei);
        var roh = await File.ReadAllTextAsync(datei);
        var bom = (await File.ReadAllBytesAsync(datei)).AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF });
        var zeilen = roh.TrimStart('\ufeff').Split("\r\n").Select(z => z.Split(';').Select(c => Regex.Replace(c, "^\"|\"$", "").Replace("\"\"", "\"")).ToArray()).ToList();
        var kopf = zeilen[0];
        var daten = zeilen.Skip(1).ToList();
        var abweichungen = 0;
        for (var i = 0; i < daten.Count; i++)
        {
            var r = i < zeilenApi.Count ? zeilenApi[i] : null;
            string[] soll = [Monat, r.S("name"), $"{r?["sum"].IOpt("actual")}", $"{r?["sum"].IOpt("target")}", $"{r?["sum"].IOpt("credit")}", $"{r.IOpt("unpaid")}", $"{r?["sum"].IOpt("delta")}", $"{r?["sum"].IOpt("balance")}", r.B("closed") ? "Abgeschlossen" : "Offen"];
            if (!daten[i].SequenceEqual(soll)) abweichungen++;
        }
        var namen = daten.Select(z => z.ElementAtOrDefault(1) ?? "").ToList();
        var doppelt = namen.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        f.Ist($"Datei {download.SuggestedFilename}: BOM {(bom ? "ja" : "nein")}, Trennzeichen ;, Kopf «{string.Join(" | ", kopf)}», {daten.Count} Personen, Abweichungen zur API {abweichungen}. Doppelte Namen ohne Unterscheidungsmerkmal (kein Login/Personalnummer): {(doppelt.Count > 0 ? string.Join(", ", doppelt) : "keine")}.");
        f.Hart.Gleich(daten.Count, zeilenApi.Count, "alle Personen der Stundenauswertung");
        f.Hart.Gleich(abweichungen, 0, "Abweichungen Export ↔ Stundenauswertung");
        f.Weich.Leer(doppelt, "Personen im Export eindeutig identifizierbar");
    });

    [Fact(DisplayName = "TF-AR-10-02 · Personenauswahl unterscheidet gleichnamige Personen [buero-edge]")]
    public Task TF_AR_10_02() => Fall(new Meta
    {
        Anforderung = "FA-AR-10, FA-BR-07, Q04", Prio = 2, Methode = "Explorativ: gleichnamige Konten", Testperson = Login("TP-10"),
        Soll = "In der Personenauswahl des Personalbüros sind gleichnamige Personen unterscheidbar (z. B. Login oder Personalnummer).",
    }, async (f, page) =>
    {
        await Anmelden(page, Login("TP-10"));
        var optionen = await page.Locator("#person option").AllTextContentsAsync();
        var doppelt = optionen.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        f.Ist($"{optionen.Count} Einträge in der Auswahl «Person»; mehrfach mit identischem Text: {(doppelt.Count > 0 ? string.Join(", ", doppelt) : "keine")}");
        f.Hart.Leer(doppelt, "gleichnamige Einträge ohne Unterscheidung");
    });

    [Fact(DisplayName = "TF-PA-04-01 · Export der Projektauswertung (CSV/Excel) [buero-edge]")]
    public Task TF_PA_04_01() => Fall(new Meta
    {
        Anforderung = "FA-PA-04", Prio = 2, Methode = "Funktionsprüfung Oberfläche", Testperson = Login("TP-08"),
        Soll = "Die Ansicht «Projektstunden» bietet einen Export als CSV oder Excel.",
    }, async (f, page) =>
    {
        await Anmelden(page, Login("TP-08"));
        await MonatWaehlen(page, Monat);
        await Tab(page, "Projektstunden");
        var knoepfe = await page.Locator("main .actions button, #view button").AllTextContentsAsync();
        await page.ScreenshotAsync(new() { Path = f.Belegpfad("projektstunden.png"), FullPage = true });
        f.Ist($"Schaltflächen in «Projektstunden»: {(knoepfe.Count > 0 ? string.Join(", ", knoepfe) : "keine")}");
        f.Hart.Wahr(knoepfe.Any(x => Treffer(x, "csv|excel|export")), "Export-Schaltfläche");
    });

    [Fact(DisplayName = "TF-BR-07-02 · Personaldaten: Austritt und Ferienanspruch erfassbar [buero-edge]")]
    public Task TF_BR_07_02() => Fall(new Meta
    {
        Anforderung = "FA-BR-07, FA-AR-05", Prio = 1, Methode = "Funktionsprüfung Oberfläche (Dialog «Konto anlegen»)", Testperson = Login("TP-11"),
        Soll = "Neben Eintritt und Pensum sind Austrittsdatum und Ferienanspruch erfassbar.",
    }, async (f, page) =>
    {
        await Anmelden(page, Login("TP-11"));
        await Tab(page, "Verwaltung");
        await page.GetByRole(AriaRole.Button, new() { Name = "Konto anlegen" }).ClickAsync();
        var felder = (await page.Locator("#fields label").AllTextContentsAsync()).Select(t => t.Split('\n')[0].Trim()).ToList();
        await page.Locator("#dialog").GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();
        f.Ist($"Felder «Konto anlegen»: {string.Join(" | ", felder)}");
        f.Weich.Passt(string.Join(" ", felder), "austritt", "Feld Austritt");
        f.Weich.Passt(string.Join(" ", felder), "ferien", "Feld Ferienanspruch");
    });

    [Fact(DisplayName = "TF-BR-08-01 · Konto deaktivieren [buero-edge]")]
    public Task TF_BR_08_01() => Fall(new Meta
    {
        Anforderung = "FA-BR-08", Prio = 1, Methode = "Funktionsprüfung Oberfläche", Testperson = Login("TP-11"),
        Soll = "Die Verwaltung bietet eine Funktion, ein Konto zu deaktivieren/sperren; Daten bleiben erhalten.",
    }, async (f, page) =>
    {
        await Anmelden(page, Login("TP-11"));
        await Tab(page, "Verwaltung");
        var knoepfe = await page.Locator("#view button").AllTextContentsAsync();
        f.Ist($"Schaltflächen in «Verwaltung»: {string.Join(", ", knoepfe.Distinct())}");
        f.Hart.Wahr(knoepfe.Any(x => Treffer(x, "deaktiv|sperr|austritt")), "Funktion Konto deaktivieren");
    });

    [Fact(DisplayName = "TF-WA-01-01 · Softwareversion in der Anwendung ablesbar [buero-edge]")]
    public Task TF_WA_01_01() => Fall(new Meta
    {
        Anforderung = "NFA-WA-01", Prio = 2, Methode = "Sichtprüfung Anmeldeseite und Anwendung", Testperson = Geraet,
        Soll = "Versionsnummer und Build-Datum sind sichtbar (Fusszeile oder «Info») und stimmen mit 1.1.0 überein.",
    }, async (f, page) =>
    {
        await page.GotoAsync("/");
        var vorher = await page.Locator("body").InnerTextAsync();
        await Anmelden(page, Geraet);
        var nachher = await page.Locator("body").InnerTextAsync();
        var v = Regex.Match(vorher + nachher, @"(version|v)\s*\d+\.\d+(\.\d+)?", RegexOptions.IgnoreCase);
        f.Ist($"Versionsangabe auf Anmeldeseite/Anwendung: {(v.Success ? v.Value : "keine")}");
        f.Hart.Wahr(v.Success, "Versionsangabe sichtbar");
    });
}
