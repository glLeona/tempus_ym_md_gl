// TB-3 Zeiterfassung und Eingabeprüfung (Testkonzept 2.1, Reihenfolge 3; Geräte-Tests in Ui/)
// Testbasis: PH TV-ZES 6.1.1 (FA-ZE), 6.1.2 (FA-VA); Pflichtenheft Tempus F01–F06, Q03.
// Methoden: Grenzwertanalyse, Äquivalenzklassen, Negativtest mit Vorher/Nachher-Vergleich des Datenbestands.
using static TvZes.Tests.Infrastruktur.Pruefhilfen;

namespace TvZes.Tests.Api;

/// <summary>TP-01 mit einem vergangenen Werktag ohne Buchungen (D); EL und HR prüfen mit.</summary>
public sealed class Tb3Kontext : IAsyncLifetime
{
    public Sitzung Nora = null!, El = null!, Hr = null!;
    public string D = "", M = "";
    public int NoraId;

    public async ValueTask InitializeAsync()
    {
        (Nora, El, Hr) = (await Sitzung.An("TP-01"), await Sitzung.An("TP-08"), await Sitzung.An("TP-09"));
        NoraId = (await Nora.Ich()).I("id");
        D = await Testtage.FreierTag(Nora); // vergangener Werktag ohne Buchungen
        M = Monat(D);
    }

    public async ValueTask DisposeAsync()
    {
        // eigene Testbuchungen am Testtag entfernen
        foreach (var e in (await Nora.State(null, M)).L("entries").Where(x => x.S("note").StartsWith("TVZES"))) await Nora.Del($"api/entries/{e.I("id")}");
        foreach (var s in new[] { Nora, El, Hr }) await s.DisposeAsync();
    }

    public async Task<List<JsonNode>> Tagesbuchungen() => (await Nora.State(null, M)).L("entries").Where(e => e.S("day") == D).ToList();
    public Task<JsonNode> Bericht() => Projektbericht(El, M);
    public int Beitrag(JsonNode rep, int projekt) => Pruefhilfen.Beitrag(rep, projekt, NoraId);
    /// <summary>Buchungen und Summen des Testmonats (Vorher/Nachher-Vergleich).</summary>
    public async Task<JsonObject> Schnappschuss()
    {
        var s = await Nora.State(null, M);
        return new JsonObject { ["entries"] = s["entries"]!.DeepClone(), ["summary"] = s["summary"]!.DeepClone() };
    }
}

public class Tb3Zeiterfassung(Tb3Kontext k) : IClassFixture<Tb3Kontext>
{
    Sitzung Nora => k.Nora;
    string D => k.D;

    [Fact(DisplayName = "TF-ZE-01-01 · Arbeitszeit erfassen: Werte gespeichert, Netto 240 min (Büro, API)")]
    public Task TF_ZE_01_01()
    {
        var r = Ref("TF-ZE-01-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-ZE-01, F01, F06", Prio = 1, Methode = "Positivtest, Referenzbeispiel Tempus F06", Testperson = "TP-01",
            Soll = $"Buchung {r.S("von")}–{r.S("bis")}, {r.I("pause")} min Pause erscheint mit identischen Werten im Journal; Tageswert, Projektstatistik und Projektsumme je {r.I("netto")} min.",
        }, async f =>
        {
            var repV = await k.Bericht();
            var a = await Nora.Buchen(new { day = D, from = r.S("von"), to = r.S("bis"), pause = r.I("pause"), projectId = P1, note = "TVZES-ZE-01 Notiz äöü «»" });
            f.Hart.Gleich(a.Status, 204, $"Buchung speichern ({a.Text})");
            var st = await Nora.State(null, k.M);
            var e = st.L("entries").First(x => x.S("day") == D && x.S("note").StartsWith("TVZES-ZE-01"));
            var erwartet = O(new { day = D, fromMin = 480, toMin = 750, pause = 30, projectId = P1, note = "TVZES-ZE-01 Notiz äöü «»" });
            foreach (var (feld, w) in erwartet) f.Hart.Gleich(e[feld], w, $"gespeicherter Wert {feld}");
            f.Weich.Gleich(Netto(e), r.I("netto"), "Netto");
            var tag = st.L("days").First(x => x.S("day") == D).I("arbeit");
            f.Weich.Gleich(tag, r.I("netto"), "Tageswert");
            var rep = await k.Bericht();
            f.Weich.Gleich(k.Beitrag(rep, P1) - k.Beitrag(repV, P1), r.I("netto"), "Projektsumme");
            var protokoll = st.L("audit").FirstOrDefault()?.S("action") ?? "";
            f.Weich.Enthaelt(protokoll, "erfasst", "Protokolleintrag");
            f.Ist($"Buchung {e.I("id")} am {D}: {HhMm(e.I("fromMin"))}–{HhMm(e.I("toMin"))}, Pause {e.I("pause")}, Netto {Netto(e)}; Tageswert {tag}; Projektbericht +{k.Beitrag(rep, P1) - k.Beitrag(repV, P1)}; Protokoll «{protokoll}»");
        });
    }

    [Fact(DisplayName = "TF-ZE-04-01 · Eigene Buchung ändern und löschen: Summen sofort nachgeführt")]
    public Task TF_ZE_04_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-ZE-04, FA-PA-03, F01", Prio = 1, Methode = "Zustandstest", Testperson = "TP-01",
        Soll = "Änderung auf 07:30–12:00, 15 min Pause, Projekt Betrieb & Support: Netto 255, Projektsummen verschieben sich; nach Löschen Ausgangsstand.",
    }, async f =>
    {
        var e = (await k.Tagesbuchungen()).FirstOrDefault(x => x.S("note").StartsWith("TVZES-ZE-01"));
        if (e is null)
        {
            await Nora.Buchen(new { day = D, from = "08:00", to = "12:30", pause = 30, projectId = P1, note = "TVZES-ZE-01" });
            e = (await k.Tagesbuchungen()).First(x => x.S("note").StartsWith("TVZES-ZE-01"));
        }
        var repV = await k.Bericht();
        var r = await Nora.Put($"api/entries/{e.I("id")}", new { day = D, from = "07:30", to = "12:00", pause = 15, projectId = P2, note = "TVZES-ZE-04 geändert" });
        f.Hart.Gleich(r.Status, 204, $"Änderung speichern ({r.Text})");
        var g = (await k.Tagesbuchungen()).First(x => x.I("id") == e.I("id"));
        foreach (var (feld, w) in O(new { fromMin = 450, toMin = 720, pause = 15, projectId = P2, note = "TVZES-ZE-04 geändert" })) f.Hart.Gleich(g[feld], w, $"geänderter Wert {feld}");
        var rep = await k.Bericht();
        f.Weich.Gleich(k.Beitrag(rep, P1) - k.Beitrag(repV, P1), -240, "Projekt 1 nach Umbuchung");
        f.Weich.Gleich(k.Beitrag(rep, P2) - k.Beitrag(repV, P2), 255, "Projekt 2 nach Umbuchung");
        var d = await Nora.Del($"api/entries/{e.I("id")}");
        f.Hart.Gleich(d.Status, 204, "Löschen");
        f.Hart.Falsch((await k.Tagesbuchungen()).Any(x => x.I("id") == e.I("id")), "Buchung nach Löschen noch vorhanden");
        var rep2 = await k.Bericht();
        f.Weich.Gleich(k.Beitrag(rep2, P2) - k.Beitrag(repV, P2), 0, "Projekt 2 nach Löschen");
        f.Weich.Gleich(rep2.I("gesamt"), repV.I("gesamt") - 240, "Gesamtsumme nach Löschen");
        f.Ist($"Geändert: {HhMm(g.I("fromMin"))}–{HhMm(g.I("toMin"))}, Pause {g.I("pause")}, Projekt {g.S("project")}, Netto {Netto(g)}; Projekt 1 {k.Beitrag(rep, P1) - k.Beitrag(repV, P1)}, Projekt 2 +{k.Beitrag(rep, P2) - k.Beitrag(repV, P2)}; gelöscht {d.Status}, Gesamt danach {rep2.I("gesamt")} (vorher {repV.I("gesamt")})");
    });

    [Fact(DisplayName = "TF-ZE-02-01 · Drei Buchungen auf drei Projekten am selben Tag")]
    public Task TF_ZE_02_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-ZE-02, F01", Prio = 1, Methode = "Positivtest", Testperson = "TP-01",
        Soll = "3 Buchungen (08:00–10:00, 10:00–12:00 mit 15 min Pause, 13:00–17:30 mit 30 min) auf P1–P3 gespeichert; Tagestotal = 120 + 105 + 240 = 465.",
    }, async f =>
    {
        foreach (var (von, bis, pause, pr) in new[] { ("08:00", "10:00", 0, P1), ("10:00", "12:00", 15, P2), ("13:00", "17:30", 30, P3) })
            f.Hart.Gleich((await Nora.Buchen(new { day = D, from = von, to = bis, pause, projectId = pr, note = "TVZES-ZE-02" })).Status, 204, $"Buchung {von}–{bis}");
        var st = await Nora.State(null, k.M);
        var t = st.L("days").First(x => x.S("day") == D).I("arbeit");
        f.Ist($"{st.L("entries").Count(x => x.S("day") == D)} Buchungen, Tagestotal {t} min");
        try { f.Hart.Gleich(t, 465, "Tagestotal"); }
        finally { foreach (var e in st.L("entries").Where(x => x.S("note") == "TVZES-ZE-02")) await Nora.Del($"api/entries/{e.I("id")}"); }
    });

    [Fact(DisplayName = "TF-ZE-03-01 · Projektauswahl nur mit aktiven, zugewiesenen Projekten")]
    public Task TF_ZE_03_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-ZE-03", Prio = 1, Methode = "Äquivalenzklassen Projekt (zugewiesen / nicht zugewiesen)", Testperson = "TP-01, Projekt P4 (niemandem zugewiesen)",
        Soll = "P4 erscheint nicht in der Auswahl von TP-01; Buchung auf P4 wird abgewiesen.",
    }, async f =>
    {
        // Vorbedingung selbst herstellen: P4 anlegen, falls TF-BR-06-01 nicht vorher gelaufen ist (Projekte lassen sich nicht löschen, Anlage ist idempotent).
        var name = Personen["projekte"]!["P4"].S("name");
        if (!(await Nora.State()).L("projects").Any(p => p.S("name") == name))
        {
            await using var ad = await Sitzung.An("TP-11");
            var a = await ad.Post("api/projects", new { name });
            f.Hart.Gleich(a.Status, 204, $"Vorbedingung P4 anlegen: {a.Text}");
        }
        var pr = (await Nora.State()).L("projects");
        var p4 = pr.First(p => p.S("name") == name);
        var r = await Nora.Buchen(new { day = D, from = "18:00", to = "18:30", projectId = p4.I("id"), note = "TVZES-ZE-03" });
        foreach (var e in (await k.Tagesbuchungen()).Where(x => x.S("note") == "TVZES-ZE-03")) await Nora.Del($"api/entries/{e.I("id")}");
        f.Ist($"Auswahl TP-01: {string.Join(", ", pr.Select(p => p.S("name")))}; Buchung auf P4: HTTP {r.Status}. Tempus kennt keine Projektzuweisung an Mitarbeitende (F16: alle buchen auf alle Projekte).");
        f.Weich.Gleich(r.Status, 400, "Buchung auf nicht zugewiesenes Projekt abgewiesen");
        f.Hart.Falsch(pr.Any(p => p.I("id") == p4.I("id")), "P4 in Auswahl");
    });

    [Fact(DisplayName = "TF-VA-01-01 · Pflichtfelder fehlen")]
    public Task TF_VA_01_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-01, FA-VA-06, FA-VA-07", Prio = 1, Methode = "Negativtest je Pflichtfeld", Testperson = "TP-01",
        Soll = "Je fehlendes Feld (Datum, Projekt, Beginn, Ende) Ablehnung mit Meldung, die das Feld nennt; kein Eintrag gespeichert.",
    }, async f =>
    {
        var vorher = await k.Schnappschuss();
        var basis = O(new { day = D, from = "14:00", to = "15:00", pause = 0, projectId = P1, note = "TVZES-VA-01" });
        (string Feld, object Aenderung, string Muster)[] faelle = [("Datum", new { day = "" }, "datum"), ("Projekt", new { projectId = 0 }, "projekt"), ("Beginn", new { from = "" }, "beginn"), ("Ende", new { to = "" }, "ende")];
        var res = new List<string>();
        foreach (var (feld, aenderung, muster) in faelle)
        {
            var r = await Nora.Buchen(basis.Mit(aenderung));
            var msg = f.PruefeMeldung(r);
            res.Add($"{feld} fehlt: «{msg}»");
            f.Weich.Passt(msg, muster, $"Meldung nennt Feld {feld}");
        }
        f.Hart.Gleich(await k.Schnappschuss(), vorher, "Datenbestand unverändert");
        f.Ist(string.Join(" | ", res) + " | Datenbestand unverändert.");
    });

    [Fact(DisplayName = "TF-VA-02-01 · Grenzwerte Beginn/Ende (08:00–08:00, 08:00–07:59, 08:00–08:01, 24:00)")]
    public Task TF_VA_02_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-02, F02", Prio = 1, Methode = "Grenzwertanalyse", Testperson = "TP-01",
        Soll = "08:00–08:00 und 08:00–07:59 abgelehnt; 08:00–08:01 gespeichert (1 min); 23:59–24:00 gespeichert; 24:00 als Beginn abgelehnt.",
    }, async f =>
    {
        var res = new List<string>();
        foreach (var (von, bis, ok) in new[] { ("08:00", "08:00", false), ("08:00", "07:59", false), ("08:00", "08:01", true), ("23:59", "24:00", true), ("24:00", "24:00", false) })
        {
            var r = await Nora.Buchen(new { day = D, from = von, to = bis, projectId = P1, note = "TVZES-VA-02" });
            res.Add($"{von}–{bis}: {r.Beleg}");
            if (ok) f.Weich.Gleich(r.Status, 204, $"{von}–{bis}"); else f.PruefeMeldung(r);
        }
        var bu = (await k.Tagesbuchungen()).Where(x => x.S("note") == "TVZES-VA-02").ToList();
        f.Weich.Gleich(bu.Select(Netto).Order().ToList(), new[] { 1, 1 }, "Netto der gespeicherten Grenzbuchungen");
        foreach (var e in bu) await Nora.Del($"api/entries/{e.I("id")}");
        f.Ist(string.Join(" | ", res));
    });

    [Fact(DisplayName = "TF-VA-03-01 · Überschneidung abgelehnt, angrenzende Buchung erlaubt")]
    public Task TF_VA_03_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-03, F03, Q03", Prio = 1, Methode = "Grenzwertanalyse Intervall", Testperson = "TP-01",
        Soll = "Vorhanden 08:00–10:00. 09:30–11:00 abgelehnt mit Meldung «überschneidet»; 10:00–11:00 und 07:00–08:00 gespeichert; 07:59–08:01 abgelehnt.",
    }, async f =>
    {
        f.Hart.Gleich((await Nora.Buchen(new { day = D, from = "08:00", to = "10:00", projectId = P1, note = "TVZES-VA-03" })).Status, 204, "Vorbedingung 08:00–10:00");
        var res = new List<string>();
        foreach (var (von, bis, ok) in new[] { ("09:30", "11:00", false), ("10:00", "11:00", true), ("07:00", "08:00", true), ("07:59", "08:01", false), ("08:30", "09:00", false) })
        {
            var r = await Nora.Buchen(new { day = D, from = von, to = bis, projectId = P2, note = "TVZES-VA-03" });
            res.Add($"{von}–{bis}: {r.Beleg}");
            if (ok) f.Weich.Gleich(r.Status, 204, $"{von}–{bis}"); else f.PruefeMeldung(r, "überschneid");
        }
        foreach (var e in (await k.Tagesbuchungen()).Where(x => x.S("note") == "TVZES-VA-03")) await Nora.Del($"api/entries/{e.I("id")}");
        f.Ist(string.Join(" | ", res));
    });

    [Fact(DisplayName = "TF-VA-04-01 · Ungültige Datums- und Zeitformate")]
    public Task TF_VA_04_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-04, FA-VA-06, F02", Prio = 1, Methode = "Äquivalenzklassen ungültiger Formate", Testperson = "TP-01",
        Soll = "31.02.2026, 2026-02-31, 2026-13-01, 24:60, 25:00, Buchstaben werden mit verständlicher Meldung abgelehnt.",
    }, async f =>
    {
        var vorher = await k.Schnappschuss();
        var basis = O(new { day = D, from = "14:00", to = "15:00", pause = 0, projectId = P1, note = "TVZES-VA-04" });
        (string Text, object Aenderung)[] faelle =
        [
            ("Datum 31.02.2026", new { day = "31.02.2026" }), ("Datum 2026-02-31", new { day = "2026-02-31" }), ("Datum 2026-13-01", new { day = "2026-13-01" }), ("Datum abc", new { day = "abc" }),
            ("Ende 24:60", new { to = "24:60" }), ("Ende 25:00", new { to = "25:00" }), ("Beginn ab:cd", new { from = "ab:cd" }), ("Ende 9:5", new { to = "9:5" }), ("Pause Text", new { pause = "zehn" }),
        ];
        var res = new List<string>();
        foreach (var (text, aenderung) in faelle)
        {
            var r = await Nora.Buchen(basis.Mit(aenderung));
            res.Add($"{text}: {r.Status} «{r.Fehler}»");
            f.PruefeMeldung(r);
        }
        f.Hart.Gleich(await k.Schnappschuss(), vorher, "Datenbestand unverändert");
        f.Ist(string.Join(" | ", res));
    });

    [Fact(DisplayName = "TF-VA-05-01 · Arbeitszeit in der Zukunft abgelehnt, Abwesenheit in der Zukunft erlaubt")]
    public Task TF_VA_05_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-05, F02", Prio = 2, Methode = "Grenzwertanalyse Datum/Uhrzeit", Testperson = "TP-01",
        Soll = "Arbeitszeit morgen: abgelehnt mit Meldung; heute 23:59–24:00 (Ende liegt immer nach jetzt): abgelehnt; Ferien nächster Monat: gespeichert.",
    }, async f =>
    {
        var heute = (await Nora.State()).S("today");
        var morgen = await Nora.Buchen(new { day = PlusTage(heute, 1), from = "08:00", to = "09:00", projectId = P1, note = "TVZES-VA-05" });
        // Ende 24:00 liegt am heutigen Server-Tag zu jeder Uhrzeit in der Zukunft: unabhängig von der Uhr des Testrechners
        var spaeter = await Nora.Buchen(new { day = heute, from = "23:59", to = "24:00", projectId = P1, note = "TVZES-VA-05" });
        f.PruefeMeldung(morgen);
        f.PruefeMeldung(spaeter, "zukunft");
        var naechster = NaechsterMonat(Monat(heute)) + "-12";
        var fer = await Nora.Post("api/absences", new { von = naechster, bis = naechster, kind = "Ferien", note = "TVZES-VA-05" });
        f.Hart.Gleich(fer.Status, 204, $"Ferien {naechster} ({fer.Text})");
        foreach (var a in (await Nora.State()).L("absences").Where(x => x.S("note") == "TVZES-VA-05" && x.S("status") == "Beantragt")) await Nora.Put($"api/absences/{a.I("id")}", new { status = "Zurückgezogen" });
        f.Ist($"morgen: {morgen.Beleg}; heute 23:59–24:00: {spaeter.Beleg}; Ferien {naechster}: {fer.Status}");
    });

    [Fact(DisplayName = "TF-VA-05-02 · Datum vor Eintritt und ausserhalb 2000–2099")]
    public Task TF_VA_05_02() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-05, F02, F09", Prio = 2, Methode = "Grenzwertanalyse", Testperson = "TP-01 (Eintritt 01.10.2026)",
        Soll = "Buchung am 30.09.2026 und im Jahr 1999 abgelehnt; Abwesenheit vor Eintritt und umgekehrter Zeitraum abgelehnt.",
    }, async f =>
    {
        var res = new List<string>();
        var zukunft = ZukuenftigerMontag((await Nora.State()).S("today"), 4);
        var faelle = new List<(string, Antwort)>
        {
            ("Buchung 30.09.2026", await Nora.Buchen(new { day = "2026-09-30", from = "08:00", to = "09:00", projectId = P1, note = "TVZES" })),
            ("Buchung 1999-12-31", await Nora.Buchen(new { day = "1999-12-31", from = "08:00", to = "09:00", projectId = P1, note = "TVZES" })),
            ("Antrag vor Eintritt", await Nora.Post("api/absences", new { von = "2026-09-28", bis = "2026-10-02", kind = "Ferien", note = "TVZES" })),
            ("Antrag umgekehrt", await Nora.Post("api/absences", new { von = PlusTage(zukunft, 1), bis = zukunft, kind = "Ferien", note = "TVZES" })),
        };
        foreach (var (text, r) in faelle) { res.Add($"{text}: {r.Status} «{r.Fehler}»"); f.PruefeMeldung(r); }
        f.Ist(string.Join(" | ", res));
    });

    [Fact(DisplayName = "TF-VA-06-01 · Pause und Notiz an den Grenzen, Verständlichkeit der Meldungen")]
    public Task TF_VA_06_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-06, F01, F02, Q03", Prio = 1, Methode = "Grenzwertanalyse", Testperson = "TP-01",
        Soll = "Pause = Anwesenheit (60) und −1 abgelehnt mit Meldung «Pause»; Pause 59 gespeichert (Netto 1); Notiz 301 Zeichen abgelehnt, 300 gespeichert. Meldungen deutsch, ohne Technik, mit Anlass.",
    }, async f =>
    {
        var res = new List<string>();
        var basis = O(new { day = D, from = "15:00", to = "16:00", projectId = P1, note = "TVZES-VA-06" });
        async Task Fall(string text, object aenderung, bool ok, string? muster = null)
        {
            var r = await Nora.Buchen(basis.Mit(aenderung));
            res.Add($"{text}: {r.Beleg}");
            if (ok)
            {
                f.Weich.Gleich(r.Status, 204, text);
                foreach (var e in (await k.Tagesbuchungen()).Where(x => x.S("note").StartsWith("TVZES-VA-06"))) await Nora.Del($"api/entries/{e.I("id")}");
            }
            else f.PruefeMeldung(r, muster);
        }
        await Fall("Pause 60 = Anwesenheit", new { pause = 60 }, false, "pause");
        await Fall("Pause −1", new { pause = -1 }, false, "pause");
        await Fall("Pause 59", new { pause = 59 }, true);
        await Fall("Notiz 301 Zeichen", new { note = "TVZES-VA-06" + new string('x', 290) }, false, "zeichen");
        await Fall("Notiz 300 Zeichen", new { note = "TVZES-VA-06" + new string('x', 289) }, true);
        f.Ist(string.Join(" | ", res));
    });

    [Fact(DisplayName = "TF-VA-07-01 · Gespeicherte Daten vor und nach einer Serie von Fehleingaben identisch")]
    public Task TF_VA_07_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-07, Q06", Prio = 1, Methode = "Negativtest mit Vorher/Nachher-Vergleich (Journal, Summen, Protokoll)", Testperson = "TP-01",
        Soll = "Eine gültige Buchung bleibt nach 12 abgelehnten Eingaben (neu und Änderung) unverändert; Summen und Anzahl gleich; kein Protokolleintrag für abgelehnte Eingaben.",
    }, async f =>
    {
        f.Hart.Gleich((await Nora.Buchen(new { day = D, from = "08:00", to = "10:00", projectId = P1, note = "TVZES-VA-07 gültig" })).Status, 204, "gültige Buchung");
        var st0 = await Nora.State(null, k.M);
        var e = st0.L("entries").First(x => x.S("note") == "TVZES-VA-07 gültig");
        var g = O(new { day = D, from = "08:00", to = "10:00", pause = 0, projectId = P1, note = "TVZES-VA-07 gültig" });
        var n = 0;
        object[] aenderungen = [new { to = "07:00" }, new { from = "10:00" }, new { pause = 120 }, new { day = "2026-02-30" }, new { projectId = 99999 }, new { to = "25:00" }, new { note = new string('x', 301) }];
        foreach (var a in aenderungen) if ((await Nora.Put($"api/entries/{e.I("id")}", g.Mit(a))).Status == 400) n++;
        object[] neue = [new { from = "09:00", to = "11:00" }, new { from = "07:00", to = "08:30" }, new { pause = -5 }, new { day = "" }, new { to = "" }];
        foreach (var a in neue) if ((await Nora.Buchen(g.Mit(a).Mit(new { note = "TVZES-VA-07 falsch" }))).Status == 400) n++;
        var st1 = await Nora.State(null, k.M);
        try
        {
            f.Hart.Gleich(n, 12, "alle 12 Fehleingaben abgelehnt");
            f.Hart.Gleich(st1["entries"], st0["entries"], "Buchungen unverändert");
            f.Hart.Gleich(st1["summary"], st0["summary"], "Summen unverändert");
            f.Hart.Gleich(st1.L("audit").Count, st0.L("audit").Count, "kein Protokolleintrag für abgelehnte Eingaben");
            f.Ist($"{n}/12 Fehleingaben abgelehnt; Buchung {e.I("id")} ({HhMm(e.I("fromMin"))}–{HhMm(e.I("toMin"))}) unverändert; Summen identisch (Ist {st1["summary"].I("actual")}); {st1.L("entries").Count} Buchungen vorher und nachher.");
        }
        finally { await Nora.Del($"api/entries/{e.I("id")}"); }
    });

    [Fact(DisplayName = "TF-VA-08-01 · Warnung bei Ruhezeit unter 11 Stunden (ArG)")]
    public Task TF_VA_08_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-08", Prio = 2, Methode = "Grenzwertanalyse (10 h 59 min)", Testperson = "TP-01",
        Soll = "Arbeit bis 21:01 und am Folgetag ab 08:00 (Ruhezeit 10 h 59 min): Speichern möglich, Warnung erscheint.",
    }, async f =>
    {
        var d2 = await Testtage.FreierTag(Nora, vor: D); // Vortag ohne Buchungen
        var a = await Nora.Buchen(new { day = d2, from = "13:00", to = "21:01", projectId = P1, note = "TVZES-VA-08" });
        var folgetag = PlusTage(d2, 1);
        var b = await Nora.Buchen(new { day = folgetag, from = "08:00", to = "09:00", projectId = P1, note = "TVZES-VA-08" });
        foreach (var m in new[] { Monat(d2), Monat(folgetag) }.Distinct())
            foreach (var e in (await Nora.State(null, m)).L("entries").Where(x => x.S("note") == "TVZES-VA-08")) await Nora.Del($"api/entries/{e.I("id")}");
        f.Ist($"Speichern: {a.Status}/{b.Status}; Antwort ohne Inhalt (204), keine Warnung. Tempus prüft weder Ruhezeit noch Wochenhöchstarbeitszeit.");
        f.Hart.Gleich(b.Status, 204, "Speichern am Folgetag möglich");
        f.Hart.Passt(b.Text, "ruhezeit|warn", "Warnhinweis in der Antwort");
    });

    [Fact(DisplayName = "TF-VA-09-01 · Gleichzeitige Bearbeitung derselben Buchung in zwei Sitzungen")]
    public Task TF_VA_09_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-VA-09, Q06", Prio = 2, Methode = "Szenariotest (PC und Smartphone)", Testperson = "TP-01 mit zwei Sitzungen",
        Soll = "Zweite Speicherung auf veraltetem Stand führt zu Konfliktmeldung, keine Änderung geht unbemerkt verloren.",
    }, async f =>
    {
        var pc = Nora;
        await using var handy = await Sitzung.An("TP-01");
        f.Hart.Gleich((await pc.Buchen(new { day = D, from = "18:00", to = "19:00", projectId = P1, note = "TVZES-VA-09" })).Status, 204, "Vorbedingung Buchung 18:00–19:00");
        var e = (await k.Tagesbuchungen()).First(x => x.S("note") == "TVZES-VA-09");
        var a = await pc.Put($"api/entries/{e.I("id")}", new { day = D, from = "18:00", to = "19:30", pause = 0, projectId = P1, note = "TVZES-VA-09 PC" });
        var b = await handy.Put($"api/entries/{e.I("id")}", new { day = D, from = "18:00", to = "19:00", pause = 0, projectId = P2, note = "TVZES-VA-09 Handy" });
        var ende = (await k.Tagesbuchungen()).First(x => x.I("id") == e.I("id"));
        await pc.Del($"api/entries/{e.I("id")}");
        f.Ist($"PC speichert 18:00–19:30: {a.Status}; Smartphone (veralteter Stand) speichert: {b.Status}; Endstand {HhMm(ende.I("fromMin"))}–{HhMm(ende.I("toMin"))}, Notiz «{ende.S("note")}» → Änderung vom PC ohne Hinweis überschrieben.");
        f.Hart.Gleich(b.Status, 409, "Konflikt erkannt");
    });

    [Fact(DisplayName = "TF-ZE-10-01 · Stempeluhr: starten, doppelt starten, verwerfen, stoppen nach einer Minute")]
    public Task TF_ZE_10_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "F04, F03 (Pflichtenheft Tempus), FA-ZE-01", Prio = 1, Methode = "Zustandstest Uhr (gestoppt → läuft → gestoppt)", Testperson = "TP-18 (noemi.gasser)",
        Soll = "Start legt laufende Uhr an; zweiter Start abgelehnt; Buchung über laufende Uhr abgelehnt; Stopp vor voller Minute abgelehnt; Verwerfen ohne Buchung; Stopp nach ≥ 1 min erzeugt Buchung ab Startzeit.",
    }, async f =>
    {
        await using var s = await Sitzung.An("TP-18");
        var res = new List<string>();
        try
        {
            var heute = (await s.State()).S("today");
            async Task<int> Anzahl() => (await s.State(null, Monat(heute))).L("entries").Count;
            var n0 = await Anzahl();
            res.Add($"Start {(await s.Post("api/timer/start", new { projectId = P2, note = "TVZES-UHR" })).Status}");
            f.Hart.Wahr((await s.State())["timer"] is JsonObject, "laufende Uhr angelegt");
            var doppelt = await s.Post("api/timer/start", new { projectId = P1, note = "TVZES-UHR" });
            res.Add($"zweiter Start {doppelt.Beleg}");
            f.PruefeMeldung(doppelt, "läuft bereits");
            var sofort = await s.Post("api/timer/stop", new { pause = 0 });
            res.Add($"Stopp sofort {sofort.Beleg}");
            if (sofort.Status == 204) // Minutenwechsel zwischen Start und Stopp
            {
                foreach (var e in (await s.State(null, Monat(heute))).L("entries").Where(x => x.S("note") == "TVZES-UHR")) await s.Del($"api/entries/{e.I("id")}");
            }
            else
            {
                var verw = await s.Del("api/timer");
                res.Add($"Verwerfen {verw.Status}");
                f.Weich.Falsch((await s.State())["timer"] is JsonObject, "Uhr nach Verwerfen noch aktiv");
                f.Weich.Gleich(await Anzahl(), n0, "keine Buchung nach Verwerfen");
            }
            f.Hart.Gleich((await s.Post("api/timer/start", new { projectId = P2, note = "TVZES-UHR" })).Status, 204, "erneuter Start");
            var start = (await s.State())["timer"].I("fromMin");
            await Task.Delay(TimeSpan.FromSeconds(62));
            // F03: Buchung, die sich mit der laufenden Uhr überschneidet (Startminute bis jetzt)
            var ueber = await s.Buchen(new { day = heute, from = HhMm(start), to = HhMm(start + 1), projectId = P1, note = "TVZES-UHR" });
            res.Add($"Buchung über laufende Uhr {ueber.Beleg}");
            f.PruefeMeldung(ueber, "stempeluhr");
            var stopp = await s.Post("api/timer/stop", new { pause = 0 });
            f.Hart.Gleich(stopp.Status, 204, $"Stopp nach 62 s ({stopp.Text})");
            var neu = (await s.State(null, Monat(heute))).L("entries").Where(x => x.S("note") == "TVZES-UHR").ToList();
            f.Weich.Gleich(neu.Count, 1, "eine Buchung aus der Uhr");
            f.Weich.Gleich(neu.FirstOrDefault()?.IOpt("fromMin"), start, "Beginn = Startzeit der Uhr");
            f.Weich.GroesserGleich(neu.Count > 0 ? Netto(neu[0]) : 0, 1, "Dauer mindestens 1 min");
            if (neu.Count > 0) res.Add($"Stopp nach 62 s {stopp.Status}: Buchung {HhMm(neu[0].I("fromMin"))}–{HhMm(neu[0].I("toMin"))} Projekt {neu[0].S("project")}");
            foreach (var e in neu) await s.Del($"api/entries/{e.I("id")}");
        }
        finally
        {
            if ((await s.State())["timer"] is JsonObject) await s.Del("api/timer");
            f.Ist(string.Join(" | ", res));
        }
    });
}
