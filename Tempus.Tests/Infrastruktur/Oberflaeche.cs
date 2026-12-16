using Microsoft.Playwright;

namespace Tempus.Tests.Infrastruktur;

/// <summary>Bedienschritte in der Tempus-Oberfläche, so wie eine Person sie ausführt.</summary>
public sealed class Oberflaeche(IPage seite, Uri adresse)
{
    public IPage Seite => seite;
    public ILocator Dialog => seite.Locator("#dialog");
    public ILocator Formularfehler => seite.Locator("#formerror");
    public ILocator Hinweis => seite.Locator("#notice");

    public async Task AnmeldenAsync(string login)
    {
        await seite.GotoAsync(adresse.ToString());
        await seite.Locator("input[name=login]").FillAsync(login);
        await seite.Locator("input[name=password]").FillAsync(Testdaten.Passwort);
        await seite.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await seite.GetByRole(AriaRole.Button, new() { Name = "Abmelden" }).WaitForAsync();
    }

    /// <summary>Wechselt zur Seite «Arbeitszeiten» und wählt den Monat.</summary>
    public async Task JournalOeffnenAsync(string monat)
    {
        await seite.Locator("nav [data-action=tab][data-id='1']").ClickAsync();
        await seite.Locator("#month").FillAsync(monat);
        await seite.Locator(".heading h1", new() { HasText = "Arbeitszeiten" }).WaitForAsync();
    }

    /// <summary>Öffnet «Zeit erfassen», füllt das Formular aus und klickt auf Speichern.</summary>
    public async Task ZeitErfassenAsync(string tag, int projekt, string von, string bis, int pause, string notiz)
    {
        await seite.GetByRole(AriaRole.Button, new() { Name = "Zeit erfassen" }).ClickAsync();
        await FormularAusfuellenAsync(tag, projekt, von, bis, pause, notiz);
        await seite.Locator("#submit").ClickAsync();
    }

    public async Task FormularAusfuellenAsync(string tag, int projekt, string von, string bis, int pause, string notiz)
    {
        await seite.Locator("#editor input[name=day]").FillAsync(tag);
        await seite.Locator("#editor select[name=projectId]").SelectOptionAsync(projekt.ToString());
        await seite.Locator("#editor input[name=from]").FillAsync(von);
        await seite.Locator("#editor input[name=to]").FillAsync(bis);
        await seite.Locator("#editor input[name=pause]").FillAsync(pause.ToString());
        await seite.Locator("#editor textarea[name=note]").FillAsync(notiz);
    }

    /// <summary>Zeile des Buchungsjournals mit dieser Notiz.</summary>
    public ILocator Zeile(string notiz) => seite.Locator("tr", new() { HasText = notiz });

    public async Task<Dictionary<string, string>> FormularwerteAsync() => new()
    {
        ["day"] = await seite.Locator("#editor input[name=day]").InputValueAsync(),
        ["projectId"] = await seite.Locator("#editor select[name=projectId]").InputValueAsync(),
        ["from"] = await seite.Locator("#editor input[name=from]").InputValueAsync(),
        ["to"] = await seite.Locator("#editor input[name=to]").InputValueAsync(),
        ["pause"] = await seite.Locator("#editor input[name=pause]").InputValueAsync(),
        ["note"] = await seite.Locator("#editor textarea[name=note]").InputValueAsync(),
    };
}
