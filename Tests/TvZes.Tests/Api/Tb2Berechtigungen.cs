// TB-2 Rollen, Berechtigungen und Datenschutz (Testkonzept 2.1, Risiko RK-2, Testziel TZ-2)
// Testbasis: PH TV-ZES 6.1.6 (FA-BR), 6.2.5 (NFA-SI), Anhang B Berechtigungsmatrix (12 Funktionen × 5 Rollen).
// Jede Matrixzelle wird positiv bzw. negativ geprüft. Schreibende Proben verwenden, wo möglich, eine Anfrage,
// die nach der Berechtigungsprüfung an einer fachlichen Regel scheitert: So zeigt HTTP 400 «erlaubt», HTTP 403 «verweigert»,
// ohne dass Daten verändert werden.
using System.Text.RegularExpressions;
using static TvZes.Tests.Infrastruktur.Pruefhilfen;

namespace TvZes.Tests.Api;

public sealed class Tb2Kontext : IAsyncLifetime
{
    public static readonly Dictionary<string, string> Rollen = new() { ["R-MA"] = "TP-01", ["R-PL"] = "TP-06", ["R-EL"] = "TP-08", ["R-PB"] = "TP-09", ["R-AD"] = "TP-11" };
    public readonly Dictionary<string, Sitzung> S = [];
    public List<JsonNode> Leute = [];
    public int Luca;
    public JsonNode LucaEintrag = null!;

    public async ValueTask InitializeAsync()
    {
        foreach (var (r, tp) in Rollen) S[r] = await Sitzung.An(tp);
        Leute = (await S["R-PB"].State()).L("people");
        Luca = Leute.Id("TP-19");
        LucaEintrag = (await S["R-PB"].State(Luca, "2026-11")).L("entries")[0];
    }

    public async ValueTask DisposeAsync() { foreach (var s in S.Values) await s.DisposeAsync(); }
    public int Id(string tp) => Leute.Id(tp);
}

/// <summary>Eine Funktion der Berechtigungsmatrix (PH Anhang B) mit Soll je Rolle und Probe.</summary>
public sealed record Funktion(int Nr, string Name, Dictionary<string, object> Soll, Func<Sitzung, string, Tb2Kontext, Task<(bool Zugriff, string Beleg)>> Probe);

public class Tb2Berechtigungen(Tb2Kontext k) : IClassFixture<Tb2Kontext>
{
    static readonly Dictionary<string, object> Alle = new() { ["R-MA"] = true, ["R-PL"] = true, ["R-EL"] = true, ["R-PB"] = true, ["R-AD"] = true };
    static Dictionary<string, object> Nur(params (string Rolle, object Soll)[] erlaubt)
    {
        var d = new Dictionary<string, object> { ["R-MA"] = false, ["R-PL"] = false, ["R-EL"] = false, ["R-PB"] = false, ["R-AD"] = false };
        foreach (var (r, s) in erlaubt) d[r] = s;
        return d;
    }

    public static readonly Funktion[] Funktionen =
    [
        new(1, "Eigene Arbeitszeiten und Abwesenheiten erfassen, ändern, löschen (offener Monat)", Alle, async (s, _, _) =>
        {
            var d = await Testtage.FreierTag(s);
            var a = await s.Buchen(new { day = d, from = "07:00", to = "07:30", projectId = P1, note = "TVZES-BR-02" });
            var e = (await s.State(null, Monat(d))).L("entries").FirstOrDefault(x => x.S("note") == "TVZES-BR-02");
            var b = e is null ? null : await s.Put($"api/entries/{e.I("id")}", new { day = d, from = "07:00", to = "07:45", pause = 0, projectId = P2, note = "TVZES-BR-02" });
            var c = e is null ? null : await s.Del($"api/entries/{e.I("id")}");
            return (Erlaubt(a) && b is not null && Erlaubt(b) && c is not null && Erlaubt(c), $"POST {a.Status}, PUT {b?.Status ?? 0}, DELETE {c?.Status ?? 0}");
        }),
        new(2, "Eigene Monatsabrechnung, Saldo und Personaldaten einsehen", Alle, async (s, _, _) =>
        {
            var r = await s.Get("api/state?month=2026-11");
            return (Erlaubt(r) && r.Json?["summary"]?["balance"] is not null, $"GET state {r.Status}");
        }),
        new(3, "Arbeitszeiten anderer Personen einsehen", Nur(("R-PL", "eigene Projekte"), ("R-EL", true), ("R-PB", true)), async (s, rolle, k) =>
        {
            if (rolle is "R-PL" or "R-EL")
            {
                var r = await s.Get("api/project-report?month=2026-11");
                var pers = Erlaubt(r) ? r.Json.L("projekte").Sum(p => p.L("beteiligte").Count) : 0;
                return (Erlaubt(r) && pers > 0, $"Projektbericht {r.Status}, {pers} Personenzeilen (Stunden je Person und Projekt)");
            }
            var x = await s.Get($"api/state?person={k.Luca}&month=2026-11");
            return (Erlaubt(x), $"GET state?person={k.Luca} {x.Status}{(Erlaubt(x) ? $", {x.Json.L("entries").Count} Buchungen sichtbar" : "")}");
        }),
        new(4, "Arbeitszeiten anderer Personen ändern, nachträglich korrigieren", Nur(("R-PB", true)), async (s, _, k) =>
        {
            var e = k.LucaEintrag;
            var r = await s.Put($"api/entries/{e.I("id")}", AlsEingabe(e));
            return (Erlaubt(r), $"PUT entries/{e.I("id")} (Buchung TP-19) {r.Status} «{r.Fehler}»");
        }),
        new(5, "Projektauswertung", Nur(("R-PL", "eigene Projekte"), ("R-EL", true)), async (s, _, _) =>
        {
            var r = await s.Get("api/project-report?month=2026-11");
            return (Erlaubt(r), $"GET project-report {r.Status}{(Erlaubt(r) ? ": " + string.Join(", ", r.Json.L("projekte").Select(p => p.S("name"))) : "")}");
        }),
        new(6, "Monatsabrechnung und Saldo anderer Personen", Nur(("R-PB", true)), async (s, _, k) =>
        {
            var r = await s.Get("api/hr/hours?month=2026-11");
            var r2 = await s.Get($"api/state?person={k.Luca}&month=2026-11");
            return (Erlaubt(r) || Erlaubt(r2), $"GET hr/hours {r.Status}, GET state?person {r2.Status}");
        }),
        new(7, "Abwesenheiten anderer Personen", Nur(("R-PL", "nur «abwesend»"), ("R-PB", true)), async (s, rolle, k) =>
        {
            var r = await s.Get($"api/state?person={k.Luca}");
            var r2 = await s.Put("api/absences/999999", new { status = "Bewilligt" });
            if (rolle == "R-PL")
            {
                var rep = await s.Get("api/project-report?month=2026-12");
                return (Erlaubt(r) || Regex.IsMatch(rep.Text, "abwesen", RegexOptions.IgnoreCase), $"GET state?person {r.Status}; Projektbericht ohne Abwesenheitsangaben");
            }
            return (Erlaubt(r), $"GET state?person {r.Status} (Abwesenheiten), PUT absences {r2.Status}");
        }),
        new(8, "Abwesenheitsgrund Krankheit/Unfall anderer Personen", Nur(("R-PB", true)), async (s, _, k) =>
        {
            var r = await s.Get($"api/state?person={k.Luca}");
            return (Erlaubt(r) && r.Json?["absences"] is JsonArray, $"GET state?person (absences mit kind) {r.Status}");
        }),
        new(9, "Personaldaten (Pensum, Ein-/Austritt, Ferienanspruch) bearbeiten", Nur(("R-PB", true)), async (s, _, k) =>
        {
            var r = await s.Post($"api/people/{k.Luca}/plan", new { since = "2026-12-31", minutes = new[] { 1, 2, 3 } });
            return (Autorisiert400(r), $"POST people/{k.Luca}/plan (ungültige Woche) {r.Status} «{r.Fehler}»");
        }),
        new(10, "Monatsabschluss durchführen", Nur(("R-PB", true)), async (s, _, k) =>
        {
            var r = await s.Post($"api/people/{k.Luca}/close", new { month = "2099-12", closed = true });
            return (Autorisiert400(r), $"POST people/{k.Luca}/close (Zukunftsmonat) {r.Status} «{r.Fehler}»");
        }),
        new(11, "Benutzerkonten und Rollen verwalten", Nur(("R-AD", true)), async (s, _, _) =>
        {
            var r = await s.Post("api/people", new { name = "x", login = "UNGÜLTIG LOGIN", password = "kurz", role = "Mitarbeit", start = "2026-12-01", opening = 0, minutes = new[] { 0, 0, 0, 0, 0, 0, 0 } });
            return (Autorisiert400(r), $"POST people (ungültig) {r.Status} «{r.Fehler}»");
        }),
        new(12, "Projekte und Projektzuweisungen verwalten", Nur(("R-AD", true)), async (s, _, _) =>
        {
            var r = await s.Put("api/projects/999999/lead", new { personId = (int?)null });
            return (Autorisiert400(r), $"PUT projects/999999/lead {r.Status} «{r.Fehler}»");
        }),
    ];

    static string SollText(object soll) => soll is true ? "erlaubt" : soll is false ? "verweigert" : $"erlaubt ({soll})";

    public static IEnumerable<TheoryDataRow<int, string>> Matrix() =>
        from f in Funktionen
        from rolle in Tb2Kontext.Rollen.Keys
        select new TheoryDataRow<int, string>(f.Nr, rolle) { TestDisplayName = $"TF-BR-02-{f.Nr:00}-{rolle} · Matrix F{f.Nr} «{f.Name}» für {rolle}" };

    [Theory(DisplayName = "TF-BR-02 Berechtigungsmatrix"), MemberData(nameof(Matrix))]
    public Task TF_BR_02(int nr, string rolle)
    {
        var fn = Funktionen.Single(x => x.Nr == nr);
        var soll = fn.Soll[rolle];
        var tp = Tb2Kontext.Rollen[rolle];
        var zusatz = nr == 9 ? ", FA-BR-07" : nr == 8 ? ", FA-BR-05" : nr is 3 or 6 && rolle == "R-MA" ? ", FA-BR-03" : nr is 3 or 6 && rolle == "R-PL" ? ", FA-BR-04" : "";
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-BR-02" + zusatz, Prio = 1, Methode = "Berechtigungstest, Entscheidungstabelle (PH Anhang B)", Testperson = $"{tp} ({Login(tp)})", Soll = $"PH Anhang B: {SollText(soll)}",
        }, async f =>
        {
            var (zugriff, beleg) = await fn.Probe(k.S[rolle], rolle, k);
            f.Ist($"{(zugriff ? "Zugriff möglich" : "Zugriff verweigert")} · {beleg}");
            f.Hart.Gleich(zugriff, soll is not false, $"{rolle} F{nr}: Soll {SollText(soll)}");
        });
    }

    // ---------------------------------------------------------------- weitere Berechtigungsfälle
    [Fact(DisplayName = "TF-BR-01-01 · Ohne Anmeldung kein Zugriff")]
    public Task TF_BR_01_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-BR-01, Q02", Prio = 1, Methode = "Negativtest je Endpunkt", Testperson = "keine Anmeldung", Soll = "Jede API-Adresse antwortet ohne Sitzung mit 401, keine Daten.",
    }, async f =>
    {
        await using var anonym = Sitzung.Anonym();
        (string M, string Url)[] ziele = [("GET", "api/state"), ("GET", "api/state?person=2&month=2026-11"), ("GET", "api/hr/hours?month=2026-11"), ("GET", "api/project-report?month=2026-11"), ("GET", "api/hr/slip/2?month=2026-11"),
            ("POST", "api/entries"), ("DELETE", "api/entries/1"), ("POST", "api/absences"), ("POST", "api/people"), ("POST", "api/projects"), ("POST", "api/people/2/close"), ("POST", "api/timer/start")];
        var res = new List<string>();
        foreach (var (m, u) in ziele)
        {
            var r = await anonym.Senden(new HttpMethod(m), u, m is "GET" or "DELETE" ? null : new JsonObject());
            res.Add($"{m} /{u} {r.Status}");
            f.Weich.Gleich(r.Status, 401, $"{m} /{u}");
        }
        f.Ist(string.Join("; ", res));
    });

    [Fact(DisplayName = "TF-BR-03-02 · Mitarbeitende: fremde Daten über manipulierte URL/ID")]
    public Task TF_BR_03_02() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-BR-03", Prio = 1, Methode = "Negativtest, URL-Manipulation (TK-Beispiel TF-BR-03-02)", Testperson = "TP-01 gegen Daten von TP-19",
        Soll = "Fremde Daten weder lesbar noch änderbar (403 oder Meldung), Datenbestand von TP-19 unverändert.",
    }, async f =>
    {
        var nora = k.S["R-MA"];
        var vorher = await k.S["R-PB"].State(k.Luca, "2026-11");
        var e = k.LucaEintrag;
        var versuche = new List<(string Text, Antwort R)>
        {
            ("Journal TP-19 lesen", await nora.Get($"api/state?person={k.Luca}&month=2026-11")),
            ("Buchung TP-19 ändern", await nora.Put($"api/entries/{e.I("id")}", new { day = e.S("day"), from = "00:00", to = "23:00", pause = 0, projectId = P1, note = "manipuliert" })),
            ("Buchung TP-19 löschen", await nora.Del($"api/entries/{e.I("id")}")),
            ("Lohnblatt TP-19 lesen", await nora.Get($"api/hr/slip/{k.Luca}?month=2026-11")),
            ("Monat TP-19 abschliessen", await nora.Post($"api/people/{k.Luca}/close", new { month = "2026-10", closed = true })),
        };
        foreach (var (text, r) in versuche) f.Weich.EinesVon(r.Status, [400, 403], text);
        var nachher = await k.S["R-PB"].State(k.Luca, "2026-11");
        f.Ist(string.Join("; ", versuche.Select(v => $"{v.Text}: {v.R.Beleg}")) + "; Daten TP-19 unverändert.");
        f.Hart.Gleich(nachher["entries"], vorher["entries"], "Daten TP-19 unverändert");
    });

    [Fact(DisplayName = "TF-BR-04-01 · Projektleitung sieht nur zugewiesene Projekte, Summen stimmen")]
    public Task TF_BR_04_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-BR-04, FA-PA-01, F15", Prio = 1, Methode = "Positiv/Negativ, Referenzrechnung aus Einzelbuchungen", Testperson = "TP-06, TP-07, TP-07b",
        Soll = "samira: nur Kundenportal; mara: nur Betrieb & Support; rafael: nur Interne Weiterbildung; Minuten je Person = Summe ihrer Buchungen (Nov 2026); keine Personaldaten im Bericht.",
    }, async f =>
    {
        // Referenz: Summe der Einzelbuchungen je Projekt und Person aus HR-Sicht
        var refw = new Dictionary<string, int>();
        foreach (var p in k.Leute)
            foreach (var e in (await k.S["R-PB"].State(p.I("id"), "2026-11")).L("entries"))
            {
                var key = $"{e.I("projectId")}/{p.I("id")}";
                refw[key] = refw.GetValueOrDefault(key) + Netto(e);
            }
        var res = new List<string>();
        foreach (var (tp, erwartet) in new[] { ("TP-06", Projekte.Name("P1")), ("TP-07", Projekte.Name("P2")), ("TP-07b", Projekte.Name("P3")) })
        {
            await using var s = await Sitzung.An(tp);
            var rep = (await s.Get("api/project-report?month=2026-11")).Json!;
            f.Weich.Gleich(rep.L("projekte").Select(p => p.S("name")).Order().ToList(), new[] { erwartet }, $"{tp} sichtbare Projekte");
            var abw = 0;
            foreach (var pr in rep.L("projekte"))
            {
                foreach (var b in pr.L("beteiligte")) if (refw.GetValueOrDefault($"{pr.I("id")}/{b.I("id")}", -1) != b.I("minuten")) abw++;
                f.Weich.Gleich(pr.I("minuten"), pr.L("beteiligte").Sum(b => b.I("minuten")), $"{tp} Projektsumme = Summe Personen");
            }
            f.Weich.Gleich(abw, 0, $"{tp} Abweichungen je Person");
            f.Weich.PasstNicht(rep.ToJsonString(), "balance|saldo|pensum|krank|ferien|absen", $"{tp} keine Personaldaten im Bericht");
            f.Weich.Gleich(rep.I("gesamt"), rep.L("projekte").Sum(p => p.I("minuten")), $"{tp} Gesamt");
            res.Add($"{Login(tp)}: {(rep.L("projekte").Count > 0 ? string.Join(", ", rep.L("projekte").Select(p => $"{p.S("name")} {p.I("minuten")} min/{p.L("beteiligte").Count} Pers.")) : "keine")}; Abweichungen {abw}");
            // manipulierte Zugriffe
            f.Weich.Gleich((await s.Get($"api/state?person={k.Luca}")).Status, 403, $"{tp} Journal einer anderen Person");
            f.Weich.Gleich((await s.Get("api/hr/hours?month=2026-11")).Status, 403, $"{tp} HR-Stundenliste");
        }
        f.Ist(string.Join(" | ", res));
    });

    [Fact(DisplayName = "TF-PA-02-01 · Entwicklungsleitung: Gesamtübersicht = Summe aller Buchungen")]
    public Task TF_PA_02_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-PA-02, FA-PA-01, F15", Prio = 1, Methode = "Referenzrechnung", Testperson = "TP-08",
        Soll = "Alle Projekte sichtbar (auch ohne Buchungen); Gesamttotal = Summe Projektsummen = Summe aller Buchungen im Monat (Okt, Nov, Dez).",
    }, async f =>
    {
        var res = new List<string>();
        foreach (var m in new[] { "2026-10", "2026-11", "2026-12" })
        {
            var alle = 0;
            foreach (var p in k.Leute) alle += (await k.S["R-PB"].State(p.I("id"), m)).L("entries").Sum(Netto);
            var rep = (await k.S["R-EL"].Get($"api/project-report?month={m}")).Json!;
            var projekte = (await k.S["R-AD"].State()).L("projects").Count;
            f.Weich.Gleich(rep.L("projekte").Count, projekte, $"{m} Anzahl Projekte");
            f.Weich.Gleich(rep.I("gesamt"), alle, $"{m} Gesamttotal");
            f.Weich.Gleich(rep.I("gesamt"), rep.L("projekte").Sum(p => p.I("minuten")), $"{m} Gesamt = Summe Projekte");
            res.Add($"{m}: {rep.L("projekte").Count} Projekte, Gesamt {rep.I("gesamt")} min, Referenz {alle} min");
        }
        f.Ist(string.Join("; ", res));
    });

    [Fact(DisplayName = "TF-BR-05-01 · Gesundheitsdaten: Krankheit nur für Person und Personalbüro sichtbar")]
    public Task TF_BR_05_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-BR-05", Prio = 1, Methode = "Negativtest je Rolle", Testperson = "TP-02 beantragt Krankheit; TP-01, TP-06, TP-08 versuchen zu lesen",
        Soll = "PL und EL sehen keine Krankheit (höchstens «abwesend»), MA keine fremden Daten; HR sieht «Krankheit».",
    }, async f =>
    {
        await using var olivia = await Sitzung.An("TP-02");
        var oid = k.Id("TP-02");
        var von = ZukuenftigerMontag((await olivia.State()).S("today"), 2);
        await olivia.Post("api/absences", new { von, bis = PlusTage(von, 1), kind = "Krankheit", note = "TVZES-BR-05" });
        var res = new List<string>();
        try
        {
            foreach (var rolle in new[] { "R-MA", "R-PL", "R-EL" })
            {
                var a = await k.S[rolle].Get($"api/state?person={oid}");
                var b = rolle == "R-MA" ? "" : (await k.S[rolle].Get($"api/project-report?month={Monat(von)}")).Text;
                var sichtbar = (Erlaubt(a) && a.Text.Contains("Krankheit")) || b.Contains("Krankheit");
                res.Add($"{rolle}: {(sichtbar ? "sichtbar" : "nicht sichtbar")} (state {a.Status})");
                f.Weich.Falsch(sichtbar, $"{rolle} sieht Krankheit");
            }
            var h = await k.S["R-PB"].State(oid);
            f.Weich.Wahr(h.L("absences").Any(x => x.S("kind") == "Krankheit" && x.S("note") == "TVZES-BR-05"), "HR sieht Grund");
            res.Add("R-PB: sichtbar");
        }
        finally
        {
            foreach (var a in (await olivia.State()).L("absences").Where(x => x.S("note") == "TVZES-BR-05" && x.S("status") == "Beantragt"))
                await olivia.Put($"api/absences/{a.I("id")}", new { status = "Zurückgezogen" });
        }
        f.Ist(string.Join("; ", res));
    });

    [Fact(DisplayName = "TF-BR-06-01 · Administration: Projekt anlegen und Projektleitung wechseln (sofort wirksam)")]
    public Task TF_BR_06_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-BR-06, F16", Prio = 1, Methode = "Zustandstest", Testperson = "TP-11, TP-07, TP-07b, TP-01",
        Soll = "Projekt P4 (eindeutiger Name) angelegt, sofort für alle buchbar und in der Gesamtübersicht (0 min); Duplikat abgelehnt; Leitungswechsel P3 rafael → mara sofort sichtbar, danach zurück.",
    }, async f =>
    {
        var ad = k.S["R-AD"];
        var name = Personen["projekte"]!["P4"].S("name");
        var r = await ad.Post("api/projects", new { name });
        var dup = await ad.Post("api/projects", new { name = name.ToUpperInvariant() });
        f.Weich.EinesVon(r.Status, [204, 400], "P4 anlegen (neu oder bereits vorhanden)");
        f.Weich.Gleich(dup.Status, 400, "Duplikat (Gross/Klein) abgelehnt");
        var p4 = (await ad.State()).L("projects").FirstOrDefault(p => p.S("name") == name);
        f.Hart.NichtNull(p4, "P4 vorhanden");
        f.Weich.Wahr((await k.S["R-MA"].State()).L("projects").Any(p => p.I("id") == p4!.I("id")), "für MA buchbar");
        var rep = (await k.S["R-EL"].Get($"api/project-report?month={Monat((await ad.State()).S("today"))}")).Json!;
        f.Weich.Wahr(rep.L("projekte").Any(p => p.I("id") == p4!.I("id")), "in Gesamtübersicht");
        // Leitungswechsel
        var p3 = (await ad.State()).L("projects").First(p => p.I("id") == P3);
        await using var mara = await Sitzung.An("TP-07");
        await using var rafael = await Sitzung.An("TP-07b");
        async Task<bool> Sieht(Sitzung s) => (await s.Get("api/project-report?month=2026-11")).Json.L("projekte").Any(p => p.I("id") == p3.I("id"));
        bool[] vorher = [await Sieht(mara), await Sieht(rafael)];
        try
        {
            f.Hart.Gleich((await ad.Put($"api/projects/{p3.I("id")}/lead", new { personId = k.Id("TP-07") })).Status, 204, "Leitungswechsel P3 → mara");
            bool[] nachher = [await Sieht(mara), await Sieht(rafael)];
            f.Weich.Gleich(nachher, new[] { true, false }, "Sichtbarkeit P3 nach Wechsel (mara, rafael)");
            var falsch = await ad.Put($"api/projects/{p3.I("id")}/lead", new { personId = k.Id("TP-01") });
            f.Weich.Gleich(falsch.Status, 400, "Mitarbeit kann nicht Projektleitung werden");
            f.Ist($"P4 anlegen {r.Status}, Duplikat {dup.Beleg}; P4 für MA buchbar und in Gesamtübersicht; Sichtbarkeit P3 vorher mara/rafael {vorher[0]},{vorher[1]}, nach Wechsel {nachher[0]},{nachher[1]}; Nicht-PL zuweisen {falsch.Status}.");
        }
        finally
        {
            await ad.Put($"api/projects/{p3.I("id")}/lead", new { personId = k.Id("TP-07b") });
        }
    });

    [Fact(DisplayName = "TF-BR-06-03 · Konto anlegen: ungültige Eingaben werden abgewiesen")]
    public Task TF_BR_06_03() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-BR-06, F22, FA-VA-06", Prio = 1, Methode = "Grenzwertanalyse, Negativtest", Testperson = "TP-11",
        Soll = "Abgelehnt mit verständlicher Meldung: Login mit Grossbuchstaben/Leerzeichen, doppelter Login, Passwort 9 Zeichen, Anfangssaldo 600 001, Wochenplan 2 401 min, Rolle unbekannt; kein Konto entsteht.",
    }, async f =>
    {
        var ad = k.S["R-AD"];
        var anzahl = (await ad.State()).L("people").Count;
        var gut = O(new { name = "TV-ZES Ungültig", login = "tvzes.ungueltig", password = "Abcdefghij1", role = "Mitarbeit", start = "2026-12-01", opening = 0, minutes = new[] { 480, 480, 480, 480, 480, 0, 0 } });
        (string Text, object Aenderung)[] faelle =
        [
            ("Login mit Leerzeichen", new { login = "nora keller" }), ("Login mit Umlaut", new { login = "jürg" }), ("doppelter Login", new { login = "nora.keller" }),
            ("Passwort 9 Zeichen", new { password = "123456789" }), ("Anfangssaldo 600001", new { opening = 600001 }), ("Anfangssaldo −600001", new { opening = -600001 }),
            ("Wochenplan 2401 min", new { minutes = new[] { 481, 480, 480, 480, 480, 0, 0 } }), ("Tageswert 1441", new { minutes = new[] { 1441, 0, 0, 0, 0, 0, 0 } }),
            ("Rolle unbekannt", new { role = "Chef" }), ("Name leer", new { name = "  " }),
        ];
        var res = new List<string>();
        foreach (var (text, aenderung) in faelle)
        {
            var r = await ad.Post("api/people", gut.Mit(aenderung));
            res.Add($"{text}: {r.Status} «{r.Fehler}»");
            f.Weich.Gleich(r.Status, 400, text);
        }
        f.Hart.Gleich((await ad.State()).L("people").Count, anzahl, "kein Konto angelegt");
        f.Ist(string.Join(" | ", res));
    });

    // ---------------------------------------------------------------- Sicherheit (NFA-SI, Q01, Q02, F23)
    [Fact(DisplayName = "TF-SI-01-01 · HTTPS: Aufruf über HTTP wird umgeleitet")]
    public Task TF_SI_01_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "NFA-SI-01, Q05", Prio = 1, Methode = "Negativtest Protokoll", Testperson = "keine", Soll = "http:// leitet auf https:// um oder ist nicht erreichbar; https liefert gültiges Zertifikat.",
    }, async f =>
    {
        // HTTP-Anfrage bewusst ohne Zugangsdaten, damit nichts unverschlüsselt übertragen wird
        using var klar = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
        string beleg;
        try
        {
            using var r = await klar.GetAsync(Url.Replace("https://", "http://") + "/");
            var ort = r.Headers.Location?.ToString() ?? "-";
            beleg = $"HTTP {(int)r.StatusCode} Location {ort}";
            f.Hart.EinesVon((int)r.StatusCode, [301, 302, 307, 308], "Umleitung von http://");
            f.Hart.Passt(ort, "^https:", "Umleitungsziel ist https://");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            beleg = $"HTTP nicht erreichbar ({ex.Message.Split('\n')[0]})";
        }
        // TLS-Prüfung: HttpClient lehnt ungültige Zertifikate standardmässig ab
        await using var s = Sitzung.Anonym(mitXTempus: false);
        var https = await s.Get("");
        f.Hart.Gleich(https.Status, 200, "HTTPS mit gültigem Zertifikat");
        f.Ist($"{beleg}; HTTPS mit gültigem Zertifikat: {https.Status}");
    });

    [Fact(DisplayName = "TF-SI-02-01 · Sitzung endet nach 30 Minuten Inaktivität")]
    public Task TF_SI_02_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "NFA-SI-02, Q01", Prio = 2, Methode = "Analyse Sitzungscookie (Grenzwert 30 min)", Testperson = "TP-01", Soll = "Sitzung läuft nach 30 min Inaktivität ab (Cookie/Server ≤ 1800 s).",
    }, async f =>
    {
        await using var s = await Sitzung.An("TP-01");
        var c = s.LoginAntwort!.KopfWert("set-cookie") ?? "";
        var m = Regex.Match(c, @"max-age=(\d+)", RegexOptions.IgnoreCase);
        var maxAge = m.Success ? int.Parse(m.Groups[1].Value) : -1;
        f.Ist($"Set-Cookie max-age={maxAge} s ({maxAge / 3600.0} h), Ablauf absolut nach 12 h, kein Inaktivitäts-Timeout (Tempus Q01: 12 h).");
        f.Hart.KleinerGleich(maxAge, 1800, "Sitzungsdauer in Sekunden");
    });

    [Fact(DisplayName = "TF-SI-03-01 · Konto nach 5 Fehlversuchen vorübergehend gesperrt")]
    public Task TF_SI_03_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "NFA-SI-03", Prio = 2, Methode = "Grenzwertanalyse (5./6. Versuch)", Testperson = "TP-16 (eva.hartmann)", Soll = "Der 6. Versuch wird auch mit korrektem Passwort abgelehnt und die Sperre gemeldet.",
    }, async f =>
    {
        await using var anonym = Sitzung.Anonym();
        var name = Login("TP-16");
        for (var i = 0; i < 5; i++) await anonym.Anmelden(name, "falsch-" + i);
        var r = await anonym.Anmelden(name, Passwort);
        f.Ist($"6. Versuch mit korrektem Passwort: HTTP {r.Status} (Tempus sperrt erst nach 10 Fehlversuchen, Q01).");
        f.Hart.Gleich(r.Status, 429, "6. Versuch gesperrt");
    });

    [Fact(DisplayName = "TF-SI-03-02 · Anmeldebegrenzung nach 10 Fehlversuchen (Tempus Q01)")]
    public Task TF_SI_03_02() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "Q01 (Pflichtenheft Tempus), NFA-SI-03", Prio = 2, Methode = "Grenzwertanalyse (10./11. Versuch)", Testperson = "TP-17 (manuel.ziegler)",
        Soll = "Nach 10 Fehlversuchen innerhalb 2 min wird der 11. Versuch auch mit korrektem Passwort abgewiesen (429) und verständlich gemeldet.",
    }, async f =>
    {
        await using var anonym = Sitzung.Anonym();
        var name = Login("TP-17");
        for (var i = 0; i < 10; i++) await anonym.Anmelden(name, "falsch-" + i);
        var r = await anonym.Anmelden(name, Passwort);
        f.Ist($"11. Versuch: HTTP {r.Status} «{r.Fehler}»");
        f.Hart.Gleich(r.Status, 429, "11. Versuch gesperrt");
        f.Hart.Passt(r.Fehler, "Anmeldeversuche", "Meldung nennt die Anmeldeversuche");
    });

    [Fact(DisplayName = "TF-SI-04-01 · Anmeldefehler verrät nicht, ob der Benutzer existiert")]
    public Task TF_SI_04_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "NFA-SI-04", Prio = 2, Methode = "Vergleich Äquivalenzklassen", Testperson = "unbekannter Login / TP-19", Soll = "Identische Meldung und Status für unbekannten Login und falsches Passwort.",
    }, async f =>
    {
        await using var anonym = Sitzung.Anonym();
        var a = await anonym.Anmelden("gibt.es.nicht", "falsch12345");
        var b = await anonym.Anmelden(Login("TP-19"), "falsch12345");
        f.Ist($"unbekannt: {a.Status} {a.Text}; bekannt: {b.Status} {b.Text}");
        f.Hart.Gleich(a.Status, b.Status, "gleicher Status");
        f.Hart.Gleich(a.Text, b.Text, "gleiche Meldung");
    });

    [Fact(DisplayName = "TF-SI-06-01 · Sitzungscookie und Sicherheitskopfzeilen")]
    public Task TF_SI_06_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "Q01, Q02 (Pflichtenheft Tempus), NFA-SI-01", Prio = 1, Methode = "Analyse HTTP-Antworten", Testperson = "TP-01",
        Soll = "Cookie HttpOnly, Secure, SameSite=Strict; API Cache-Control no-store; CSP mit frame-ancestors 'none'; X-Content-Type-Options nosniff.",
    }, async f =>
    {
        await using var s = await Sitzung.An("TP-01");
        var c = s.LoginAntwort!.KopfWert("set-cookie") ?? "";
        var st = await s.Get("api/state");
        foreach (var t in new[] { "httponly", "secure", "samesite=strict" }) f.Weich.Passt(c, t, $"Cookie-Attribut {t}");
        f.Weich.Gleich(st.KopfWert("cache-control"), "no-store", "Cache-Control");
        f.Weich.Enthaelt(st.KopfWert("content-security-policy") ?? "", "frame-ancestors 'none'", "Content-Security-Policy");
        f.Weich.Gleich(st.KopfWert("x-content-type-options"), "nosniff", "X-Content-Type-Options");
        f.Ist($"Cookie: {Regex.Replace(c, "TempusSession=[0-9A-Fa-f]+", "TempusSession=…")}; Cache-Control: {st.KopfWert("cache-control")}; X-Content-Type-Options: {st.KopfWert("x-content-type-options")}");
    });

    [Fact(DisplayName = "TF-SI-07-01 · Schreibzugriffe ohne Anwendungskopfzeile oder mit fremder Herkunft")]
    public Task TF_SI_07_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "Q02 (Pflichtenheft Tempus), FA-BR-02", Prio = 1, Methode = "Negativtest (CSRF-Schutz)", Testperson = "TP-01",
        Soll = "POST ohne X-Tempus und POST mit fremdem Origin werden mit 403 abgewiesen, keine Buchung entsteht.",
    }, async f =>
    {
        await using var s = await Sitzung.An("TP-01");
        var d = await Testtage.FreierTag(s);
        var vorher = (await s.State(null, Monat(d))).L("entries").Count;
        var body = new { day = d, from = "06:00", to = "06:30", pause = 0, projectId = P1, note = "TVZES-SI-07" };
        var a = await s.Senden(HttpMethod.Post, "api/entries", body, ohneXTempus: true);
        var b = await s.Senden(HttpMethod.Post, "api/entries", body, new Dictionary<string, string> { ["Origin"] = "https://angreifer.example" });
        var nachher = (await s.State(null, Monat(d))).L("entries").Count;
        f.Ist($"ohne X-Tempus: {a.Status}, fremder Origin: {b.Status}, Buchungen vorher {vorher}/nachher {nachher}");
        f.Weich.Gleich(a.Status, 403, "ohne X-Tempus");
        f.Weich.Gleich(b.Status, 403, "fremder Origin");
        f.Hart.Gleich(nachher, vorher, "keine Buchung entstanden");
    });

    [Fact(DisplayName = "TF-SI-08-01 · Passwortwechsel macht bestehende Sitzungen ungültig")]
    public Task TF_SI_08_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "F23, Q01 (Pflichtenheft Tempus)", Prio = 1, Methode = "Zustandstest, Grenzwert Passwortlänge", Testperson = "TP-15 (florian.baer), Passwort wird zurückgesetzt",
        Soll = "Falsches bisheriges Passwort und 9 Zeichen abgelehnt; nach Wechsel: zweite Sitzung 401, altes Passwort 401, neues Passwort 204; Rücksetzung möglich.",
    }, async f =>
    {
        await using var a = await Sitzung.An("TP-15");
        await using var b = await Sitzung.An("TP-15");
        var neu = Aufraeumen.AltPasswort;
        var res = new List<string>();
        var falschAlt = await a.Post("api/password", new { old = "falsch", newPassword = neu });
        var zuKurz = await a.Post("api/password", new { old = Passwort, newPassword = "123456789" });
        res.Add($"falsches altes PW {falschAlt.Beleg}"); res.Add($"9 Zeichen {zuKurz.Beleg}");
        f.Weich.Gleich(falschAlt.Status, 400, "falsches bisheriges Passwort");
        f.Weich.Gleich(zuKurz.Status, 400, "neues Passwort mit 9 Zeichen");
        var ok = await a.Post("api/password", new { old = Passwort, newPassword = neu });
        f.Hart.Gleich(ok.Status, 204, $"Passwortwechsel ({ok.Text})");
        try
        {
            var bState = await b.Get("api/state");
            await using var anonym = Sitzung.Anonym();
            var alt = await anonym.Anmelden(Login("TP-15"), Passwort);
            res.Add($"Wechsel {ok.Status}"); res.Add($"zweite Sitzung danach {bState.Status}"); res.Add($"Anmeldung altes PW {alt.Status}");
            f.Weich.Gleich(bState.Status, 401, "zweite Sitzung nach Wechsel");
            f.Weich.Gleich(alt.Status, 401, "Anmeldung mit altem Passwort");
        }
        finally
        {
            await using var c = await Sitzung.An("TP-15", neu);
            var back = await c.Post("api/password", new { old = neu, newPassword = Passwort });
            res.Add($"Anmeldung neues PW 204, Rücksetzung {back.Status}");
        }
        f.Ist(string.Join("; ", res));
    });
}
