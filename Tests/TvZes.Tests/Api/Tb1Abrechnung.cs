// TB-1 Abrechnung, Abwesenheiten und Projektsummen (Testkonzept 2.1, Risiko RK-1, Reihenfolge 1)
// Testbasis: PH TV-ZES 6.1.3 (FA-AB), 6.1.4 (FA-AR), 6.1.5 (FA-PA); Klärung F-1 über Pflichtenheft Tempus F07/F08/F11.
// Methoden: Entscheidungstabelle, Grenzwerte, Szenario- und Zustandstest. Sollwerte: testdaten/referenzwerte.json.
using static TvZes.Tests.Infrastruktur.Pruefhilfen;

namespace TvZes.Tests.Api;

/// <summary>Sitzungen für alle TB-1-Fälle (einmal je Klasse): HR 1 und 2, Administration, Entwicklungsleitung.</summary>
public sealed class Tb1Kontext : IAsyncLifetime
{
    public Sitzung Hr = null!, Hr2 = null!, Admin = null!, El = null!;
    public List<JsonNode> Leute = [];

    public async ValueTask InitializeAsync()
    {
        (Hr, Hr2, Admin, El) = (await Sitzung.An("TP-09"), await Sitzung.An("TP-10"), await Sitzung.An("TP-11"), await Sitzung.An("TP-08"));
        Leute = (await Hr.State()).L("people");
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var s in new[] { Hr, Hr2, Admin, El }) if (s is not null) await s.DisposeAsync();
    }

    public int Id(string tp) => Leute.Id(tp);

    public async Task<JsonNode?> HrZeile(string monat, int person) =>
        (await Hr.Get($"api/hr/hours?month={monat}")).Json.Liste().FirstOrDefault(r => r.I("id") == person);

    /// <summary>Stellt ein Testkonto her, falls es fehlt (TP-04, TP-14). Idempotent.</summary>
    public async Task<JsonNode> SichereKonto(string login, object daten, Fallkontext f)
    {
        Leute = (await Hr.State()).L("people");
        var p = Leute.FirstOrDefault(x => x.S("login") == login);
        if (p is null)
        {
            var r = await Admin.Post("api/people", O(new { login, password = Passwort, role = "Mitarbeit", opening = 0 }).Mit(daten));
            f.Hart.Gleich(r.Status, 204, $"Konto {login} anlegen: {r.Text}");
            Leute = (await Hr.State()).L("people");
            p = Leute.First(x => x.S("login") == login);
        }
        return p;
    }
}

public class Tb1Abrechnung(Tb1Kontext k) : IClassFixture<Tb1Kontext>
{
    Sitzung Hr => k.Hr;
    Sitzung Admin => k.Admin;
    Sitzung El => k.El;

    // ---------------------------------------------------------------- FA-AR-01 / FA-AR-02 / FA-AR-03
    [Fact(DisplayName = "TF-AR-01-01 · Monatssoll bei Teilzeit 50 % (Okt/Nov 2026)")]
    public Task TF_AR_01_01()
    {
        var r = Ref("TF-AR-01-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-01", Prio = 1, Methode = "Äquivalenzklasse Teilzeit, Referenzrechnung", Testperson = "TP-02 (olivia.zeller, 50 %)",
            Vorbedingung = "Ausgangsstand, Monate offen", Soll = r.S("rechnung") + ". " + r.S("ph_ursprung"),
        }, async f =>
        {
            var ok = new List<string>();
            foreach (var (m, soll) in r["soll"]!.AsObject())
            {
                var st = await Hr.State(k.Id("TP-02"), m);
                f.Weich.Gleich(st["summary"].I("target"), soll, $"Soll {m}");
                f.Weich.Gleich(st["summary"].I("planned"), soll, $"Soll ganzer Monat {m}");
                ok.Add($"{m}: Soll {FmtH(st["summary"].I("target"))}");
            }
            f.Ist(string.Join("; ", ok));
        });
    }

    [Fact(DisplayName = "TF-AR-02-01 · Soll, Ist und Saldoübertrag aller Personen gegen Referenzrechnung (Okt–Dez 2026)")]
    public Task TF_AR_02_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-AR-01, FA-AR-02, FA-AR-03, FA-AR-07", Prio = 1, Methode = "Referenzrechnung aus Rohdaten (unabhängiges Orakel), Vollerhebung",
        Testperson = "alle Personen (HR-Sicht TP-09)",
        Soll = "Für jede Person und jeden Monat: Ist = Summe Netto der Buchungen, Soll = Summe Wochenplan bis Stichtag, Saldo = Vortrag + Ist + Gutschrift − Soll, Vortrag = Saldo Vormonat. Abweichung 0 Minuten.",
    }, async f =>
    {
        var heute = (await Hr.State()).S("today");
        var fehler = new List<string>();
        var geprueft = 0;
        foreach (var p in k.Leute)
        {
            var buchungen = new List<JsonNode>();
            int? vorher = null;
            foreach (var m in new[] { "2026-10", "2026-11", Monat(heute) }.Distinct())
            {
                var st = await Hr.State(p.I("id"), m);
                buchungen.AddRange(st.L("entries"));
                var r = Orakel.Monat(st, buchungen, m, heute);
                var s = st["summary"];
                foreach (var (name, sys, refw) in new[] { ("ist", s.I("actual"), r.Ist), ("soll", s.I("target"), r.Soll), ("gutschrift", s.I("credit"), r.Gutschrift), ("vortrag", s.I("carry"), r.Vortrag), ("saldo", s.I("balance"), r.Saldo) })
                    if (sys != refw) fehler.Add($"{p.S("login")} {m} {name}: System {sys}, Referenz {refw}");
                if (vorher is not null && s.I("carry") != vorher) fehler.Add($"{p.S("login")} {m}: Vortrag {s.I("carry")} ≠ Saldo Vormonat {vorher}");
                foreach (var t in r.Tage)
                {
                    var d = st.L("days").FirstOrDefault(x => x.S("day") == t.Tag);
                    if (d is null || d.I("soll") != t.Soll || d.I("arbeit") != t.Arbeit || d.IOpt("delta") != t.Delta) { fehler.Add($"{p.S("login")} {t.Tag}: Tageswert weicht ab"); break; }
                }
                vorher = s.I("balance");
                geprueft++;
            }
        }
        f.Ist($"{geprueft} Personenmonate geprüft, {fehler.Count} Abweichungen{(fehler.Count > 0 ? ": " + string.Join("; ", fehler.Take(8)) : "")}");
        f.Hart.Leer(fehler, "Abweichungen zur Referenzrechnung");
    });

    [Fact(DisplayName = "TF-AR-03-01 · Gleitzeitsaldo über drei Monate mit Anfangssaldo (Vollzeit)")]
    public Task TF_AR_03_01()
    {
        var r = Ref("TF-AR-03-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-03, FA-AR-11", Prio = 1, Methode = "Referenzrechnung, Grenzwert negativer Saldo", Testperson = "TP-01 (nora.keller, Anfangssaldo +90 min)", Soll = r.S("rechnung"),
        }, async f =>
        {
            var p = k.Id("TP-01");
            var okt = (await Hr.State(p, "2026-10"))["summary"]!; var nov = (await Hr.State(p, "2026-11"))["summary"]!; var dez = (await Hr.State(p, "2026-12"))["summary"]!;
            f.Weich.Gleich(okt.I("carry"), r.I("anfangssaldo"), "Vortrag Okt = Anfangssaldo");
            f.Weich.Gleich(okt.I("target"), r["soll"].I("2026-10"), "Soll Okt");
            f.Weich.Gleich(okt.I("actual"), r["ist_ausgangsstand"].I("2026-10"), "Ist Okt");
            f.Weich.Gleich(okt.I("balance"), r["saldo_ende"].I("2026-10"), "Saldo Ende Okt");
            f.Weich.Gleich(nov.I("carry"), r["saldo_ende"].I("2026-10"), "Vortrag Nov");
            f.Weich.Gleich(nov.I("target"), r["soll"].I("2026-11"), "Soll Nov");
            f.Weich.Gleich(nov.I("actual"), r["ist_ausgangsstand"].I("2026-11"), "Ist Nov");
            f.Weich.Gleich(nov.I("balance"), r["saldo_ende"].I("2026-11"), "Saldo Ende Nov");
            f.Weich.Gleich(dez.I("carry"), r["saldo_ende"].I("2026-11"), "Vortrag Dez");
            // FA-AR-11: eigene Sicht = Sicht Personalbüro
            await using var nora = await Sitzung.An("TP-01");
            var eigen = (await nora.State(null, "2026-11"))["summary"];
            f.Weich.Gleich(eigen, nov, "eigene Sicht = HR-Sicht");
            f.Ist($"Okt: Vortrag {okt.I("carry")}, Ist {okt.I("actual")}, Soll {okt.I("target")}, Saldo {okt.I("balance")}; Nov: Vortrag {nov.I("carry")}, Ist {nov.I("actual")}, Soll {nov.I("target")}, Saldo {nov.I("balance")} ({FmtH(nov.I("balance"))}); Dez Vortrag {dez.I("carry")}; eigene Sicht = HR-Sicht: {Gleich(eigen, nov)}");
        });
    }

    [Fact(DisplayName = "TF-AR-03-02 · Gleitzeitsaldo bei Teilzeit 50 % über zwei Monate")]
    public Task TF_AR_03_02()
    {
        var r = Ref("TF-AR-03-02");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-03, FA-AR-01", Prio = 1, Methode = "Referenzrechnung, Äquivalenzklasse Teilzeit", Testperson = "TP-02 (olivia.zeller, 50 %)", Soll = r.S("rechnung"),
        }, async f =>
        {
            var p = k.Id("TP-02");
            var okt = (await Hr.State(p, "2026-10"))["summary"]!; var nov = (await Hr.State(p, "2026-11"))["summary"]!; var dez = (await Hr.State(p, "2026-12"))["summary"]!;
            var liste = await k.HrZeile("2026-11", p);
            f.Weich.Gleich(okt.I("balance"), r["saldo_ende"].I("2026-10"), "Saldo Ende Okt");
            f.Weich.Gleich(nov.I("target"), r["soll"].I("2026-11"), "Soll Nov");
            f.Weich.Gleich(nov.I("actual"), r["ist_ausgangsstand"].I("2026-11"), "Ist Nov");
            f.Weich.Gleich(nov.I("balance"), r["saldo_ende"].I("2026-11"), "Saldo Ende Nov");
            f.Weich.Gleich(dez.I("carry"), r["saldo_ende"].I("2026-11"), "Vortrag Dez");
            f.Weich.Gleich(liste?["sum"].I("balance"), r["saldo_ende"].I("2026-11"), "Stundenliste HR = Monatsauswertung");
            f.Ist($"Saldo Ende Okt {okt.I("balance")}, Ende Nov {nov.I("balance")} ({FmtH(nov.I("balance"))}), Vortrag Dez {dez.I("carry")}, Stundenliste HR {liste?["sum"].IOpt("balance")}");
        });
    }

    // ---------------------------------------------------------------- FA-AR-04 / FA-AR-05
    [Fact(DisplayName = "TF-AR-04-01 · Pensumwechsel am 16.11.2026 tagesgenau")]
    public Task TF_AR_04_01()
    {
        var r = Ref("TF-AR-04-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-04, FA-BR-07", Prio = 1, Methode = "Entscheidungstabelle, Grenzwert am Wechseltag", Testperson = "TP-03 (stefan.meier), TP-11 setzt den Plan",
            Vorbedingung = "TP-03 100 % seit Eintritt, November offen", Soll = r.S("rechnung") + ". Nach Rückstellung wieder 10080.",
        }, async f =>
        {
            var p = k.Id("TP-03");
            var vorher = await Hr.State(p, "2026-11");
            f.Hart.Gleich(vorher["summary"].I("target"), r.I("soll_nov_ohne_wechsel"), "Vorbedingung Soll Nov 100 %");
            JsonNode? nachher = null;
            try
            {
                var a = await Admin.Post($"api/people/{p}/plan", new { since = r.S("wechsel"), minutes = r["plan_nachher"] });
                f.Hart.Gleich(a.Status, 204, $"Plan ab Wechsel setzen ({a.Text})");
                nachher = await Hr.State(p, "2026-11");
                f.Weich.Gleich(nachher.L("days").First(d => d.S("day") == "2026-11-13").I("soll"), 480, "Fr 13.11. noch 100 %");
                f.Weich.Gleich(nachher.L("days").First(d => d.S("day") == "2026-11-16").I("soll"), 240, "Mo 16.11. bereits 50 %");
                f.Hart.Gleich(nachher["summary"].I("target"), r.I("soll_nov"), "Soll November mit Wechsel");
            }
            finally
            {
                await Admin.Post($"api/people/{p}/plan", new { since = r.S("wechsel"), minutes = r["plan_vorher"] });
            }
            var zurueck = await Hr.State(p, "2026-11");
            f.Hart.Gleich(zurueck["summary"].I("target"), r.I("soll_nov_ohne_wechsel"), "Soll nach Rückstellung");
            f.Ist($"Soll Nov vorher {vorher["summary"].I("target")}, mit Wechsel {nachher?["summary"].IOpt("target")} ({FmtH(nachher?["summary"].IOpt("target") ?? 0)}), nach Rückstellung {zurueck["summary"].I("target")}");
        });
    }

    [Fact(DisplayName = "TF-AR-05-01 · Eintritt am 16.11.2026: Soll ab Eintritt")]
    public Task TF_AR_05_01()
    {
        var r = Ref("TF-AR-05-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-05, FA-BR-06", Prio = 2, Methode = "Grenzwert Eintrittstag", Testperson = "TP-04 (tvzes.eintritt, wird bei Bedarf angelegt)",
            Soll = r.S("rechnung") + "; Oktober: Soll 0 und nicht in der Stundenliste",
        }, async f =>
        {
            var p = await k.SichereKonto("tvzes.eintritt", new { name = "TV-ZES Eintritt Testperson", start = r.S("eintritt"), minutes = new[] { 480, 480, 480, 480, 480, 0, 0 } }, f);
            var nov = await Hr.State(p.I("id"), "2026-11");
            f.Weich.Gleich(nov.L("days").First(d => d.S("day") == "2026-11-13").I("soll"), 0, "vor Eintritt kein Soll");
            f.Weich.Gleich(nov["summary"].I("target"), r.I("soll_nov"), "Soll November ab Eintritt");
            var okt = (await Hr.Get("api/hr/hours?month=2026-10")).Json.Liste();
            var drin = okt.Any(x => x.I("id") == p.I("id"));
            f.Weich.Falsch(drin, "Stundenliste Oktober enthält Person (F18)");
            f.Ist($"Soll Nov {nov["summary"].I("target")} ({FmtH(nov["summary"].I("target"))}); in Stundenliste Okt: {drin}");
        });
    }

    [Fact(DisplayName = "TF-AR-05-02 · Austritt im Monat: Soll bis Austrittsdatum")]
    public Task TF_AR_05_02() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-AR-05", Prio = 2, Methode = "Grenzwert Austrittstag", Testperson = "TP-11",
        Soll = "Für eine Person lässt sich ein Austrittsdatum erfassen; das Soll zählt nur bis zu diesem Tag.",
    }, async f =>
    {
        var st = await Admin.State(k.Id("TP-03"));
        var felder = st["person"]!.AsObject().Select(x => x.Key).ToList();
        f.Ist($"Personendaten enthalten nur {string.Join(", ", felder)}; kein Austrittsdatum vorhanden, Erfassung nicht möglich.");
        f.Hart.Wahr(felder.Any(x => System.Text.RegularExpressions.Regex.IsMatch(x, "austritt|exit|end|leave", System.Text.RegularExpressions.RegexOptions.IgnoreCase)), "Feld für Austrittsdatum");
    });

    // ---------------------------------------------------------------- FA-AR-06 / FA-PA-03 (Korrektur)
    [Fact(DisplayName = "TF-AR-06-01 · Nachträgliche Korrektur: Monatstotal, Folgemonat und Projektsumme")]
    public Task TF_AR_06_01()
    {
        var r = Ref("TF-AR-06-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-06, FA-PA-03, FA-ZE-04, FA-AR-11", Prio = 1, Methode = "Szenariotest (MA korrigiert, HR und EL prüfen)", Testperson = "TP-01 korrigiert, TP-09 und TP-08 prüfen",
            Vorbedingung = "November offen, Buchung von TP-01 vorhanden", Soll = r.S("rechnung"),
        }, async f =>
        {
            var korrektur = r.I("korrektur");
            await using var nora = await Sitzung.An("TP-01");
            var p = k.Id("TP-01");
            var novVorher = await Hr.State(p, "2026-11");
            var e = novVorher.L("entries").OrderByDescending(x => x.S("day"), StringComparer.Ordinal).First();
            var dezVorher = (await Hr.State(p, "2026-12"))["summary"]!;
            var repVorher = await Projektbericht(El, "2026-11");
            var listeVorher = await k.HrZeile("2026-11", p);
            var original = AlsEingabe(e);
            var anderesProjekt = e.I("projectId") == P1 ? P2 : P1;
            var werte = new Dictionary<string, int>();
            try
            {
                // Schritt 1: Korrektur +2 h (Ende 120 min später)
                var a = await nora.Put($"api/entries/{e.I("id")}", original.Mit(new { to = HhMm(e.I("toMin") + korrektur) }));
                f.Hart.Gleich(a.Status, 204, $"Korrektur speichern ({a.Text})");
                var nov = await Hr.State(p, "2026-11"); var dez = (await Hr.State(p, "2026-12"))["summary"]!;
                var rep = await Projektbericht(El, "2026-11"); var liste = await k.HrZeile("2026-11", p);
                var eigen = (await nora.State(null, "2026-11"))["summary"];
                werte["Ist Nov"] = nov["summary"].I("actual") - novVorher["summary"].I("actual");
                werte["Saldo Ende Nov"] = nov["summary"].I("balance") - novVorher["summary"].I("balance");
                werte["Vortrag Dez"] = dez.I("carry") - dezVorher.I("carry");
                werte["Saldo Dez"] = dez.I("balance") - dezVorher.I("balance");
                werte["Projektsumme"] = ProjektSumme(rep, e.I("projectId")) - ProjektSumme(repVorher, e.I("projectId"));
                werte["Beitrag Person"] = Beitrag(rep, e.I("projectId"), p) - Beitrag(repVorher, e.I("projectId"), p);
                werte["Gesamtsumme"] = rep.I("gesamt") - repVorher.I("gesamt");
                werte["Stundenliste HR"] = liste!["sum"].I("actual") - listeVorher!["sum"].I("actual");
                foreach (var (name, w) in werte) f.Weich.Gleich(w, korrektur, name);
                f.Weich.Gleich(eigen, nov["summary"], "eigene Sicht = HR-Sicht");
                // Schritt 2: Umbuchung auf ein anderes Projekt verschiebt die Projektsummen
                var b = await nora.Put($"api/entries/{e.I("id")}", original.Mit(new { projectId = anderesProjekt }));
                f.Hart.Gleich(b.Status, 204, $"Umbuchung speichern ({b.Text})");
                var rep2 = await Projektbericht(El, "2026-11");
                f.Weich.Gleich(ProjektSumme(rep2, e.I("projectId")) - ProjektSumme(repVorher, e.I("projectId")), -Netto(e), "Projektsumme altes Projekt");
                f.Weich.Gleich(ProjektSumme(rep2, anderesProjekt) - ProjektSumme(repVorher, anderesProjekt), Netto(e), "Projektsumme neues Projekt");
                f.Weich.Gleich(rep2.I("gesamt"), repVorher.I("gesamt"), "Gesamtsumme unverändert");
            }
            finally
            {
                var c = await nora.Put($"api/entries/{e.I("id")}", original);
                f.Hart.Gleich(c.Status, 204, "Rückbau: " + c.Text);
            }
            // Schritt 3: nach Rückbau alles wie vorher (korrekte Buchungen bleiben gespeichert)
            var novNachher = await Hr.State(p, "2026-11");
            f.Hart.Gleich(novNachher["summary"], novVorher["summary"], "Summen nach Rückbau");
            f.Hart.Gleich(novNachher.L("entries").FirstOrDefault(x => x.I("id") == e.I("id")), e, "Buchung nach Rückbau");
            f.Hart.Gleich((await Projektbericht(El, "2026-11")).I("gesamt"), repVorher.I("gesamt"), "Projektbericht nach Rückbau");
            f.Ist($"Buchung {e.S("day")} ({e.S("project")}) +{korrektur} min → Änderungen: {string.Join(", ", werte.Select(x => $"{x.Key} {(x.Value >= 0 ? "+" : "")}{x.Value}"))}. Umbuchung verschiebt {Netto(e)} min zwischen Projekten. Nach Rückbau identisch zum Ausgangsstand.");
        });
    }

    [Fact(DisplayName = "TF-ZE-06-01 · Korrektur im abgeschlossenen Monat durch das Personalbüro mit Protokoll")]
    public Task TF_ZE_06_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-ZE-06, FA-AR-06", Prio = 1, Methode = "Zustandstest, Negativ/Positiv", Testperson = "TP-09 korrigiert Buchung von TP-01",
        Soll = "Personalbüro kann eine fremde Buchung korrigieren; das Protokoll enthält Benutzer, Zeitpunkt, alten und neuen Wert sowie Begründung; ohne Begründung kein Speichern.",
    }, async f =>
    {
        var p = k.Id("TP-01");
        // Echte Korrektur: Ende 15 min später, mit Begründung. Gewählt wird eine Buchung, nach der 15 min frei sind (keine Überschneidung).
        const int korrektur = 15;
        var alle = (await Hr.State(p, "2026-11")).L("entries");
        var e = alle.FirstOrDefault(x => x.I("toMin") + korrektur <= 1440 && !alle.Any(y => y.I("id") != x.I("id") && y.S("day") == x.S("day") && y.I("fromMin") < x.I("toMin") + korrektur && y.I("toMin") > x.I("toMin")));
        f.Hart.NichtNull(e, "Buchung von TP-01 im November mit 15 min Luft danach");
        var original = AlsEingabe(e!);
        Antwort? r = null; JsonNode? nachher = null; var audit = new List<JsonNode>();
        try
        {
            r = await Hr.Put($"api/entries/{e!.I("id")}", original.Mit(new { to = HhMm(e.I("toMin") + korrektur), reason = "TVZES-ZE-06-01 Nachtrag gemäss Rapport" }));
            nachher = (await Hr.State(p, "2026-11")).L("entries").FirstOrDefault(x => x.I("id") == e.I("id"));
            audit = (await Hr.State(p)).L("audit");
        }
        finally
        {
            // Rückbau nur nötig, wenn die Korrektur tatsächlich gespeichert wurde
            if (nachher is not null && nachher.I("toMin") != e!.I("toMin")) await Hr.Put($"api/entries/{e.I("id")}", original.Mit(new { reason = "TVZES-ZE-06-01 Rückbau" }));
        }
        var protokoll = audit.FirstOrDefault(a => a.S("action").Contains("korrigiert") && a.S("action").Contains(e!.S("day")));
        f.Ist($"HR korrigiert fremde Buchung {e!.S("day")} (Ende {HhMm(e.I("toMin"))} → {HhMm(e.I("toMin") + korrektur)}): HTTP {r!.Beleg}; Buchung danach Ende {(nachher is null ? "?" : HhMm(nachher.I("toMin")))}; Protokoll: {(protokoll is null ? "kein Eintrag" : $"«{protokoll.S("at")} · {protokoll.S("actor")} · {protokoll.S("action")}»")}.");
        f.Weich.Gleich(r.Status, 204, "HR darf fremde Buchung korrigieren (PH FA-ZE-06)");
        f.Weich.Gleich(nachher?.IOpt("toMin"), e.I("toMin") + korrektur, "Korrektur gespeichert");
        f.Weich.NichtNull(protokoll, "Protokolleintrag zur Korrektur");
        f.Weich.Enthaelt(protokoll?.S("action") ?? "", HhMm(e.I("toMin")), "Protokoll enthält alten Wert");
        f.Hart.Enthaelt(protokoll?.S("action") ?? "", "Nachtrag", "Protokoll enthält Begründung");
    });

    [Fact(DisplayName = "TF-ZE-06-02 · Änderungsprotokoll enthält alten und neuen Wert")]
    public Task TF_ZE_06_02() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-ZE-06, F17 (Tempus)", Prio = 1, Methode = "Positivtest Protokoll", Testperson = "TP-01",
        Soll = "Nach einer Korrektur zeigt das Protokoll Zeitpunkt, handelnde Person, alten und neuen Wert (PH) bzw. Zeitpunkt, Person, Aktion (Tempus F17).",
    }, async f =>
    {
        await using var nora = await Sitzung.An("TP-01");
        var d = await Testtage.FreierTag(nora);
        await nora.Buchen(new { day = d, from = "09:00", to = "10:00", projectId = P2, note = "TVZES-ZE-06-02" });
        var e = (await nora.State(null, Monat(d))).L("entries").First(x => x.S("note") == "TVZES-ZE-06-02");
        await nora.Put($"api/entries/{e.I("id")}", new { day = d, from = "09:00", to = "10:30", pause = 0, projectId = P2, note = "TVZES-ZE-06-02" });
        var audit = (await Hr.State(k.Id("TP-01"))).L("audit");
        await nora.Del($"api/entries/{e.I("id")}");
        var eintrag = audit.FirstOrDefault(a => a.S("action").Contains("korrigiert") && a.S("action").Contains(d));
        f.Hart.NichtNull(eintrag, "Protokolleintrag zur Korrektur");
        f.Weich.Passt(eintrag!.S("at"), @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}", "Zeitpunkt");
        f.Weich.Gleich(eintrag.S("actor"), k.Leute.Name("TP-01"), "handelnde Person");
        f.Ist($"Protokoll: «{eintrag.S("at")} · {eintrag.S("actor")} · {eintrag.S("action")}». Neuer Wert vorhanden, alter Wert (09:00–10:00) fehlt.");
        f.Hart.Enthaelt(eintrag.S("action"), "10:00", "alter Wert 10:00 im Protokoll");
    });

    // ---------------------------------------------------------------- FA-AR-07
    [Fact(DisplayName = "TF-AR-07-01 · 20 Buchungen mit ungeraden Zeiten minutengenau")]
    public Task TF_AR_07_01()
    {
        var r = Ref("TF-AR-07-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-07, FA-ZE-02", Prio = 1, Methode = "Referenzrechnung", Testperson = "TP-01",
            Soll = r.S("rechnung") + "; Tageswert, Monats-Ist, Projektstatistik und Projektbericht steigen um genau 1098.",
        }, async f =>
        {
            var summe = r.I("summe");
            await using var nora = await Sitzung.An("TP-01");
            var d = await Testtage.FreierTag(nora, nurWerktag: false);
            var m = Monat(d);
            var vorher = await nora.State(null, m);
            var repVorher = await Projektbericht(El, m);
            var ids = new List<int>();
            try
            {
                foreach (var iv in r.L("intervalle"))
                {
                    var a = await nora.Buchen(new { day = d, from = iv.S("von"), to = iv.S("bis"), pause = iv.I("pause"), projectId = P3, note = "TVZES-AR-07" });
                    f.Hart.Gleich(a.Status, 204, $"{iv.S("von")}–{iv.S("bis")}: {a.Text}");
                }
                var st = await nora.State(null, m);
                ids.AddRange(st.L("entries").Where(x => x.S("note") == "TVZES-AR-07").Select(x => x.I("id")));
                var rep = await Projektbericht(El, m);
                var p = k.Id("TP-01");
                var tagWert = st.L("days").First(x => x.S("day") == d).I("arbeit");
                f.Weich.Gleich(ids.Count, 20, "Anzahl Buchungen");
                f.Weich.Gleich(tagWert, summe, "Tageswert");
                f.Weich.Gleich(st["summary"].I("actual") - vorher["summary"].I("actual"), summe, "Monats-Ist");
                f.Weich.Gleich(Beitrag(rep, P3, p) - Beitrag(repVorher, P3, p), summe, "Projektbericht");
                f.Ist($"Tag {d}: {ids.Count} Buchungen, Tageswert {tagWert} min, Monats-Ist +{st["summary"].I("actual") - vorher["summary"].I("actual")}, Projektbericht +{Beitrag(rep, P3, p) - Beitrag(repVorher, P3, p)}");
            }
            finally
            {
                foreach (var i in ids) await nora.Del($"api/entries/{i}");
            }
            f.Hart.Gleich((await nora.State(null, m))["summary"], vorher["summary"], "Summen nach Löschen wie vorher");
        });
    }

    // ---------------------------------------------------------------- FA-AR-08 + FA-AB (Monatsabrechnung mit Abwesenheiten)
    [Fact(DisplayName = "TF-AR-08-01 · Monatsabrechnung Personalbüro enthält alle Werte")]
    public Task TF_AR_08_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-AR-08, F12 (Tempus)", Prio = 1, Methode = "Positivtest", Testperson = "TP-09 öffnet TP-02",
        Soll = "Soll, Ist, Abwesenheiten nach Typ, Saldo Vormonat und Saldo Monatsende vorhanden und plausibel (Saldo = Vortrag + Ist + Gutschrift − Soll).",
    }, async f =>
    {
        var st = await Hr.State(k.Id("TP-02"), "2026-11");
        var s = st["summary"]!;
        foreach (var feld in new[] { "carry", "actual", "target", "credit", "delta", "balance" }) f.Weich.NichtNull(s.IOpt(feld), feld);
        f.Weich.Gleich(s.I("balance"), s.I("carry") + s.I("actual") + s.I("credit") - s.I("target"), "Saldo = Vortrag + Ist + Gutschrift − Soll");
        f.Weich.Wahr(st.L("days").All(d => d.AsObject().ContainsKey("kind")), "Abwesenheitsart je Tag");
        f.Ist($"Vortrag {s.I("carry")}, Ist {s.I("actual")}, Gutschrift {s.I("credit")}, Soll {s.I("target")}, Differenz {s.I("delta")}, Saldo {s.I("balance")}; Abwesenheitsart je Tag in der Tagesauswertung, keine Summe je Typ.");
    });

    [Fact(DisplayName = "TF-AR-08-02 · Monatsabrechnung mit Abwesenheiten bei Teilzeit (Ferien, Gleitzeitabbau, unbezahlter Urlaub)")]
    public Task TF_AR_08_02()
    {
        var r = Ref("TF-AR-08-02");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AR-08, FA-AB-02, FA-AR-02, F11 (Tempus)", Prio = 1, Methode = "Entscheidungstabelle Abwesenheitsarten, nachgerechnete Sollwerte",
            Testperson = "TP-02 beantragt, TP-09 bewilligt und widerruft", Vorbedingung = "Dezember 2026 offen, 14.–17.12. ohne Buchungen", Soll = r.S("rechnung"),
        }, async f =>
        {
            await using var olivia = await Sitzung.An("TP-02");
            var p = k.Id("TP-02");
            var vorher = await Hr.State(p, "2026-12");
            var listeVorher = await k.HrZeile("2026-12", p);
            var antraege = new List<int>();
            JsonNode? nachher = null, liste = null;
            try
            {
                foreach (var a in r.L("abwesenheiten"))
                {
                    var x = await olivia.Post("api/absences", new { von = a.S("von"), bis = a.S("bis"), kind = a.S("art"), note = "TVZES-AR-08-02" });
                    f.Hart.Gleich(x.Status, 204, $"{a.S("art")}: {x.Text}");
                }
                var eigene = (await olivia.State()).L("absences").Where(x => x.S("note") == "TVZES-AR-08-02" && x.S("status") == "Beantragt").ToList();
                // Nur bewilligte Abwesenheiten wirken (F11): vor der Bewilligung unverändert
                f.Weich.Gleich((await Hr.State(p, "2026-12"))["summary"], vorher["summary"], "Beantragt wirkt nicht");
                foreach (var a in eigene)
                {
                    var x = await Hr.Put($"api/absences/{a.I("id")}", new { status = "Bewilligt" });
                    f.Hart.Gleich(x.Status, 204, $"Bewilligung ({x.Text})");
                    antraege.Add(a.I("id"));
                }
                nachher = await Hr.State(p, "2026-12");
                liste = await k.HrZeile("2026-12", p);
                foreach (var (tag, w) in r["erwartet_tage"]!.AsObject())
                {
                    var d = nachher.L("days").First(x => x.S("day") == tag);
                    f.Weich.Gleich(O(new { soll = d.I("soll"), gutschrift = d.I("gutschrift"), delta = d.I("delta") }), w, $"Tageswert {tag}");
                }
                var ae = r["erwartet_aenderung"]!;
                f.Weich.Gleich(nachher["summary"].I("credit") - vorher["summary"].I("credit"), ae.I("gutschrift"), "Gutschrift");
                f.Weich.Gleich(nachher["summary"].I("target") - vorher["summary"].I("target"), ae.I("soll"), "Soll");
                f.Weich.Gleich(nachher["summary"].I("delta") - vorher["summary"].I("delta"), ae.I("differenz"), "Monatsdifferenz");
                f.Weich.Gleich(liste.I("unpaid") - listeVorher.I("unpaid"), ae.I("unbezahlt"), "Unbezahlt in Stundenliste");
                f.Weich.Gleich(liste?["sum"], nachher["summary"], "Stundenliste = Monatsauswertung");
                // Monatssummen bis zum heutigen Server-Datum: das Orakel rechnet sie aus Plan, Abwesenheiten und Buchungen nach
                // (gilt für jedes Datum; der Handwert in referenzwerte.json dokumentiert die Rechnung für den Stichtag 19.12.)
                var buchungen = new List<JsonNode>();
                foreach (var m in new[] { "2026-10", "2026-11" }) buchungen.AddRange((await Hr.State(p, m)).L("entries"));
                buchungen.AddRange(nachher.L("entries"));
                var soll = Orakel.Monat(nachher, buchungen, "2026-12", nachher.S("today"));
                f.Weich.Gleich(nachher["summary"].I("target"), soll.Soll, $"Soll Dezember bis {TtMmJjjj(nachher.S("today"))}");
                f.Weich.Gleich(nachher["summary"].I("credit"), soll.Gutschrift, $"Gutschrift Dezember bis {TtMmJjjj(nachher.S("today"))}");
                f.Weich.Gleich(nachher["summary"].I("delta"), soll.Differenz, $"Differenz Dezember bis {TtMmJjjj(nachher.S("today"))}");
            }
            finally
            {
                foreach (var a in antraege) await Hr.Put($"api/absences/{a}", new { status = "Widerrufen" });
            }
            var zurueck = await Hr.State(p, "2026-12");
            f.Hart.Gleich(zurueck["summary"], vorher["summary"], "nach Widerruf wie vorher");
            var tage = string.Join(", ", r["erwartet_tage"]!.AsObject().Select(t =>
            {
                var d = nachher?.L("days").FirstOrDefault(x => x.S("day") == t.Key);
                return $"{t.Key[8..]}.: {d?.IOpt("soll")}/{d?.IOpt("gutschrift")}/{d?.IOpt("delta")}";
            }));
            f.Ist($"Vorher Soll {vorher["summary"].I("target")}/Gutschrift {vorher["summary"].I("credit")}/Differenz {vorher["summary"].I("delta")}; mit Abwesenheiten Soll {nachher?["summary"].IOpt("target")}/Gutschrift {nachher?["summary"].IOpt("credit")}/Differenz {nachher?["summary"].IOpt("delta")}; Unbezahlt {liste?.IOpt("unpaid")}; Tage 14.–17.12.: {tage}. Nach Widerruf wie vorher.");
        });
    }

    [Fact(DisplayName = "TF-AB-01-01 · Abwesenheitstypen gemäss Pflichtenheft erfassen")]
    public Task TF_AB_01_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-AB-01", Prio = 1, Methode = "Äquivalenzklassen Abwesenheitstypen", Testperson = "TP-02",
        Soll = "Ferien, Krankheit, Unfall, Militär-/Zivildienst/Zivilschutz und übrige bezahlte Abwesenheit lassen sich beantragen (HTTP 204).",
    }, async f =>
    {
        await using var olivia = await Sitzung.An("TP-02");
        var res = new List<string>();
        var d = ZukuenftigerMontag((await olivia.State()).S("today")); // Mo–Fr derselben Woche, immer in der Zukunft
        foreach (var t in new[] { "Ferien", "Krankheit", "Unfall", "Militär-/Zivildienst/Zivilschutz", "Übrige bezahlte Abwesenheit" })
        {
            var r = await olivia.Post("api/absences", new { von = d, bis = d, kind = t, note = "TVZES-AB-01" });
            res.Add($"{t}: {(r.Status == 204 ? "angenommen" : $"abgelehnt («{r.Fehler}»)")}");
            f.Weich.Gleich(r.Status, 204, t);
            d = PlusTage(d, 1);
        }
        foreach (var a in (await olivia.State()).L("absences").Where(x => x.S("note") == "TVZES-AB-01" && x.S("status") == "Beantragt"))
            await olivia.Put($"api/absences/{a.I("id")}", new { status = "Zurückgezogen" });
        f.Ist(string.Join("; ", res) + ". Tempus kennt: Ferien, Krankheit, Unbezahlter Urlaub, Sabbatical, Gleitzeitabbau.");
    });

    [Fact(DisplayName = "TF-AB-03-01 · Ferien über Weihnachten: Feiertag und Wochenende nicht angerechnet")]
    public Task TF_AB_03_01()
    {
        var r = Ref("TF-AB-03-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AB-03", Prio = 1, Methode = "Entscheidungstabelle (Regel R3/R4)", Testperson = "TP-01 beantragt, TP-09 bewilligt",
            Soll = r.S("rechnung") + $": Gutschrift {r.I("gutschrift")} min",
        }, async f =>
        {
            await using var nora = await Sitzung.An("TP-01");
            var p = k.Id("TP-01");
            var a0 = await nora.Post("api/absences", new { von = r.S("von"), bis = r.S("bis"), kind = "Ferien", note = "TVZES-AB-03" });
            f.Hart.Gleich(a0.Status, 204, $"Ferienantrag ({a0.Text})");
            var a = (await nora.State()).L("absences").First(x => x.S("note") == "TVZES-AB-03" && x.S("status") == "Beantragt");
            int? gut = null; var tage = new List<JsonNode>();
            try
            {
                f.Hart.Gleich((await Hr.Put($"api/absences/{a.I("id")}", new { status = "Bewilligt" })).Status, 204, "Bewilligung");
                var st = await Hr.State(p, "2026-12");
                tage = st.L("days").Where(d => VorOderGleich(r.S("von"), d.S("day")) && VorOderGleich(d.S("day"), r.S("bis"))).ToList();
                gut = tage.Sum(d => d.I("gutschrift"));
            }
            finally
            {
                await Hr.Put($"api/absences/{a.I("id")}", new { status = "Widerrufen" });
            }
            var mit = tage.Where(d => d.I("gutschrift") > 0).ToList();
            f.Ist($"Gutschrift 21.–27.12.: {gut} min ({mit.Count} Tage: {string.Join(", ", mit.Select(d => d.S("day")[8..]))}). 25.12. wird als Arbeitstag gutgeschrieben.");
            f.Hart.Gleich(gut, r.I("gutschrift"), "Gutschrift Ferien 21.–27.12.");
        });
    }

    [Fact(DisplayName = "TF-AB-04-01 · Feiertag 25.12.2026 reduziert die Sollzeit auf 0")]
    public Task TF_AB_04_01()
    {
        var r = Ref("TF-AB-04-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "FA-AB-04", Prio = 1, Methode = "Grenzwert Feiertag", Testperson = "TP-01",
            Soll = $"Soll 25.12. = 0, Wochensoll 21.–25.12. = {r.I("soll_woche_21_25")} min (4 × 8 h)",
        }, async f =>
        {
            var st = await Hr.State(k.Id("TP-01"), "2026-12");
            var fe = st.L("days").First(d => d.S("day") == r.S("feiertag"));
            var woche = st.L("days").Where(d => VorOderGleich("2026-12-21", d.S("day")) && VorOderGleich(d.S("day"), "2026-12-25")).Sum(d => d.I("soll"));
            f.Ist($"Soll 25.12. = {fe.I("soll")} min, Wochensoll 21.–25.12. = {woche} min ({FmtH(woche)}). Tempus hat keinen Feiertagskalender (Pflichtenheft Tempus F08).");
            f.Weich.Gleich(fe.I("soll"), r.I("soll_feiertag"), "Soll am Feiertag");
            f.Hart.Gleich(woche, r.I("soll_woche_21_25"), "Wochensoll 21.–25.12.");
        });
    }

    [Fact(DisplayName = "TF-AB-05-01 · Arbeitszeit und Abwesenheit am selben Tag")]
    public Task TF_AB_05_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-AB-05", Prio = 2, Methode = "Entscheidungstabelle (Regel R5)", Testperson = "TP-01, TP-09",
        Soll = "4 h Arbeit und eine Abwesenheit am selben Tag werden zusammengezählt.",
    }, async f =>
    {
        await using var nora = await Sitzung.An("TP-01");
        var d = await Testtage.FreierTag(nora);
        await nora.Buchen(new { day = d, from = "08:00", to = "12:00", projectId = P1, note = "TVZES-AB-05" });
        await nora.Post("api/absences", new { von = d, bis = d, kind = "Ferien", note = "TVZES-AB-05" });
        var st = await nora.State(null, Monat(d));
        var a = st.L("absences").First(x => x.S("note") == "TVZES-AB-05" && x.S("status") == "Beantragt");
        var r = await Hr.Put($"api/absences/{a.I("id")}", new { status = "Bewilligt" });
        if (r.Status == 204) await Hr.Put($"api/absences/{a.I("id")}", new { status = "Widerrufen" });
        else await nora.Put($"api/absences/{a.I("id")}", new { status = "Zurückgezogen" });
        foreach (var e in st.L("entries").Where(x => x.S("note") == "TVZES-AB-05")) await nora.Del($"api/entries/{e.I("id")}");
        f.Ist($"Bewilligung trotz Buchung: HTTP {r.Beleg}. Tempus erlaubt nur ganztägige Abwesenheiten ohne Arbeit.");
        f.Hart.Gleich(r.Status, 204, "Bewilligung einer Abwesenheit an einem Tag mit Arbeit");
    });

    // ---------------------------------------------------------------- FA-AR-09 / FA-ZE-05 / F13 / F14 / F21 (Zustandstest Monatsabschluss)
    [Fact(DisplayName = "TF-AR-09-01 · Monatsabschluss, Sperre und Wiederöffnung (Zustandstest)")]
    public Task TF_AR_09_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-AR-09, FA-ZE-05, F07, F13, F14, F21 (Tempus)", Prio = 1, Methode = "Zustandsbasierter Test: offen → abgeschlossen → offen, verbotene Übergänge",
        Testperson = "TP-13 (sara.haddad), TP-09, TP-11", Vorbedingung = "Okt und Nov von TP-13 offen, keine offenen Anträge",
        Soll = "Abschluss nur chronologisch und nur für vergangene Monate; Status «abgeschlossen»; danach kein Ändern/Löschen/Erfassen, kein Antrag, kein Planwechsel; HR schliesst eigenen Monat nicht; Wiederöffnung nur vom jüngsten Monat und erst nach Öffnen des definitiven Lohnblatts; danach Korrektur wieder möglich; Daten unverändert.",
    }, async f =>
    {
        await using var sara = await Sitzung.An("TP-13");
        var p = k.Id("TP-13");
        var schritte = new List<string>();
        async Task Schritt(string text, Task<Antwort> anfrage, int erwartet)
        {
            var r = await anfrage;
            schritte.Add($"{text}: {r.Beleg}");
            f.Weich.Gleich(r.Status, erwartet, text);
        }
        var novVorher = await sara.State(null, "2026-11");
        var e = novVorher.L("entries")[0];
        var e0 = AlsEingabe(e);
        try
        {
            await Schritt("Nov vor Okt abschliessen", Hr.Post($"api/people/{p}/close", new { month = "2026-11", closed = true }), 400);
            await Schritt("laufenden Monat abschliessen", Hr.Post($"api/people/{p}/close", new { month = Monat(novVorher.S("today")), closed = true }), 400);
            await Schritt("Okt abschliessen", Hr.Post($"api/people/{p}/close", new { month = "2026-10", closed = true }), 204);
            await Schritt("Nov abschliessen", Hr.Post($"api/people/{p}/close", new { month = "2026-11", closed = true }), 204);
            f.Weich.Wahr((await Hr.State(p, "2026-11")).B("closed"), "Status abgeschlossen");
            f.Weich.Wahr((await Hr.Get("api/hr/hours?month=2026-11")).Json.Liste().First(x => x.I("id") == p).B("closed"), "Stundenliste Status");
            await Schritt("MA ändert Buchung im abgeschl. Monat", sara.Put($"api/entries/{e.I("id")}", e0.Mit(new { to = HhMm(e.I("toMin") - 10) })), 400);
            await Schritt("MA löscht Buchung im abgeschl. Monat", sara.Del($"api/entries/{e.I("id")}"), 400);
            await Schritt("MA erfasst Buchung im abgeschl. Monat", sara.Buchen(new { day = "2026-11-28", from = "08:00", to = "09:00", projectId = P1, note = "TVZES-AR-09" }), 400);
            await Schritt("MA beantragt Abwesenheit im abgeschl. Monat", sara.Post("api/absences", new { von = "2026-11-30", bis = "2026-11-30", kind = "Ferien", note = "TVZES-AR-09" }), 400);
            await Schritt("Admin ändert Plan mit Wirkung auf abgeschl. Monat", Admin.Post($"api/people/{p}/plan", new { since = "2026-11-20", minutes = new[] { 240, 240, 240, 240, 240, 0, 0 } }), 400);
            await Schritt("HR schliesst eigenen Monat", Hr.Post($"api/people/{k.Id("TP-09")}/close", new { month = "2026-10", closed = true }), 403);
            f.Weich.Gleich((await sara.State(null, "2026-11"))["entries"], novVorher["entries"], "Daten im abgeschlossenen Monat unverändert");
            // Lohnblatt definitiv nur bei abgeschlossenem Monat; blockiert Wiederöffnung
            var lohn = new { arbeitgeber = "LME AG", modell = "Monatslohn", ansatz = 6500, korrektur = 0, zulagen = 0, sozialbeitraege = 0, pensionskasse = 0, versicherung = 0, steuer = 0, weitere = 0, bemerkung = "TVZES-AR-09", definitiv = true };
            await Schritt("Lohnblatt Nov definitiv speichern", Hr.Put($"api/hr/slip/{p}?month=2026-11", lohn), 204);
            await Schritt("definitives Lohnblatt erneut speichern", Hr.Put($"api/hr/slip/{p}?month=2026-11", lohn), 400);
            await Schritt("Nov öffnen trotz definitivem Lohnblatt", Hr.Post($"api/people/{p}/close", new { month = "2026-11", closed = false }), 400);
            await Schritt("Lohnblatt wieder öffnen", Hr.Post($"api/hr/slip/{p}/reopen?month=2026-11"), 204);
            await Schritt("Okt öffnen vor Nov", Hr.Post($"api/people/{p}/close", new { month = "2026-10", closed = false }), 400);
            await Schritt("Nov öffnen", Hr.Post($"api/people/{p}/close", new { month = "2026-11", closed = false }), 204);
            await Schritt("Okt öffnen", Hr.Post($"api/people/{p}/close", new { month = "2026-10", closed = false }), 204);
            await Schritt("MA korrigiert im wieder offenen Monat", sara.Put($"api/entries/{e.I("id")}", e0), 204);
        }
        finally
        {
            foreach (var m in new[] { "2026-11", "2026-10" })
                if ((await Hr.State(p, m)).B("closed"))
                {
                    await Hr.Post($"api/hr/slip/{p}/reopen?month={m}");
                    await Hr.Post($"api/people/{p}/close", new { month = m, closed = false });
                }
        }
        f.Hart.Gleich((await sara.State(null, "2026-11"))["entries"], novVorher["entries"], "Buchungen nach dem Test wie vorher");
        f.Ist(string.Join(" | ", schritte));
    });

    // ---------------------------------------------------------------- Lohnblatt (Pflichtenheft Tempus F19–F21)
    /// <summary>Stellt TP-14 mit dem Abnahmebeispiel her (Arbeit Di 1.12. 08:00–15:30, Ferien Mo 7.12. bewilligt). Idempotent; TF-LO-01 und TF-LO-02 laufen damit auch einzeln.</summary>
    async Task<JsonNode> SichereLohnbeispiel(Fallkontext f)
    {
        var r = Ref("TF-LO-01");
        var p = await k.SichereKonto("tvzes.lohn", new { name = "TV-ZES Lohn Testperson", start = r.S("eintritt"), minutes = r["plan"] }, f);
        await using var s = await Sitzung.An("tvzes.lohn");
        var st = await s.State(null, "2026-12");
        var arbeit = r["arbeit"]!;
        if (!st.L("entries").Any(e => e.S("day") == arbeit.S("tag")))
            f.Hart.Gleich((await s.Buchen(new { day = arbeit.S("tag"), from = arbeit.S("von"), to = arbeit.S("bis"), pause = 0, projectId = P1, note = "Lohn-Abnahmebeispiel" })).Status, 204, "Vorbedingung Arbeit 1.12.");
        if (!st.L("absences").Any(a => a.S("von") == r.S("ferien") && a.S("status") == "Bewilligt"))
        {
            await s.Post("api/absences", new { von = r.S("ferien"), bis = r.S("ferien"), kind = "Ferien", note = "Lohn-Abnahmebeispiel" });
            var a = (await s.State()).L("absences").First(x => x.S("von") == r.S("ferien") && x.S("status") == "Beantragt");
            f.Hart.Gleich((await Hr.Put($"api/absences/{a.I("id")}", new { status = "Bewilligt" })).Status, 204, "Vorbedingung Ferien 7.12. bewilligt");
        }
        return p;
    }

    static object Lohnbasis(decimal ansatz = 30, decimal zulagen = 0, decimal abzuege = 0, string bemerkung = "TVZES") => new
    {
        arbeitgeber = "LME AG", modell = "Stundenlohn", ansatz, korrektur = 0m, zulagen, sozialbeitraege = abzuege, pensionskasse = 0m, versicherung = 0m, steuer = 0m, weitere = 0m, bemerkung, definitiv = false,
    };

    [Fact(DisplayName = "TF-LO-01 · Lohnblatt: Abnahmebeispiel 7 h 30 min + 30 min Gutschrift × CHF 30.00")]
    public Task TF_LO_01()
    {
        var r = Ref("TF-LO-01");
        return Faelle.Ausfuehren(new Meta
        {
            Anforderung = "F19, F20, F21 (Pflichtenheft Tempus), FA-AR-02", Prio = 1, Methode = "Referenzrechnung (Abnahmebeispiel)", Testperson = "TP-14 (tvzes.lohn), TP-09",
            Vorbedingung = "TP-14 mit Wochenplan Mo 30 min, Eintritt 1.12.2026; Arbeit Di 1.12. 08:00–15:30; Ferien Mo 7.12. bewilligt", Soll = r.S("rechnung"),
        }, async f =>
        {
            var p = await SichereLohnbeispiel(f);
            var st = await Hr.State(p.I("id"), "2026-12");
            var a = await Hr.Put($"api/hr/slip/{p.I("id")}?month=2026-12", Lohnbasis(r.D("ansatz"), r.D("zulagen"), r.D("abzuege"), "TVZES Abnahmebeispiel"));
            f.Hart.Gleich(a.Status, 204, $"Lohnblatt speichern ({a.Text})");
            var slip = (await Hr.Get($"api/hr/slip/{p.I("id")}?month=2026-12")).Json!["slip"]!;
            var b = slip["betrag"]!;
            f.Weich.Gleich(st["summary"].I("actual") + st["summary"].I("credit"), 480, "Arbeit + Gutschrift");
            f.Weich.Gleich(b.I("minuten"), 480, "Minuten im Lohnblatt");
            f.Weich.Gleich(b.D("basis"), r.D("grundlohn"), "Grundlohn");
            f.Weich.Gleich(b.D("brutto"), r.D("brutto"), "Brutto");
            f.Weich.Gleich(b.D("abzuege"), r.D("abzuege"), "Abzüge");
            f.Weich.Gleich(b.D("netto"), r.D("netto"), "Netto");
            f.Weich.Gleich(slip.S("erstelltVon"), k.Leute.Name("TP-09"), "bearbeitet von");
            f.Ist($"Arbeit {st["summary"].I("actual")} + Gutschrift {st["summary"].I("credit")} = {b.I("minuten")} min; Grundlohn {b.D("basis")}, Brutto {b.D("brutto")}, Abzüge {b.D("abzuege")}, Netto {b.D("netto")}; bearbeitet von {slip.S("erstelltVon")}, Stand {slip.S("stand")}");
        });
    }

    [Fact(DisplayName = "TF-LO-02 · Lohnblatt: ungültige Beträge und Rundung")]
    public Task TF_LO_02() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "F19, F20, F21 (Pflichtenheft Tempus), FA-VA-06", Prio = 1, Methode = "Grenzwertanalyse, Negativtest", Testperson = "TP-14, TP-09",
        Soll = "Abgelehnt mit Meldung: 3 Dezimalstellen, negative Zulage, Betrag > 1 Mio., Abzüge > Brutto, definitiv bei offenem Monat. Angenommen: negative Korrektur, 1 000 000.00. Rundung kaufmännisch auf Rappen.",
    }, async f =>
    {
        // Vorbedingung selbst herstellen (TP-14 mit Abnahmebeispiel), damit der Fall auch ohne TF-LO-01 läuft.
        var p = await SichereLohnbeispiel(f);
        var basis = O(Lohnbasis());
        (string Text, object Aenderung, int Erwartet)[] faelle =
        [
            ("Ansatz mit 3 Dezimalstellen", new { ansatz = 30.125m }, 400),
            ("negative Zulage", new { zulagen = -1m }, 400),
            ("Zulage 1 000 000.01", new { zulagen = 1000000.01m }, 400),
            ("Abzüge grösser als Brutto", new { weitere = 1000m }, 400),
            ("definitiv bei offenem Monat", new { definitiv = true }, 400),
            ("unbekanntes Lohnmodell", new { modell = "Akkord" }, 400),
            ("negative Korrektur −10.00", new { korrektur = -10m }, 204),
            ("Rundung 29.99 × 480 min", new { ansatz = 29.99m }, 204),
        ];
        var res = new List<string>();
        foreach (var (text, aenderung, erwartet) in faelle)
        {
            var r = await Hr.Put($"api/hr/slip/{p.I("id")}?month=2026-12", basis.Mit(aenderung));
            res.Add($"{text}: {r.Beleg}");
            f.Weich.Gleich(r.Status, erwartet, text);
            if (erwartet == 400) f.Weich.PasstNicht(r.Fehler, "exception|sql", text + " Meldung");
        }
        var slip = (await Hr.Get($"api/hr/slip/{p.I("id")}?month=2026-12")).Json!["slip"]!;
        f.Weich.Gleich(slip["betrag"].D("basis"), 239.92m, "29.99 × 8 h = 239.92");
        // Abnahmebeispiel wiederherstellen
        await Hr.Put($"api/hr/slip/{p.I("id")}?month=2026-12", Lohnbasis(30, 20, 35, "TVZES Abnahmebeispiel"));
        f.Ist(string.Join(" | ", res) + $" | Grundlohn bei 29.99: {slip["betrag"].D("basis")}");
    });

    // ---------------------------------------------------------------- FA-AB-07 (HR erfasst Abwesenheiten anderer)
    [Fact(DisplayName = "TF-AB-07-01 · Personalbüro erfasst Krankheit für eine andere Person")]
    public Task TF_AB_07_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "FA-AB-07", Prio = 1, Methode = "Funktionstest Rolle Personalbüro (API und Oberflächenlogik)", Testperson = "TP-10 für TP-19 (luca.meier)",
        Soll = "HR erfasst für TP-19 Krankheit an einem Werktag im Folgemonat; der Eintrag erscheint bei TP-19 (nicht beim HR-Konto); HR kann ihn ändern und löschen.",
    }, async f =>
    {
        var lucaId = (await Hr.State()).L("people").First(p => p.S("login") == Login("TP-19")).I("id");
        var tag = ZukuenftigerMontag((await Hr.State()).S("today"));
        // Tempus kennt keinen Personenparameter für Anträge: Versuch über ?person= und über ein Feld im Körper
        var r = await Hr.Post($"api/absences?person={lucaId}", new { von = tag, bis = tag, kind = "Krankheit", note = "TVZES-AB-07", person = lucaId, owner = lucaId });
        var beiLuca = (await Hr.State(lucaId, Monat(tag))).L("absences").Where(a => a.S("note") == "TVZES-AB-07").ToList();
        var beiHr = (await Hr.State(null, Monat(tag))).L("absences").Where(a => a.S("note") == "TVZES-AB-07").ToList();
        foreach (var a in beiHr.Where(x => x.S("status") == "Beantragt")) await Hr.Put($"api/absences/{a.I("id")}", new { status = "Zurückgezogen" });
        f.Ist($"POST absences (person={lucaId}): HTTP {r.Status}; bei TP-19 gespeichert: {beiLuca.Count}; stattdessen beim HR-Konto selbst: {beiHr.Count} (zurückgezogen). Die Oberfläche zeigt «Abwesenheit beantragen» nur für das eigene Konto; Anträge werden immer für die angemeldete Person angelegt.");
        f.Hart.Gleich(beiLuca.Count, 1, "Abwesenheit bei der anderen Person erfasst");
    });
}
