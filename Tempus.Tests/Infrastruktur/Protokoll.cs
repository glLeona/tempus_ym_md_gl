namespace Tempus.Tests.Infrastruktur;

/// <summary>
/// Schreibt Umgebung, Prüfschritte und Ist-Ergebnisse in die Testausgabe.
/// Diese Ausgabe erscheint pro Testfall im Testprotokoll (TRX und HTML, siehe Tests-ausfuehren.ps1).
/// </summary>
public sealed class Protokoll(ITestOutputHelper ausgabe, TempusServer server)
{
    bool kopf;

    void Kopf()
    {
        if (kopf) return;
        kopf = true;
        ausgabe.WriteLine($"Umgebung: {server.Umgebung}");
    }

    public void Schritt(string text) { Kopf(); ausgabe.WriteLine($"Schritt: {text}"); }
    public void Ist(string text) { Kopf(); ausgabe.WriteLine($"Ist: {text}"); }
}

/// <summary>Prüfungen für Fehlermeldungen nach FA-VA-06 (verständlich, deutsch, keine technischen Angaben).</summary>
public static class Meldung
{
    static readonly string[] Technisch = ["Exception", "SQLite", "SQL", "Stack", "System.", "Traceback", "undefined", "NaN"];

    /// <summary>
    /// Die Eingabe wurde mit HTTP 400 abgelehnt, die Meldung nennt die Ursache (Stichwort) und enthält keine technischen Angaben.
    /// </summary>
    public static void IstVerstaendlich(Antwort a, string ursache)
    {
        Assert.True(a.Status == 400, $"Erwartet HTTP 400 mit Meldung, erhalten {a}");
        Assert.False(string.IsNullOrWhiteSpace(a.Fehler), "Keine Fehlermeldung erhalten.");
        Assert.Contains(ursache, a.Fehler!, StringComparison.OrdinalIgnoreCase);
        foreach (var t in Technisch) Assert.DoesNotContain(t, a.Fehler!, StringComparison.Ordinal);
    }
}
