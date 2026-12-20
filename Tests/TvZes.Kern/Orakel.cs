// Unabhängige Referenzrechnung (Testorakel) für Soll, Ist, Gutschrift und Saldo.
// Bildet die Regeln aus PH TV-ZES (FA-AR-01 bis 03) mit der Klärung F-1 (Wochenplan je Person, Pflichtenheft Tempus F07/F08/F11) nach.
// Verwendet nur Rohdaten (Pläne, Buchungen, Abwesenheiten), nie die vom System berechneten Summen und nie den Tempus-Code.
using System.Text.Json.Nodes;

namespace TvZes;

public sealed record Referenztag(string Tag, string? Art, int Plan, int Soll, int Arbeit, int Gutschrift, int? Delta);

public sealed record Referenzmonat(int Vortrag, int Ist, int Soll, int Gutschrift, int Differenz, int Saldo, int Unbezahlt, IReadOnlyList<Referenztag> Tage);

public static class Orakel
{
    /// <param name="st">Antwort von /api/state der Person (person, plans, absences)</param>
    /// <param name="alleBuchungen">alle Buchungen seit Eintritt bis Ende des Monats</param>
    public static Referenzmonat Monat(JsonNode st, IEnumerable<JsonNode> alleBuchungen, string monat, string heute)
    {
        var person = st["person"]!;
        var start = Datum.Tag(person.S("start"));
        var erster = Datum.Tag(monat + "-01");
        var letzter = erster.AddMonths(1).AddDays(-1);
        var bis = Datum.Tag(heute);
        var plaene = st.L("plans").OrderBy(p => p.S("since"), StringComparer.Ordinal).ToList();
        var bewilligt = st.L("absences").Where(a => a.S("status") == "Bewilligt").ToList();
        var arbeit = alleBuchungen.GroupBy(e => e.S("day")).ToDictionary(g => g.Key, g => g.Sum(Datum.Netto));

        int PlanAm(DateOnly d)
        {
            var p = plaene.LastOrDefault(x => Datum.Tag(x.S("since")) <= d) ?? plaene[0];
            return p.S("minutes").Split(',').Select(int.Parse).ElementAt(Datum.Wochentag(Datum.Iso(d)));
        }
        string? ArtAm(DateOnly d) => bewilligt.FirstOrDefault(a => Datum.Tag(a.S("von")) <= d && d <= Datum.Tag(a.S("bis")))?.S("kind");

        int vortrag = person.I("opening"), ist = 0, soll = 0, gut = 0, unbezahlt = 0;
        var tage = new List<Referenztag>();
        for (var d = start < erster ? start : erster; d <= letzter; d = d.AddDays(1))
        {
            var plan = d >= start ? PlanAm(d) : 0;
            var art = ArtAm(d);
            var s = art is "Unbezahlter Urlaub" or "Sabbatical" ? 0 : plan;
            var g = art is "Ferien" or "Krankheit" ? s : 0;
            var a = arbeit.GetValueOrDefault(Datum.Iso(d));
            if (d < erster) { if (d <= bis) vortrag += a + g - s; continue; }
            if (d <= bis) { ist += a; soll += s; gut += g; if (s == 0 && plan > 0) unbezahlt += plan; }
            tage.Add(new Referenztag(Datum.Iso(d), art, plan, s, a, g, d <= bis ? a + g - s : null));
        }
        if (start > letzter) vortrag = 0;
        return new Referenzmonat(vortrag, ist, soll, gut, ist + gut - soll, vortrag + ist + gut - soll, unbezahlt, tage);
    }
}
