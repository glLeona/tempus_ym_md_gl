// Projekt-IDs zur Laufzeit: Name und Kennung (P1–P3) stehen in testdaten/testpersonen.json, die ID vergibt der Server.
// So laufen die Tests auch auf einer Testumgebung, auf der die Projekte andere IDs haben.
namespace TvZes;

public static class Projekte
{
    static Dictionary<string, int>? ids;

    /// <summary>Liest die Projektliste einmal je Lauf mit dem Admin-Konto (TP-11) und ordnet sie den Kennungen zu.</summary>
    public static async Task Laden()
    {
        if (ids is not null) return;
        await using var admin = await Sitzung.An("TP-11");
        var amServer = (await admin.State()).L("projects").ToDictionary(p => p.S("name")!, p => p.I("id"));
        ids = [];
        foreach (var (kennung, p) in Konfiguration.Personen["projekte"]!.AsObject())
            if (amServer.TryGetValue(p.S("name")!, out var id)) ids[kennung] = id;
    }

    public static int Id(string kennung) =>
        ids is null ? throw new InvalidOperationException("Projekte.Laden() wurde nicht aufgerufen")
        : ids.TryGetValue(kennung, out var id) ? id : throw new KeyNotFoundException($"Projekt {kennung} gibt es auf der Testumgebung nicht");

    public static string Name(string kennung) => Konfiguration.Personen["projekte"]![kennung].S("name")!;

    public static int P1 => Id("P1");
    public static int P2 => Id("P2");
    public static int P3 => Id("P3");
}
