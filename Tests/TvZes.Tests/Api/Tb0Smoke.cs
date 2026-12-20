// Smoke-Test (TK 7.1 Eintrittskriterium): Anmeldung mit jeder Rolle, einen Eintrag speichern, Monatsabrechnung einer Person öffnen.
// Fällt er durch, wird die Version an das Entwicklungsteam zurückgegeben.
using static TvZes.Tests.Infrastruktur.Pruefhilfen;

namespace TvZes.Tests.Api;

public class Tb0Smoke
{
    [Fact(DisplayName = "TF-SM-01 · Smoke-Test: Anmeldung je Rolle, Eintrag speichern, Monatsabrechnung öffnen")]
    public Task TF_SM_01() => Faelle.Ausfuehren(new Meta
    {
        Anforderung = "TK 7.1 (Eintrittskriterium)", Prio = 1, Methode = "Smoke-Test", Testperson = "TP-01, TP-06, TP-08, TP-09, TP-11",
        Soll = "Alle fünf Rollen melden sich an (HTTP 204), Rolle stimmt; TP-01 speichert und löscht einen Eintrag; HR öffnet die Monatsabrechnung von TP-01.",
    }, async f =>
    {
        var rollen = new Dictionary<string, string> { ["TP-01"] = "Mitarbeit", ["TP-06"] = "Projektleitung", ["TP-08"] = "Entwicklungsleitung", ["TP-09"] = "HR", ["TP-11"] = "Administration" };
        var ergebnis = new List<string>();
        foreach (var (tp, rolle) in rollen)
        {
            await using var s = await Sitzung.An(tp);
            var ich = await s.Ich();
            f.Hart.Gleich(ich.S("role"), rolle, $"Rolle von {tp}");
            ergebnis.Add($"{ich.S("login")}={ich.S("role")}");
        }
        await using var nora = await Sitzung.An("TP-01");
        var d = await Testtage.FreierTag(nora);
        var r = await nora.Buchen(new { day = d, from = "08:00", to = "08:30", projectId = P1, note = "TVZES-SMOKE" });
        f.Hart.Gleich(r.Status, 204, $"Eintrag speichern ({r.Text})");
        var e = (await nora.State(null, Monat(d))).L("entries").FirstOrDefault(x => x.S("note") == "TVZES-SMOKE" && x.S("day") == d);
        f.Hart.NichtNull(e, "gespeicherter Eintrag");
        f.Hart.Gleich((await nora.Del($"api/entries/{e!.I("id")}")).Status, 204, "Eintrag löschen");
        await using var hr = await Sitzung.An("TP-09");
        var rep = await hr.State((await nora.Ich()).I("id"), "2026-11");
        f.Hart.NichtNull(rep["summary"]?["balance"], "Saldo in der Monatsabrechnung");
        f.Ist($"Anmeldungen ok ({string.Join(", ", ergebnis)}); Eintrag {d} gespeichert und gelöscht; Monatsabrechnung Nov TP-01 geöffnet (Saldo {rep["summary"].I("balance")} min).");
    });
}
