// Stellt den Ausgangszustand der Testumgebung wieder her (TK 4.4 «Zurücksetzen», Annahme TK-A4).
// Entfernt nur Daten, die von den Tests stammen (Notiz beginnt mit «TVZES»), und setzt geänderte Zuordnungen
// (Projektleitung, Wochenplan TP-03, Monatsabschlüsse TP-13/TP-14, Passwort TP-15) zurück.
// Läuft vor und nach jedem Testlauf automatisch; einzeln: dotnet run --project TvZes.Werkzeuge -- aufraeumen
using System.Text.Json.Nodes;

namespace TvZes;

public static class Aufraeumen
{
    public const string Testnotiz = "TVZES";
    public static string AltPasswort => Konfiguration.Passwort + "-TVZES";

    static bool IstTest(string? notiz) => notiz?.StartsWith(Testnotiz, StringComparison.Ordinal) == true;

    public static async Task<(int Buchungen, int Antraege)> Ausfuehren(Action<string>? log = null)
    {
        log ??= _ => { };
        await using var hr = await Sitzung.An("TP-09");
        await using var hr2 = await Sitzung.An("TP-10");
        await using var admin = await Sitzung.An("TP-11");
        var st = await hr.State();
        var heute = st.S("today");
        var monate = new List<string>();
        for (var m = "2026-10"; string.CompareOrdinal(m, Datum.Monat(heute)) <= 0; m = Datum.NaechsterMonat(m)) monate.Add(m);
        var nachLogin = st.L("people").ToDictionary(p => p.S("login"));
        int geloescht = 0, antraege = 0;

        // 1. Passwort von TP-15 zurücksetzen, falls ein früherer Lauf abgebrochen wurde.
        try { await (await Sitzung.An("TP-15")).DisposeAsync(); }
        catch
        {
            try
            {
                await using var s = await Sitzung.An("TP-15", AltPasswort);
                await s.Post("api/password", new { old = AltPasswort, newPassword = Konfiguration.Passwort });
                log("Passwort TP-15 zurückgesetzt");
            }
            catch { /* Konto evtl. kurz gesperrt */ }
        }

        // 2. Monatsabschlüsse und Lohnblätter der Zustandstests öffnen (jüngster zuerst).
        foreach (var tp in new[] { "TP-13", "TP-14" })
        {
            if (!nachLogin.TryGetValue(Konfiguration.Login(tp), out var p)) continue;
            var id = p.I("id");
            foreach (var m in Enumerable.Reverse(monate))
            {
                if (!(await hr.State(id, m)).B("closed")) continue;
                var slip = await hr.Get($"api/hr/slip/{id}?month={m}");
                if (slip.Json?["slip"]?["eingabe"].B("definitiv") == true) await hr.Post($"api/hr/slip/{id}/reopen?month={m}");
                var r = await hr.Post($"api/people/{id}/close", new { month = m, closed = false });
                log($"Monat {m} von {p.S("login")} geöffnet: {r.Status}");
            }
        }

        // 3. Buchungen, Anträge und Uhren mit Testnotiz entfernen (je Person mit deren eigener Sitzung).
        var offen = new Dictionary<string, (List<int> E, List<JsonNode> A, bool Uhr)>();
        foreach (var p in st.L("people"))
            foreach (var m in monate)
            {
                var s = await hr.State(p.I("id"), m);
                var e = s.L("entries").Where(x => IstTest(x.S("note"))).Select(x => x.I("id")).ToList();
                var a = m == monate[0] ? s.L("absences").Where(x => IstTest(x.S("note")) && x.S("status") is "Beantragt" or "Bewilligt").ToList() : [];
                var t = m == monate[0] && s["timer"] is JsonObject;
                if (e.Count == 0 && a.Count == 0 && !t) continue;
                var o = offen.GetValueOrDefault(p.S("login"), ([], [], false));
                o.E.AddRange(e); o.A.AddRange(a);
                offen[p.S("login")] = (o.E, o.A, o.Uhr || t);
            }
        foreach (var (login, o) in offen)
        {
            foreach (var a in o.A.Where(x => x.S("status") == "Bewilligt"))
            {
                var entscheider = login == hr.Login ? hr2 : hr;
                await entscheider.Put($"api/absences/{a.I("id")}", new { status = "Widerrufen" });
                antraege++;
            }
            Sitzung s;
            try { s = await Sitzung.An(login); }
            catch (Exception ex) { log($"Anmeldung {login} nicht möglich: {ex.Message}"); continue; }
            await using (s)
            {
                foreach (var a in o.A.Where(x => x.S("status") == "Beantragt")) { await s.Put($"api/absences/{a.I("id")}", new { status = "Zurückgezogen" }); antraege++; }
                foreach (var id in o.E) if ((await s.Del($"api/entries/{id}")).Status == 204) geloescht++;
                if (o.Uhr && (await s.State())["timer"] is JsonObject uhr && IstTest(uhr.S("note"))) await s.Del("api/timer");
            }
        }

        // 4. Projektleitungen auf den festgehaltenen Ausgangsstand (testdaten/ausgangsstand.json), übrige Projekte ohne Leitung.
        var ausgang = Konfiguration.Testdatei("ausgangsstand.json");
        var leitung = ausgang["projektleitungen"]!.AsObject();
        foreach (var pr in (await admin.State()).L("projects"))
        {
            int? soll = leitung[pr.S("name")]?.GetValue<string>() is { } l && nachLogin.TryGetValue(l, out var lp) ? lp.I("id") : null;
            if (pr.IOpt("leadId") != soll)
            {
                await admin.Put($"api/projects/{pr.I("id")}/lead", new { personId = soll });
                log($"Leitung {pr.S("name")} zurückgesetzt");
            }
        }

        // 5. Wochenpläne gemäss testdaten/ausgangsstand.json (ein Test setzt für TP-03 einen anderen Plan)
        foreach (var (tp, w) in ausgang["wochenplaene"]!.AsObject())
        {
            if (!nachLogin.TryGetValue(Konfiguration.Login(tp), out var person)) continue;
            var seit = w.S("seit");
            var minuten = w!["minuten"]!.AsArray().Select(x => x!.GetValue<int>()).ToArray();
            var plan = (await admin.State(person.I("id"), Datum.Monat(seit))).L("plans").FirstOrDefault(x => x.S("since") == seit);
            if (plan is not null && plan.S("minutes") != string.Join(",", minuten))
            {
                await admin.Post($"api/people/{person.I("id")}/plan", new { since = seit, minutes = minuten });
                log($"Wochenplan {tp} zurückgesetzt");
            }
        }
        log($"Aufgeräumt: {geloescht} Buchungen, {antraege} Anträge.");
        return (geloescht, antraege);
    }
}
