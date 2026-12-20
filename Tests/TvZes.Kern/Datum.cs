// Datums- und Zeithilfen. Tempus arbeitet mit ISO-Daten (JJJJ-MM-TT) und Minuten seit Mitternacht.
using System.Globalization;
using System.Text.Json.Nodes;

namespace TvZes;

public static class Datum
{
    public static DateOnly Tag(string iso) => DateOnly.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string PlusTage(string iso, int n) => Iso(Tag(iso).AddDays(n));
    public static string Monat(string iso) => iso[..7];
    public static string NaechsterMonat(string monat) => Monat(Iso(Tag(monat + "-01").AddMonths(1)));
    /// <summary>0 = Montag … 6 = Sonntag (Reihenfolge der Tempus-Wochenpläne).</summary>
    public static int Wochentag(string iso) => ((int)Tag(iso).DayOfWeek + 6) % 7;
    public static string HhMm(int min) => $"{min / 60:00}:{min % 60:00}";
    public static string TtMmJjjj(string iso) => $"{iso[8..10]}.{iso[5..7]}.{iso[..4]}";
    public static int Netto(JsonNode e) => e.I("toMin") - e.I("fromMin") - e.I("pause");
    public static string FmtH(int min) => $"{(min < 0 ? "−" : "")}{Math.Abs(min) / 60} h {Math.Abs(min) % 60:00} min";
    public static IEnumerable<string> TageZwischen(string von, string bis)
    {
        for (var d = Tag(von); d <= Tag(bis); d = d.AddDays(1)) yield return Iso(d);
    }
    /// <summary>Ordinaler Vergleich zweier ISO-Daten (a &lt; b).</summary>
    public static bool Vor(string a, string b) => string.CompareOrdinal(a, b) < 0;
    public static bool VorOderGleich(string a, string b) => string.CompareOrdinal(a, b) <= 0;
    /// <summary>Ein Montag sicher in der Zukunft: erster Montag ab dem 8. des Folgemonats, plus «wochen» Wochen.
    /// Für Anträge, die nicht in einen offenen oder abgeschlossenen Monat fallen dürfen.</summary>
    public static string ZukuenftigerMontag(string heute, int wochen = 0)
    {
        var d = Tag(NaechsterMonat(Monat(heute)) + "-08");
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        return Iso(d.AddDays(7 * wochen));
    }

    /// <summary>Buchung in der Form, die PUT /api/entries erwartet (zum Ändern und Zurückstellen).</summary>
    public static JsonObject AlsEingabe(JsonNode e) => Json.O(new
    {
        day = e.S("day"), from = HhMm(e.I("fromMin")), to = HhMm(e.I("toMin")), pause = e.I("pause"), projectId = e.I("projectId"), note = e.S("note"),
    });
}

public static class Testtage
{
    /// <summary>
    /// Sucht für die angemeldete Person einen vergangenen Tag (vor heute bzw. vor «vor») ohne Buchungen und ohne bewilligte Abwesenheit.
    /// nurWerktag: nur Tage mit Plan &gt; 0 (wirkt aufs Soll). Heute stammt vom Server (state.today), nicht vom Testrechner.
    /// </summary>
    public static async Task<string> FreierTag(Sitzung s, bool nurWerktag = true, int ueberspringen = 0, string? vor = null)
    {
        var st = await s.State();
        var start = st["person"].S("start");
        var blockiert = st.L("absences").Where(a => a.S("status") == "Bewilligt")
            .SelectMany(a => Datum.TageZwischen(a.S("von"), a.S("bis"))).ToHashSet();
        var monate = new Dictionary<string, JsonNode>();
        var d = Datum.PlusTage(vor ?? st.S("today"), -1);
        for (var i = 0; i < 60; i++, d = Datum.PlusTage(d, -1))
        {
            if (Datum.Vor(d, start)) break;
            var m = Datum.Monat(d);
            if (!monate.TryGetValue(m, out var ms)) monate[m] = ms = await s.State(null, m);
            if (ms.B("closed")) continue;
            var zeile = ms.L("days").FirstOrDefault(x => x.S("day") == d);
            if (nurWerktag && (zeile is null || zeile.I("plan") == 0)) continue;
            if (ms.L("entries").Any(e => e.S("day") == d) || blockiert.Contains(d)) continue;
            if (ueberspringen-- > 0) continue;
            return d;
        }
        throw new InvalidOperationException("Kein freier Testtag gefunden für " + s.Login);
    }
}
