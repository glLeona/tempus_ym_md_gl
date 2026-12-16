namespace Tempus.Tests.Infrastruktur;

/// <summary>
/// Testdaten aus dem gemeinsamen Ausgangsstand Demodaten/tempus.sqlite3.
/// Alle Personen sind seit 01.10.2026 eingetreten, die Demobuchungen reichen vom 01.10. bis 25.11.2026.
/// Neue Testbuchungen werden deshalb im Dezember 2026 erfasst, wo der Ausgangsstand keine Buchungen enthält.
/// Jeder Testfall verwendet ein eigenes Konto, damit sich die Testfälle nicht gegenseitig beeinflussen.
/// </summary>
public static class Testdaten
{
    public const string Passwort = "Tempus-Demo26!";

    // Projekte im Ausgangsstand (Projekt-ID)
    public const int Kundenportal = 1;
    public const int BetriebSupport = 2;
    public const int Weiterbildung = 3;

    // Testtage ohne Buchungen im Ausgangsstand
    public const string Monat = "2026-12";
    public const string Montag = "2026-12-07";
    public const string Dienstag = "2026-12-08";
    public const string Mittwoch = "2026-12-09";
    public const string Donnerstag = "2026-12-10";

    // Monat mit Demobuchungen, der für den Monatsabschluss verwendet wird
    public const string Oktober = "2026-10";
    public const string November = "2026-11";

    public static string Heute => DateTime.Today.ToString("yyyy-MM-dd");
    public static string Morgen => DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
    public static string ErsterTagNaechsterMonat => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1).ToString("yyyy-MM-dd");

    public static int Minuten(string hhmm) => int.Parse(hhmm[..2]) * 60 + int.Parse(hhmm[3..]);
}
