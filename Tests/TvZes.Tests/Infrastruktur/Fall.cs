// Rahmen für jeden Testfall: Metadaten (Anforderung, Prio, Methode, Testperson, Vorbedingung, Soll), Ist-Ergebnis,
// weiche und harte Prüfungen und die Ablage des Ergebnisses für das Testprotokoll.
//
// Weiche Prüfungen (f.Weich) sammeln Abweichungen und lassen den Testfall weiterlaufen, damit alle Teilprüfungen eines
// Falls ausgeführt und protokolliert werden. Am Ende wird der Fall rot, wenn eine weiche Prüfung abweicht.
// Harte Prüfungen (f.Hart) brechen sofort ab. Es gibt bewusst kein «erwartet rot»: Ein Fehler der Software bleibt rot.
using System.Collections;
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit.Sdk;

namespace TvZes.Tests.Infrastruktur;

public sealed record Meta
{
    public string Anforderung { get; init; } = "";
    public int Prio { get; init; }
    public string Methode { get; init; } = "";
    public string Testperson { get; init; } = "";
    public string Vorbedingung { get; init; } = "";
    public string Soll { get; init; } = "";
}

public sealed class Pruefabbruch(string meldung) : XunitException(meldung);

public sealed class Fallkontext
{
    readonly List<string> ist = [];
    internal readonly List<string> Abweichungen = [];
    public Erwartung Weich { get; }
    public Erwartung Hart { get; }
    public List<string> Belege { get; } = [];
    public string Umgebung { get; }
    public string Browser { get; set; } = "";
    public Meta Meta { get; set; }

    internal Fallkontext(Meta meta, string umgebung)
    {
        Meta = meta;
        Umgebung = umgebung;
        Weich = new Erwartung(this, hart: false);
        Hart = new Erwartung(this, hart: true);
    }

    /// <summary>Hält das Ist-Ergebnis im Testprotokoll fest.</summary>
    public void Ist(string text) => ist.Add(text);
    internal string IstText => string.Join(" / ", ist);

    /// <summary>Ordner für Belege (Screenshots, Exportdateien) dieses Testfalls.</summary>
    public string Belegordner { get; internal set; } = "";
    public string Belegpfad(string datei)
    {
        Directory.CreateDirectory(Belegordner);
        var p = Path.Combine(Belegordner, datei);
        Belege.Add(Ablage.Relativ(p));
        return p;
    }
}

public sealed class Erwartung(Fallkontext fall, bool hart)
{
    void Melden(bool ok, string text)
    {
        if (ok) return;
        fall.Abweichungen.Add(text);
        if (hart) throw new Pruefabbruch(text);
    }

    static string Zeigen(object? x) => x switch
    {
        null => "null",
        string s => $"«{s}»",
        JsonNode n => Json.Kompakt(n),
        IEnumerable e => "[" + string.Join(", ", e.Cast<object?>().Select(Zeigen)) + "]",
        _ => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "",
    };

    static bool Zahl(object? x, out decimal d)
    {
        switch (x)
        {
            case int or long or short or byte or decimal or double or float: d = Convert.ToDecimal(x, System.Globalization.CultureInfo.InvariantCulture); return true;
            case JsonValue v when v.GetValueKind() == System.Text.Json.JsonValueKind.Number: d = v.GetValue<decimal>(); return true;
            default: d = 0; return false;
        }
    }

    /// <summary>Gleichheit für Zahlen, Texte, Wahrheitswerte, JSON (tief) und Listen (elementweise).</summary>
    public static bool SindGleich(object? a, object? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (Zahl(a, out var x) && Zahl(b, out var y)) return x == y;
        if (a is JsonNode ja && b is JsonNode jb) return JsonNode.DeepEquals(ja, jb);
        if (a is string || b is string) return Equals(a.ToString(), b.ToString());
        if (a is IEnumerable ea && b is IEnumerable eb)
        {
            var la = ea.Cast<object?>().ToList(); var lb = eb.Cast<object?>().ToList();
            return la.Count == lb.Count && la.Zip(lb).All(p => SindGleich(p.First, p.Second));
        }
        return Equals(a, b);
    }

    public void Gleich(object? ist, object? soll, string text) => Melden(SindGleich(ist, soll), $"{text}: erwartet {Zeigen(soll)}, tatsächlich {Zeigen(ist)}");
    public void Ungleich(object? ist, object? nicht, string text) => Melden(!SindGleich(ist, nicht), $"{text}: darf nicht {Zeigen(nicht)} sein");
    public void Wahr(bool ok, string text) => Melden(ok, $"{text}: erwartet ja, tatsächlich nein");
    public void Falsch(bool wert, string text) => Melden(!wert, $"{text}: erwartet nein, tatsächlich ja");
    public void NichtNull(object? x, string text) => Melden(x is not null, $"{text}: nicht vorhanden");
    public void KleinerGleich(double ist, double grenze, string text) => Melden(ist <= grenze, $"{text}: erwartet ≤ {grenze}, tatsächlich {ist}");
    public void GroesserGleich(double ist, double grenze, string text) => Melden(ist >= grenze, $"{text}: erwartet ≥ {grenze}, tatsächlich {ist}");
    public void Groesser(double ist, double grenze, string text) => Melden(ist > grenze, $"{text}: erwartet > {grenze}, tatsächlich {ist}");
    public void Enthaelt(string? text, string teil, string beschreibung) => Melden(text?.Contains(teil) == true, $"{beschreibung}: «{text}» enthält «{teil}» nicht");
    public void EnthaeltNicht(string? text, string teil, string beschreibung) => Melden(text?.Contains(teil) != true, $"{beschreibung}: «{text}» enthält «{teil}»");
    public void Passt(string? text, string muster, string beschreibung) =>
        Melden(text is not null && Regex.IsMatch(text, muster, RegexOptions.IgnoreCase), $"{beschreibung}: «{text}» passt nicht zu /{muster}/i");
    public void PasstNicht(string? text, string muster, string beschreibung) =>
        Melden(text is null || !Regex.IsMatch(text, muster, RegexOptions.IgnoreCase), $"{beschreibung}: «{text}» passt zu /{muster}/i");
    public void EinesVon<T>(T ist, IEnumerable<T> erlaubt, string text) => Melden(erlaubt.Any(e => SindGleich(ist, e)), $"{text}: erwartet eines von {Zeigen(erlaubt)}, tatsächlich {Zeigen(ist)}");
    public void Leer<T>(IEnumerable<T> liste, string text) => Melden(!liste.Any(), $"{text}: erwartet keine, tatsächlich {Zeigen(liste)}");
}

public static class Faelle
{
    static readonly Regex TfMuster = new(@"^(?<tf>TF-[A-Z]+-\d+(?:-\d+)?(?:-R-[A-Z]+)?)\s*·\s*(?<titel>.*?)(?:\s*\[(?<umg>[^\]]+)\])?$");

    /// <summary>
    /// Führt einen Testfall aus. TF-ID und Titel stammen aus dem Anzeigenamen des Tests («TF-… · Titel [Umgebung]»).
    /// Das Ergebnis (Status, Ist, Abweichungen, Dauer, Belege) landet in ergebnisse/testergebnisse.jsonl.
    /// </summary>
    public static async Task Ausfuehren(Meta meta, Func<Fallkontext, Task> rumpf, string umgebung = "api")
    {
        var test = TestContext.Current.Test ?? throw new InvalidOperationException("Kein Testkontext");
        var m = TfMuster.Match(test.TestDisplayName);
        var tf = m.Success ? m.Groups["tf"].Value : test.TestDisplayName.Split(' ')[0];
        var titel = m.Success ? m.Groups["titel"].Value : test.TestDisplayName;
        var f = new Fallkontext(meta, umgebung)
        {
            Belegordner = Path.Combine(Ablage.Artefakte, $"{tf}-{umgebung}"),
        };
        var start = DateTimeOffset.Now;
        var uhr = Stopwatch.StartNew();
        Exception? fehler = null;
        try
        {
            await rumpf(f);
            if (f.Abweichungen.Count > 0) throw new Pruefabbruch(string.Join("\n", f.Abweichungen));
        }
        catch (Exception ex) { fehler = ex; }
        uhr.Stop();
        var abweichung = fehler switch
        {
            null => "",
            Pruefabbruch => string.Join(" | ", f.Abweichungen),
            _ => string.Join(" | ", f.Abweichungen.Append($"{fehler.GetType().Name}: {fehler.Message.Split('\n')[0]}")),
        };
        var aus = TestContext.Current.TestOutputHelper;
        aus?.WriteLine($"Soll: {f.Meta.Soll}");
        aus?.WriteLine($"Ist:  {f.IstText}");
        if (abweichung.Length > 0) aus?.WriteLine($"Abweichung: {abweichung}");
        Ablage.Schreiben(new Testergebnis
        {
            Tf = tf, Titel = titel, Klasse = test.TestCase.TestClassName ?? "", Umgebung = umgebung, Browser = f.Browser,
            Anforderung = f.Meta.Anforderung, Prio = f.Meta.Prio, Methode = f.Meta.Methode, Testperson = f.Meta.Testperson,
            Vorbedingung = f.Meta.Vorbedingung, Soll = f.Meta.Soll, Ist = f.IstText,
            Status = fehler is null ? "bestanden" : "nicht bestanden", Abweichung = abweichung,
            DauerS = Math.Round(uhr.Elapsed.TotalSeconds, 1), Start = start, Beleg = f.Belege,
        });
        if (fehler is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fehler).Throw();
    }
}
