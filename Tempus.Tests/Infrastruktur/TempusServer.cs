using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Tempus.Tests.Infrastruktur;

/// <summary>
/// Startet Tempus als eigenen Prozess mit einer frischen Kopie von Demodaten/tempus.sqlite3
/// in einem temporären Datenordner und auf einem freien Port. Jede Testklasse erhält so
/// denselben, wiederhergestellten Ausgangszustand (50 Personen, 3 Projekte, 1896 Buchungen).
/// </summary>
public sealed class TempusServer : IAsyncLifetime
{
    Process? prozess;
    readonly StringBuilder konsole = new();

    public Uri Adresse { get; private set; } = null!;
    public string Datenordner { get; } = Path.Combine(Path.GetTempPath(), "TempusTests", Guid.NewGuid().ToString("N"));
    public static string Projektstamm { get; } = SucheProjektstamm();
    public static string Demodatenbank => Path.Combine(Projektstamm, "Demodaten", "tempus.sqlite3");
    public string Anwendung { get; } = SucheAnwendung();
    public string Version => FileVersionInfo.GetVersionInfo(Anwendung).ProductVersion ?? "unbekannt";
    public string DemodatenSha256 { get; } = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Demodatenbank)))[..16];

    /// <summary>Kurzbeschreibung der Testumgebung für das Testprotokoll.</summary>
    public string Umgebung => $"Tempus {Version} · {Adresse} · Demodaten SHA-256 {DemodatenSha256} · Start {DateTime.Now:yyyy-MM-dd HH:mm:ss}";

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Datenordner);
        File.Copy(Demodatenbank, Path.Combine(Datenordner, "tempus.sqlite3"));
        await StartenAsync(FreierPort());
    }

    /// <summary>Beendet Tempus und startet es mit demselben Datenordner neu (Nachweis der dauerhaften Speicherung).</summary>
    public async Task NeustartenAsync()
    {
        Beenden();
        await StartenAsync(Adresse.Port);
    }

    async Task StartenAsync(int port)
    {
        Adresse = new Uri($"http://127.0.0.1:{port}/");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(Anwendung)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var a in new[] { Anwendung, "--Port", port.ToString(), "--DataDir", Datenordner, "--NoBrowser", "true" })
            start.ArgumentList.Add(a);
        prozess = Process.Start(start)!;
        prozess.OutputDataReceived += (_, e) => { lock (konsole) konsole.AppendLine(e.Data); };
        prozess.ErrorDataReceived += (_, e) => { lock (konsole) konsole.AppendLine(e.Data); };
        prozess.BeginOutputReadLine();
        prozess.BeginErrorReadLine();

        using var http = new HttpClient { BaseAddress = Adresse, Timeout = TimeSpan.FromSeconds(2) };
        var bis = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < bis)
        {
            if (prozess.HasExited) break;
            try
            {
                if ((await http.GetAsync("/")).StatusCode == HttpStatusCode.OK) return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(200);
        }
        throw new InvalidOperationException($"Tempus ist nicht gestartet.\n{konsole}");
    }

    void Beenden()
    {
        if (prozess is { HasExited: false })
        {
            prozess.Kill(entireProcessTree: true);
            prozess.WaitForExit(10000);
        }
        prozess?.Dispose();
        prozess = null;
    }

    public Task DisposeAsync()
    {
        Beenden();
        try { Directory.Delete(Datenordner, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return Task.CompletedTask;
    }

    /// <summary>Neuer HTTP-Client mit eigener Sitzung, angemeldet mit dem angegebenen Testkonto.</summary>
    public async Task<TempusClient> AnmeldenAsync(string login)
    {
        var client = new TempusClient(Adresse);
        var antwort = await client.AnmeldenAsync(login);
        if (antwort.Status != 204) throw new InvalidOperationException($"Anmeldung {login} fehlgeschlagen: {antwort.Status} {antwort.Fehler}");
        return client;
    }

    static int FreierPort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    static string SucheProjektstamm()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "Tempus.sln"))) return d.FullName;
        throw new DirectoryNotFoundException("Tempus.sln nicht gefunden.");
    }

    /// <summary>Tempus.dll aus dem Build von Tempus.Web, in derselben Konfiguration (Debug/Release) wie die Tests.</summary>
    static string SucheAnwendung()
    {
        var konfiguration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var dll = Path.Combine(Projektstamm, "Tempus.Web", "bin", konfiguration, "net10.0", "Tempus.dll");
        return File.Exists(dll) ? dll : throw new FileNotFoundException("Tempus.Web wurde nicht gebaut.", dll);
    }
}
