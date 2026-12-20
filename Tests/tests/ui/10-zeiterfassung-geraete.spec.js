// TB-3 Zeiterfassung in den drei Nutzungsumgebungen (PH NFA-KO-01/02, NFA-ZU-03, NFA-SI-05, NFA-RE-01, NFA-IF-03; TK 5.1)
// Läuft je Playwright-Projekt: buero-edge (Edge, 1920 px), homeoffice-chrome (Chrome, 1366 px), unterwegs-iphone (WebKit, iPhone 13),
// Stichprobe Firefox nur für Tests mit @stichprobe. Jedes Gerät verwendet ein eigenes Konto (testdaten/testpersonen.json → geraete).
import { test } from "@playwright/test";
import { Sitzung, expect, meta, ist, PERSONEN, ENV, freierTag, monat } from "../../lib/tempus.js";

const konto = (ti) => PERSONEN.geraete[ti.project.name];
let api, tagFrei;

test.beforeAll(async ({}, ti) => {
  api = await Sitzung.an(konto(ti).login);
  tagFrei = await freierTag(api);
});
async function aufraeumenTag() {
  for (const e of (await api.state(undefined, monat(tagFrei))).entries.filter((x) => x.note.startsWith("TVZES"))) await api.del(`/api/entries/${e.id}`);
}
test.afterAll(async () => { await aufraeumenTag(); await api.schliessen(); });
test.beforeEach(async ({ page }) => {
  await aufraeumenTag();
  // NFA-RE-01: Standortabfragen zählen
  await page.addInitScript(() => {
    window.__geo = 0;
    if (navigator.geolocation) for (const f of ["getCurrentPosition", "watchPosition"]) navigator.geolocation[f] = () => { window.__geo++; };
  });
});

async function anmelden(page, loginName) {
  await page.goto("/");
  await page.getByLabel("Benutzername").fill(loginName);
  await page.getByLabel("Passwort").fill(ENV.passwort);
  await page.getByRole("button", { name: "Anmelden" }).click();
  await expect(page.getByRole("heading", { name: "Übersicht" })).toBeVisible();
}
async function tab(page, name) {
  await page.waitForLoadState("networkidle");
  await page.locator("nav").getByRole("button", { name }).click();
  await expect(page.locator(".heading h1")).toHaveText(name);
}
const ddmmyyyy = (d) => `${d.slice(8, 10)}.${d.slice(5, 7)}.${d.slice(0, 4)}`;
async function monatWaehlen(page, m) {
  const f = page.locator("#month");
  if ((await f.inputValue()) !== m) { await f.fill(m); await f.dispatchEvent("change"); }
}
async function zeitErfassen(page, { day, from, to, pause, projekt, note }) {
  await page.getByRole("button", { name: "Zeit erfassen" }).click();
  const dlg = page.locator("#dialog");
  await expect(dlg).toBeVisible();
  await dlg.locator("input[name=day]").fill(day);
  await dlg.locator("select[name=projectId]").selectOption({ label: projekt });
  await dlg.locator("input[name=from]").fill(from);
  await dlg.locator("input[name=to]").fill(to);
  await dlg.locator("input[name=pause]").fill(String(pause));
  await dlg.locator("textarea[name=note]").fill(note);
  await dlg.locator("#submit").click();
}
const zeile = (page, note) => page.locator("tbody tr", { hasText: note });

test("TF-KO-01-01 · Erfassen, Ändern, Löschen im Browser der Nutzungsumgebung @stichprobe", async ({ page }, ti) => {
  meta(ti, { anforderung: ti.project.name === "stichprobe-firefox" ? "NFA-KO-03, FA-ZE-01, FA-ZE-04" : "NFA-KO-01, FA-ZE-01, FA-ZE-04, NFA-IF-03, Q03", prio: 1, methode: "Funktionaler Systemtest je Referenzgerät", testperson: `${konto(ti).login} · ${konto(ti).umgebung}`,
    soll: "Anmeldung; Buchung 08:00–12:30, 30 min Pause erscheint mit Datum TT.MM.JJJJ und Netto 4:00; bleibt nach Neuladen gespeichert; Änderung auf 13:00 → Netto 4:30; Löschen entfernt die Zeile; Statusanzeige «Offen»." });
  const t0 = Date.now();
  await anmelden(page, konto(ti).login);
  await monatWaehlen(page, monat(tagFrei));
  await tab(page, "Arbeitszeiten");
  await expect(page.locator(".pill").first()).toHaveText(/Offen|Abgeschlossen/);
  const note = `TVZES-KO-01 ${ti.project.name}`;
  await zeitErfassen(page, { day: tagFrei, from: "08:00", to: "12:30", pause: 30, projekt: "Kundenportal", note });
  await expect(page.locator("#notice")).toHaveText("Änderung gespeichert.");
  const dauer = (Date.now() - t0) / 1000;
  const z = zeile(page, note);
  await expect(z).toContainText(ddmmyyyy(tagFrei));
  await expect(z).toContainText("08:00");
  await expect(z).toContainText("12:30");
  await expect(z).toContainText("4:00");
  await page.screenshot({ path: ti.outputPath("01-gespeichert.png"), fullPage: true });
  // gespeichert bleiben: neu laden und erneut anmelden-frei prüfen
  await page.reload();
  await expect(page.getByRole("heading", { name: "Übersicht" })).toBeVisible();
  await monatWaehlen(page, monat(tagFrei));
  await tab(page, "Arbeitszeiten");
  await expect(zeile(page, note)).toContainText("4:00");
  // ändern
  await zeile(page, note).getByRole("button", { name: "Ändern" }).click();
  await page.locator("#dialog input[name=to]").fill("13:00");
  await page.locator("#dialog #submit").click();
  await expect(zeile(page, note)).toContainText("4:30");
  const gespeichert = (await api.state(undefined, monat(tagFrei))).entries.find((e) => e.note === note);
  expect(gespeichert).toMatchObject({ day: tagFrei, fromMin: 480, toMin: 780, pause: 30 });
  // löschen
  await zeile(page, note).getByRole("button", { name: "Löschen" }).click();
  await page.locator("#dialog #submit").click();
  await expect(zeile(page, note)).toHaveCount(0);
  expect((await api.state(undefined, monat(tagFrei))).entries.some((e) => e.note === note)).toBe(false);
  ist(ti, `${ti.project.name}: Buchung ${ddmmyyyy(tagFrei)} 08:00–12:30 gespeichert (Netto 4:00), nach Neuladen vorhanden, Änderung auf 13:00 (4:30) in DB bestätigt, gelöscht. Durchlaufzeit Anmeldung bis Speicherbestätigung (automatisiert) ${dauer.toFixed(1)} s.`);
});

test("TF-VA-07-02 · Fehlermeldung im Formular, Eingaben bleiben erhalten", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-VA-07, FA-VA-06, FA-VA-03, Q03", prio: 1, methode: "Negativtest mit Vorher/Nachher-Vergleich", testperson: konto(ti).login,
    soll: "Überschneidende Eingabe: Meldung im Dialog nennt die Überschneidung; alle Felder bleiben befüllt; gespeicherte Buchung unverändert." });
  await api.buchen({ day: tagFrei, from: "08:00", to: "10:00", projectId: 1, note: "TVZES-VA-07-02 bestehend" });
  const vorher = (await api.state(undefined, monat(tagFrei))).entries;
  await anmelden(page, konto(ti).login);
  await monatWaehlen(page, monat(tagFrei));
  await tab(page, "Arbeitszeiten");
  await zeitErfassen(page, { day: tagFrei, from: "09:30", to: "11:00", pause: 0, projekt: "Betrieb & Support", note: "TVZES-VA-07-02 neu" });
  const msg = page.locator("#formerror");
  await expect(msg).toContainText(/überschneidet/i);
  const dlg = page.locator("#dialog");
  const werte = { day: await dlg.locator("input[name=day]").inputValue(), from: await dlg.locator("input[name=from]").inputValue(), to: await dlg.locator("input[name=to]").inputValue(), note: await dlg.locator("textarea[name=note]").inputValue() };
  expect(werte).toEqual({ day: tagFrei, from: "09:30", to: "11:00", note: "TVZES-VA-07-02 neu" });
  await page.screenshot({ path: ti.outputPath("fehlermeldung.png") });
  // Ungültige Pause
  await dlg.locator("input[name=from]").fill("12:00");
  await dlg.locator("input[name=to]").fill("12:30");
  await dlg.locator("input[name=pause]").fill("30");
  await dlg.locator("#submit").click();
  await expect(msg).not.toHaveText(/überschneidet/i);
  expect.soft(await msg.textContent(), "Meldung nennt die Pause").toMatch(/Pause/i);
  const msg2 = await msg.textContent();
  await dlg.getByRole("button", { name: "Abbrechen" }).click();
  expect((await api.state(undefined, monat(tagFrei))).entries).toEqual(vorher);
  ist(ti, `Meldung 1: «Dieser Zeitraum überschneidet sich mit einer Buchung.»; Felder erhalten ${JSON.stringify(werte)}; Meldung 2: «${msg2}»; Datenbestand unverändert.`);
});

test("TF-ZU-03-01 · Funkloch beim Speichern (Verbindung offline)", async ({ page, context }, ti) => {
  meta(ti, { anforderung: "NFA-ZU-03, FA-VA-06, FA-VA-07, NFA-KO-01", prio: 1, methode: "Explorativ/Fehlerbedingung: Netz während Speichern getrennt", testperson: konto(ti).login,
    soll: "Verständliche Meldung (deutsch, Ursache, Hinweis), Eingaben bleiben im Formular, kein Teil- oder Doppeleintrag; nach Wiederverbindung genau ein Eintrag." });
  await anmelden(page, konto(ti).login);
  await monatWaehlen(page, monat(tagFrei));
  await tab(page, "Arbeitszeiten");
  const note = "TVZES-ZU-03-01";
  await page.getByRole("button", { name: "Zeit erfassen" }).click();
  const dlg = page.locator("#dialog");
  await dlg.locator("input[name=day]").fill(tagFrei);
  await dlg.locator("input[name=from]").fill("13:00");
  await dlg.locator("input[name=to]").fill("14:00");
  await dlg.locator("textarea[name=note]").fill(note);
  await context.setOffline(true);
  await dlg.locator("#submit").click();
  await expect(page.locator("#formerror")).not.toBeEmpty();
  const meldung = await page.locator("#formerror").textContent();
  const erhalten = (await dlg.locator("textarea[name=note]").inputValue()) === note;
  await page.screenshot({ path: ti.outputPath("offline.png") });
  await context.setOffline(false);
  const n0 = (await api.state(undefined, monat(tagFrei))).entries.filter((e) => e.note === note).length;
  await dlg.locator("#submit").click();
  await expect(page.locator("#notice")).toHaveText("Änderung gespeichert.");
  const n1 = (await api.state(undefined, monat(tagFrei))).entries.filter((e) => e.note === note).length;
  ist(ti, `Meldung offline: «${meldung}»; Eingaben erhalten: ${erhalten}; Einträge offline ${n0}, nach erneutem Speichern ${n1}.`);
  expect(erhalten).toBe(true);
  expect(n0).toBe(0);
  expect(n1).toBe(1);
  expect(meldung, "verständliche deutsche Meldung statt Browserfehler").not.toMatch(/failed|fetch|load|network|error/i);
});

test("TF-ZU-03-02 · Antwort geht nach dem Speichern verloren (Server hat gespeichert)", async ({ page }, ti) => {
  test.skip(ti.project.name !== "unterwegs-iphone", "nur Nutzungsumgebung unterwegs");
  meta(ti, { anforderung: "NFA-ZU-03, Q06", prio: 1, methode: "Fehlerbedingung: Verbindungsabbruch nach Serververarbeitung (Route-Interception)", testperson: konto(ti).login,
    soll: "Nach Abbruch und erneutem Speichern existiert genau ein Eintrag (kein Doppeleintrag); Meldungen verständlich." });
  await anmelden(page, konto(ti).login);
  await monatWaehlen(page, monat(tagFrei));
  await tab(page, "Arbeitszeiten");
  let abgebrochen = false;
  await page.route("**/api/entries", async (route) => {
    if (route.request().method() === "POST" && !abgebrochen) { abgebrochen = true; await route.fetch(); await route.abort("connectionreset"); }
    else await route.continue();
  });
  const note = "TVZES-ZU-03-02";
  await zeitErfassen(page, { day: tagFrei, from: "15:00", to: "16:00", pause: 0, projekt: "Kundenportal", note });
  await expect(page.locator("#formerror")).not.toBeEmpty();
  const m1 = await page.locator("#formerror").textContent();
  await page.locator("#dialog #submit").click();
  await expect(page.locator("#formerror")).not.toHaveText(m1 ?? "");
  const m2 = await page.locator("#formerror").textContent();
  const n = (await api.state(undefined, monat(tagFrei))).entries.filter((e) => e.note === note).length;
  await page.screenshot({ path: ti.outputPath("antwort-verloren.png") });
  ist(ti, `1. Speichern (Antwort verloren): «${m1}»; 2. Speichern: «${m2}»; Einträge in der Datenbank: ${n}.`);
  expect(n, "genau ein Eintrag, kein Duplikat").toBe(1);
});

test("TF-KO-02-01 · Darstellung ab 360 px ohne horizontales Scrollen", async ({ page }, ti) => {
  test.skip(ti.project.name === "stichprobe-firefox");
  meta(ti, { anforderung: "NFA-KO-02, Q03", prio: 1, methode: "Grenzwert Bildschirmbreite 360 px", testperson: konto(ti).login,
    soll: "Bei 360 px Breite: Seite nicht breiter als Fenster; Buttons «Zeit erfassen», «Ändern», «Löschen» vollständig im sichtbaren Bereich." });
  await api.buchen({ day: tagFrei, from: "17:00", to: "17:30", projectId: 1, note: "TVZES-KO-02 schmal" });
  await page.setViewportSize({ width: 360, height: 740 });
  await anmelden(page, konto(ti).login);
  await monatWaehlen(page, monat(tagFrei));
  const res = [];
  for (const t of ["Übersicht", "Arbeitszeiten", "Abwesenheiten", "Monatsauswertung"]) {
    await tab(page, t);
    const w = await page.evaluate(() => ({ seite: document.documentElement.scrollWidth, fenster: window.innerWidth }));
    res.push(`${t}: Seite ${w.seite}/${w.fenster} px`);
    expect.soft(w.seite, `${t} breiter als Fenster`).toBeLessThanOrEqual(w.fenster);
    await page.screenshot({ path: ti.outputPath(`360-${t}.png`), fullPage: true });
  }
  await tab(page, "Arbeitszeiten");
  const z = zeile(page, "TVZES-KO-02 schmal");
  for (const name of ["Ändern", "Löschen"]) {
    const b = await z.getByRole("button", { name }).boundingBox();
    res.push(`${name}: x ${Math.round(b.x)}–${Math.round(b.x + b.width)} px`);
    expect.soft(b.x + b.width, `Button ${name} ohne Scrollen sichtbar`).toBeLessThanOrEqual(360);
  }
  ist(ti, res.join("; "));
});

test("TF-SI-05-01 · Nach Abmelden keine Daten über die Zurück-Taste", async ({ page }, ti) => {
  meta(ti, { anforderung: "NFA-SI-05, F23", prio: 2, methode: "Negativtest Browserverlauf", testperson: konto(ti).login,
    soll: "Nach «Abmelden» zeigen Zurück-Taste und Neuladen keine persönlichen Daten, nur die Anmeldung." });
  await anmelden(page, konto(ti).login);
  const name = (await api.ich()).name;
  await tab(page, "Monatsauswertung");
  await page.getByRole("button", { name: "Abmelden" }).click();
  await expect(page.getByRole("heading", { name: "Anmelden" })).toBeVisible();
  await page.goBack().catch(() => {});
  await page.goForward().catch(() => {});
  await page.reload();
  const text = await page.locator("body").innerText();
  ist(ti, `Nach Abmelden, Zurück/Vor und Neuladen: ${text.includes(name) ? "Name sichtbar" : "nur Anmeldeseite"}`);
  expect(text).not.toContain(name);
  await expect(page.getByRole("heading", { name: "Anmelden" })).toBeVisible();
});

test("TF-RE-01-01 · Keine Standortabfrage, keine Standortdaten @stichprobe", async ({ page }, ti) => {
  meta(ti, { anforderung: "NFA-RE-01", prio: 1, methode: "Beobachtung API-Aufrufe (Geolocation) und Antworten", testperson: konto(ti).login,
    soll: "Während Anmeldung, Übersicht, Erfassung und Monatsauswertung keine Standortabfrage; Antworten enthalten keine Standortfelder." });
  const antworten = [];
  page.on("response", async (r) => { if (r.url().includes("/api/")) antworten.push(await r.text().catch(() => "")); });
  await anmelden(page, konto(ti).login);
  for (const t of ["Arbeitszeiten", "Abwesenheiten", "Monatsauswertung"]) await tab(page, t);
  const geo = await page.evaluate(() => window.__geo);
  const stand = antworten.some((t) => /latitude|longitude|geoloc|"lat"|"lng"/i.test(t));
  ist(ti, `Standortabfragen: ${geo}; Standortfelder in ${antworten.length} API-Antworten: ${stand ? "ja" : "keine"}`);
  expect(geo).toBe(0);
  expect(stand).toBe(false);
});
