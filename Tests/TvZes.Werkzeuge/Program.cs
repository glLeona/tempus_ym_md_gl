// Werkzeuge rund um die TV-ZES-Tests. Aufruf aus dem Ordner Tests:
//
//   dotnet run --project TvZes.Werkzeuge -- aufraeumen               Ausgangszustand der Testumgebung wiederherstellen
//   dotnet run --project TvZes.Werkzeuge -- last gleichzeitig        TB-4: 50 Benutzer × 10 Einträge gleichzeitig, Wettlauf
//   dotnet run --project TvZes.Werkzeuge -- last auswertung          TB-4: Auswertungen unter paralleler Last
//   dotnet run --project TvZes.Werkzeuge -- last dauer [--minuten=N] TB-4: Dauerlast 50 Benutzer (Standard 60 min)
//   dotnet run --project TvZes.Werkzeuge -- protokoll                Testprotokoll (MD, CSV, XLSX), Rückverfolgbarkeit, Fehlerberichte
//   dotnet run --project TvZes.Werkzeuge -- nachtest FB-01 [FB-02 …] Nachtest nach einer Korrektur
//   dotnet run --project TvZes.Werkzeuge -- schwaerzen               Zugangsdaten aus ergebnisse/ entfernen
using TvZes;
using TvZes.Werkzeuge;

var befehl = args.FirstOrDefault() ?? "";
var rest = args.Skip(1).ToArray();
try
{
    return befehl switch
    {
        "aufraeumen" => await Aufraeumen(),
        "last" when rest.Length > 0 => await Lasttest.Ausfuehren(rest[0], rest[1..]) > 0 ? 1 : 0,
        "protokoll" => Protokoll.Erzeugen(),
        "nachtest" => await Nachtest.Ausfuehren(rest),
        "schwaerzen" => Schwaerzen(),
        _ => Hilfe(),
    };
}
catch (Exception e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

static async Task<int> Aufraeumen() { await TvZes.Aufraeumen.Ausfuehren(Console.WriteLine); return 0; }
static int Schwaerzen() { Console.WriteLine($"Geschwärzt: {Ablage.Schwaerzen()} Dateien"); return 0; }
static int Hilfe()
{
    Console.WriteLine("Befehle: aufraeumen | last gleichzeitig|auswertung|dauer|kurz [--minuten=N] | protokoll | nachtest FB-01 … | schwaerzen");
    return 1;
}
