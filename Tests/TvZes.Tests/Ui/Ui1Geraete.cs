// TB-3 Zeiterfassung in den drei Nutzungsumgebungen (PH NFA-KO-01/02, NFA-ZU-03, NFA-SI-05, NFA-RE-01, NFA-IF-03; TK 5.3)
// Jeder Testfall läuft je Nutzungsumgebung: Büro (Edge, 1920 px), Homeoffice (Chrome, 1366 px), unterwegs (Smartphone-Emulation),
// Stichprobe Firefox nur für die mit «Stichprobe» markierten Fälle. Jedes Gerät verwendet ein eigenes Konto (testdaten/testpersonen.json → geraete).
using static TvZes.Tests.Infrastruktur.Pruefhilfen;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;
using static TvZes.Tests.Ui.Oberflaeche;

namespace TvZes.Tests.Ui;

/// <summary>Je Nutzungsumgebung eine API-Sitzung des Gerätekontos und ein freier Testtag.</summary>
public sealed class Ui1Kontext : IAsyncLifetime
{
    readonly Dictionary<string, (Sitzung Api, string Tag)> geraete = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async Task<(Sitzung Api, string Tag)> Fuer(Nutzungsumgebung u)
    {
        if (!geraete.TryGetValue(u.Name, out var g))
        {
            var api = await Sitzung.An(u.Konto);
            geraete[u.Name] = g = (api, await Testtage.FreierTag(api));
        }
        await TagAufraeumen(g.Api, g.Tag);
        return g;
    }

    static async Task TagAufraeumen(Sitzung api, string tag)
    {
        foreach (var e in (await api.State(null, Monat(tag))).L("entries").Where(x => x.S("note").StartsWith("TVZES"))) await api.Del($"api/entries/{e.I("id")}");
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var (api, tag) in geraete.Values) { await TagAufraeumen(api, tag); await api.DisposeAsync(); }
    }
}

public class Ui1Geraete(Testlauf lauf, Ui1Kontext k) : IClassFixture<Ui1Kontext>
{
    static IEnumerable<TheoryDataRow<string>> Zeilen(string tf, string titel, IEnumerable<Nutzungsumgebung> umgebungen) =>
        umgebungen.Select(u => new TheoryDataRow<string>(u.Name) { TestDisplayName = $"{tf} · {titel} [{u.Name}]" });

    public static IEnumerable<TheoryDataRow<string>> KO_01_01() => Zeilen("TF-KO-01-01", "Erfassen, Ändern, Löschen im Browser der Nutzungsumgebung", Nutzungsumgebung.MitStichprobe);
    public static IEnumerable<TheoryDataRow<string>> VA_07_02() => Zeilen("TF-VA-07-02", "Fehlermeldung im Formular, Eingaben bleiben erhalten", Nutzungsumgebung.Drei);
    public static IEnumerable<TheoryDataRow<string>> ZU_03_01() => Zeilen("TF-ZU-03-01", "Funkloch beim Speichern (Verbindung offline)", Nutzungsumgebung.Drei);
    public static IEnumerable<TheoryDataRow<string>> ZU_03_02() => Zeilen("TF-ZU-03-02", "Antwort geht nach dem Speichern verloren (Server hat gespeichert)", [Nutzungsumgebung.Unterwegs]);
    public static IEnumerable<TheoryDataRow<string>> KO_02_01() => Zeilen("TF-KO-02-01", "Darstellung ab 360 px ohne horizontales Scrollen", Nutzungsumgebung.Drei);
    public static IEnumerable<TheoryDataRow<string>> SI_05_01() => Zeilen("TF-SI-05-01", "Nach Abmelden keine Daten über die Zurück-Taste", Nutzungsumgebung.Drei);
    public static IEnumerable<TheoryDataRow<string>> RE_01_01() => Zeilen("TF-RE-01-01", "Keine Standortabfrage, keine Standortdaten", Nutzungsumgebung.MitStichprobe);

    [Theory(DisplayName = "TF-KO-01-01"), MemberData(nameof(KO_01_01))]
    public Task TF_KO_01_01(string umgebung)
    {
        var u = Nutzungsumgebung.Nach(umgebung);
        return Ausfuehren(lauf, u, new Meta
        {
            Anforderung = u == Nutzungsumgebung.Firefox ? "NFA-KO-03, FA-ZE-01, FA-ZE-04" : "NFA-KO-01, FA-ZE-01, FA-ZE-04, NFA-IF-03, Q03",
            Prio = u == Nutzungsumgebung.Firefox ? 2 : 1, // NFA-KO-03 ist Prio 2
            Methode = "Funktionaler Systemtest je Referenzgerät", Testperson = $"{u.Konto} · {u.Umgebungstext}",
            Soll = "Anmeldung; Buchung 08:00–12:30, 30 min Pause erscheint mit Datum TT.MM.JJJJ und Netto 4:00; bleibt nach Neuladen gespeichert; Änderung auf 13:00 → Netto 4:30; Löschen entfernt die Zeile; Statusanzeige «Offen».",
        }, async (f, page) =>
        {
            var (api, tag) = await k.Fuer(u);
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            await Anmelden(page, u.Konto);
            await MonatWaehlen(page, Monat(tag));
            await Tab(page, "Arbeitszeiten");
            await Expect(page.Locator(".pill").First).ToHaveTextAsync(new Regex("Offen|Abgeschlossen"));
            var notiz = $"TVZES-KO-01 {u.Name}";
            await ZeitErfassen(page, tag, "08:00", "12:30", 30, Projekte.Name("P1"), notiz);
            await Expect(page.Locator("#notice")).ToHaveTextAsync("Änderung gespeichert.");
            var dauer = uhr.Elapsed.TotalSeconds;
            var z = Zeile(page, notiz);
            await Expect(z).ToContainTextAsync(TtMmJjjj(tag));
            await Expect(z).ToContainTextAsync("08:00");
            await Expect(z).ToContainTextAsync("12:30");
            await Expect(z).ToContainTextAsync("4:00");
            await page.ScreenshotAsync(new() { Path = f.Belegpfad("01-gespeichert.png"), FullPage = true });
            // gespeichert bleiben: neu laden
            await page.ReloadAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Übersicht" })).ToBeVisibleAsync();
            await MonatWaehlen(page, Monat(tag));
            await Tab(page, "Arbeitszeiten");
            await Expect(Zeile(page, notiz)).ToContainTextAsync("4:00");
            // ändern
            await Zeile(page, notiz).GetByRole(AriaRole.Button, new() { Name = "Ändern" }).ClickAsync();
            await page.Locator("#dialog input[name=to]").FillAsync("13:00");
            await page.Locator("#dialog #submit").ClickAsync();
            await Expect(Zeile(page, notiz)).ToContainTextAsync("4:30");
            var gespeichert = (await api.State(null, Monat(tag))).L("entries").FirstOrDefault(e => e.S("note") == notiz);
            f.Hart.NichtNull(gespeichert, "Buchung in der Datenbank");
            foreach (var (feld, w) in O(new { day = tag, fromMin = 480, toMin = 780, pause = 30 })) f.Hart.Gleich(gespeichert![feld], w, $"gespeicherter Wert {feld}");
            // löschen
            await Zeile(page, notiz).GetByRole(AriaRole.Button, new() { Name = "Löschen" }).ClickAsync();
            await page.Locator("#dialog #submit").ClickAsync();
            await Expect(Zeile(page, notiz)).ToHaveCountAsync(0);
            f.Hart.Falsch((await api.State(null, Monat(tag))).L("entries").Any(e => e.S("note") == notiz), "Buchung nach Löschen noch in der Datenbank");
            f.Ist($"{u.Name}: Buchung {TtMmJjjj(tag)} 08:00–12:30 gespeichert (Netto 4:00), nach Neuladen vorhanden, Änderung auf 13:00 (4:30) in DB bestätigt, gelöscht. Durchlaufzeit Anmeldung bis Speicherbestätigung (automatisiert) {dauer:0.0} s.");
        });
    }

    [Theory(DisplayName = "TF-VA-07-02"), MemberData(nameof(VA_07_02))]
    public Task TF_VA_07_02(string umgebung)
    {
        var u = Nutzungsumgebung.Nach(umgebung);
        return Ausfuehren(lauf, u, new Meta
        {
            Anforderung = "FA-VA-07, FA-VA-06, FA-VA-03, Q03", Prio = 1, Methode = "Negativtest mit Vorher/Nachher-Vergleich", Testperson = u.Konto,
            Soll = "Überschneidende Eingabe: Meldung im Dialog nennt die Überschneidung; alle Felder bleiben befüllt; gespeicherte Buchung unverändert.",
        }, async (f, page) =>
        {
            var (api, tag) = await k.Fuer(u);
            await api.Buchen(new { day = tag, from = "08:00", to = "10:00", projectId = P1, note = "TVZES-VA-07-02 bestehend" });
            var vorher = (await api.State(null, Monat(tag)))["entries"];
            await Anmelden(page, u.Konto);
            await MonatWaehlen(page, Monat(tag));
            await Tab(page, "Arbeitszeiten");
            await ZeitErfassen(page, tag, "09:30", "11:00", 0, Projekte.Name("P2"), "TVZES-VA-07-02 neu");
            var msg = page.Locator("#formerror");
            await Expect(msg).ToContainTextAsync(new Regex("überschneidet", RegexOptions.IgnoreCase));
            var meldung1 = await msg.TextContentAsync();
            var dlg = page.Locator("#dialog");
            var werte = new[] { await dlg.Locator("input[name=day]").InputValueAsync(), await dlg.Locator("input[name=from]").InputValueAsync(), await dlg.Locator("input[name=to]").InputValueAsync(), await dlg.Locator("textarea[name=note]").InputValueAsync() };
            f.Hart.Gleich(werte, new[] { tag, "09:30", "11:00", "TVZES-VA-07-02 neu" }, "Felder nach Fehlermeldung erhalten (Datum, Beginn, Ende, Notiz)");
            await page.ScreenshotAsync(new() { Path = f.Belegpfad("fehlermeldung.png") });
            // Ungültige Pause
            await dlg.Locator("input[name=from]").FillAsync("12:00");
            await dlg.Locator("input[name=to]").FillAsync("12:30");
            await dlg.Locator("input[name=pause]").FillAsync("30");
            await dlg.Locator("#submit").ClickAsync();
            await Expect(msg).Not.ToHaveTextAsync(new Regex("überschneidet", RegexOptions.IgnoreCase));
            var meldung2 = await msg.TextContentAsync();
            f.Weich.Passt(meldung2, "Pause", "Meldung nennt die Pause");
            await dlg.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();
            f.Hart.Gleich((await api.State(null, Monat(tag)))["entries"], vorher, "Datenbestand unverändert");
            f.Ist($"Meldung 1: «{meldung1}»; Felder erhalten [{string.Join(", ", werte)}]; Meldung 2: «{meldung2}»; Datenbestand unverändert.");
        });
    }

    [Theory(DisplayName = "TF-ZU-03-01"), MemberData(nameof(ZU_03_01))]
    public Task TF_ZU_03_01(string umgebung)
    {
        var u = Nutzungsumgebung.Nach(umgebung);
        return Ausfuehren(lauf, u, new Meta
        {
            Anforderung = "NFA-ZU-03, FA-VA-06, FA-VA-07, NFA-KO-01", Prio = 1, Methode = "Explorativ/Fehlerbedingung: Netz während Speichern getrennt", Testperson = u.Konto,
            Soll = "Verständliche Meldung (deutsch, Ursache, Hinweis), Eingaben bleiben im Formular, kein Teil- oder Doppeleintrag; nach Wiederverbindung genau ein Eintrag.",
        }, async (f, page) =>
        {
            var (api, tag) = await k.Fuer(u);
            await Anmelden(page, u.Konto);
            await MonatWaehlen(page, Monat(tag));
            await Tab(page, "Arbeitszeiten");
            const string notiz = "TVZES-ZU-03-01";
            await page.GetByRole(AriaRole.Button, new() { Name = "Zeit erfassen" }).ClickAsync();
            var dlg = page.Locator("#dialog");
            await dlg.Locator("input[name=day]").FillAsync(tag);
            await dlg.Locator("input[name=from]").FillAsync("13:00");
            await dlg.Locator("input[name=to]").FillAsync("14:00");
            await dlg.Locator("textarea[name=note]").FillAsync(notiz);
            await page.Context.SetOfflineAsync(true);
            await dlg.Locator("#submit").ClickAsync();
            await Expect(page.Locator("#formerror")).Not.ToBeEmptyAsync();
            var meldung = await page.Locator("#formerror").TextContentAsync();
            var erhalten = await dlg.Locator("textarea[name=note]").InputValueAsync() == notiz;
            await page.ScreenshotAsync(new() { Path = f.Belegpfad("offline.png") });
            await page.Context.SetOfflineAsync(false);
            var n0 = (await api.State(null, Monat(tag))).L("entries").Count(e => e.S("note") == notiz);
            await dlg.Locator("#submit").ClickAsync();
            await Expect(page.Locator("#notice")).ToHaveTextAsync("Änderung gespeichert.");
            var n1 = (await api.State(null, Monat(tag))).L("entries").Count(e => e.S("note") == notiz);
            f.Ist($"Meldung offline: «{meldung}»; Eingaben erhalten: {erhalten}; Einträge offline {n0}, nach erneutem Speichern {n1}.");
            f.Hart.Wahr(erhalten, "Eingaben bleiben im Formular");
            f.Hart.Gleich(n0, 0, "kein Eintrag während offline");
            f.Hart.Gleich(n1, 1, "genau ein Eintrag nach Wiederverbindung");
            f.Hart.PasstNicht(meldung, "failed|fetch|load|network|error", "verständliche deutsche Meldung statt Browserfehler");
        });
    }

    [Theory(DisplayName = "TF-ZU-03-02"), MemberData(nameof(ZU_03_02))]
    public Task TF_ZU_03_02(string umgebung)
    {
        var u = Nutzungsumgebung.Nach(umgebung);
        return Ausfuehren(lauf, u, new Meta
        {
            Anforderung = "NFA-ZU-03, Q06", Prio = 1, Methode = "Fehlerbedingung: Verbindungsabbruch nach Serververarbeitung (Route-Interception)", Testperson = u.Konto,
            Soll = "Nach Abbruch und erneutem Speichern existiert genau ein Eintrag (kein Doppeleintrag); Meldungen verständlich.",
        }, async (f, page) =>
        {
            var (api, tag) = await k.Fuer(u);
            await Anmelden(page, u.Konto);
            await MonatWaehlen(page, Monat(tag));
            await Tab(page, "Arbeitszeiten");
            var abgebrochen = false;
            await page.RouteAsync("**/api/entries", async route =>
            {
                if (route.Request.Method == "POST" && !abgebrochen) { abgebrochen = true; await route.FetchAsync(); await route.AbortAsync("connectionreset"); }
                else await route.ContinueAsync();
            });
            const string notiz = "TVZES-ZU-03-02";
            await ZeitErfassen(page, tag, "15:00", "16:00", 0, Projekte.Name("P1"), notiz);
            await Expect(page.Locator("#formerror")).Not.ToBeEmptyAsync();
            var m1 = await page.Locator("#formerror").TextContentAsync() ?? "";
            await page.Locator("#dialog #submit").ClickAsync();
            await Expect(page.Locator("#formerror")).Not.ToHaveTextAsync(m1);
            var m2 = await page.Locator("#formerror").TextContentAsync();
            var n = (await api.State(null, Monat(tag))).L("entries").Count(e => e.S("note") == notiz);
            await page.ScreenshotAsync(new() { Path = f.Belegpfad("antwort-verloren.png") });
            f.Ist($"1. Speichern (Antwort verloren): «{m1}»; 2. Speichern: «{m2}»; Einträge in der Datenbank: {n}.");
            f.Hart.Gleich(n, 1, "genau ein Eintrag, kein Duplikat");
        });
    }

    [Theory(DisplayName = "TF-KO-02-01"), MemberData(nameof(KO_02_01))]
    public Task TF_KO_02_01(string umgebung)
    {
        var u = Nutzungsumgebung.Nach(umgebung);
        return Ausfuehren(lauf, u, new Meta
        {
            Anforderung = "NFA-KO-02, Q03", Prio = 1, Methode = "Grenzwert Bildschirmbreite 360 px", Testperson = u.Konto,
            Soll = "Bei 360 px Breite: Seite nicht breiter als Fenster; Buttons «Zeit erfassen», «Ändern», «Löschen» vollständig im sichtbaren Bereich.",
        }, async (f, page) =>
        {
            var (api, tag) = await k.Fuer(u);
            await api.Buchen(new { day = tag, from = "17:00", to = "17:30", projectId = P1, note = "TVZES-KO-02 schmal" });
            await page.SetViewportSizeAsync(360, 740);
            await Anmelden(page, u.Konto);
            await MonatWaehlen(page, Monat(tag));
            var res = new List<string>();
            foreach (var t in new[] { "Übersicht", "Arbeitszeiten", "Abwesenheiten", "Monatsauswertung" })
            {
                await Tab(page, t);
                var w = await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, window.innerWidth]");
                res.Add($"{t}: Seite {w[0]}/{w[1]} px");
                f.Weich.KleinerGleich(w[0], w[1], $"{t} breiter als Fenster");
                await page.ScreenshotAsync(new() { Path = f.Belegpfad($"360-{t}.png"), FullPage = true });
            }
            await Tab(page, "Arbeitszeiten");
            var z = Zeile(page, "TVZES-KO-02 schmal");
            foreach (var name in new[] { "Ändern", "Löschen" })
            {
                var b = await z.GetByRole(AriaRole.Button, new() { Name = name }).BoundingBoxAsync();
                f.Hart.NichtNull(b, $"Button {name} vorhanden");
                res.Add($"{name}: x {Math.Round(b!.X)}–{Math.Round(b.X + b.Width)} px");
                f.Weich.KleinerGleich(b.X + b.Width, 360, $"Button {name} ohne Scrollen sichtbar");
            }
            f.Ist(string.Join("; ", res));
        });
    }

    [Theory(DisplayName = "TF-SI-05-01"), MemberData(nameof(SI_05_01))]
    public Task TF_SI_05_01(string umgebung)
    {
        var u = Nutzungsumgebung.Nach(umgebung);
        return Ausfuehren(lauf, u, new Meta
        {
            Anforderung = "NFA-SI-05, F23", Prio = 2, Methode = "Negativtest Browserverlauf", Testperson = u.Konto,
            Soll = "Nach «Abmelden» zeigen Zurück-Taste und Neuladen keine persönlichen Daten, nur die Anmeldung.",
        }, async (f, page) =>
        {
            var (api, _) = await k.Fuer(u);
            await Anmelden(page, u.Konto);
            var name = (await api.Ich()).S("name");
            await Tab(page, "Monatsauswertung");
            await page.GetByRole(AriaRole.Button, new() { Name = "Abmelden" }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Anmelden" })).ToBeVisibleAsync();
            try { await page.GoBackAsync(); } catch { /* kein Verlauf */ }
            try { await page.GoForwardAsync(); } catch { /* kein Verlauf */ }
            await page.ReloadAsync();
            var text = await page.Locator("body").InnerTextAsync();
            f.Ist($"Nach Abmelden, Zurück/Vor und Neuladen: {(text.Contains(name) ? "Name sichtbar" : "nur Anmeldeseite")}");
            f.Hart.EnthaeltNicht(text, name, "Seite nach Abmelden");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Anmelden" })).ToBeVisibleAsync();
        });
    }

    [Theory(DisplayName = "TF-RE-01-01"), MemberData(nameof(RE_01_01))]
    public Task TF_RE_01_01(string umgebung)
    {
        var u = Nutzungsumgebung.Nach(umgebung);
        return Ausfuehren(lauf, u, new Meta
        {
            Anforderung = "NFA-RE-01", Prio = 1, Methode = "Beobachtung API-Aufrufe (Geolocation) und Antworten", Testperson = u.Konto,
            Soll = "Während Anmeldung, Übersicht, Erfassung und Monatsauswertung keine Standortabfrage; Antworten enthalten keine Standortfelder.",
        }, async (f, page) =>
        {
            var antworten = new List<Task<string>>();
            page.Response += (_, r) => { if (r.Url.Contains("/api/")) antworten.Add(r.TextAsync().ContinueWith(t => t.IsCompletedSuccessfully ? t.Result : "")); };
            await Anmelden(page, u.Konto);
            foreach (var t in new[] { "Arbeitszeiten", "Abwesenheiten", "Monatsauswertung" }) await Tab(page, t);
            var geo = await page.EvaluateAsync<int>("() => window.__geo");
            var texte = await Task.WhenAll(antworten.ToArray());
            var standort = texte.Any(t => Regex.IsMatch(t, "latitude|longitude|geoloc|\"lat\"|\"lng\"", RegexOptions.IgnoreCase));
            f.Ist($"Standortabfragen: {geo}; Standortfelder in {texte.Length} API-Antworten: {(standort ? "ja" : "keine")}");
            f.Hart.Gleich(geo, 0, "Standortabfragen");
            f.Hart.Falsch(standort, "Standortfelder in API-Antworten");
        }, standortZaehlen: true);
    }
}
