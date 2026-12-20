// Funktionsumfang laut eigenem Pflichtenheft, geprüft in der Oberfläche (Referenzumgebung Büro / Edge).
// Diese Tests verändern keine Daten: Dialoge werden geöffnet, geprüft und mit «Abbrechen» geschlossen.
import fs from "node:fs";
import { test } from "@playwright/test";
import { Sitzung, expect, meta, ist, PERSONEN, ENV, login } from "../../lib/tempus.js";

test.beforeEach(({}, ti) => test.skip(ti.project.name !== "buero-edge", "Funktionsumfang nur in der Referenzumgebung Büro"));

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
const geraet = PERSONEN.geraete["buero-edge"].login;
const MONAT = "2026-11";
async function monatWaehlen(page, m) { const f = page.locator("#month"); await f.fill(m); await f.dispatchEvent("change"); }

test("TF-AB-01-02 · Abwesenheit halbtags erfassen", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-AB-01", prio: 1, methode: "Funktionsprüfung Oberfläche", testperson: geraet,
    soll: "Im Antrag kann ein halber Tag (Vormittag/Nachmittag oder 50 %) gewählt werden." });
  await anmelden(page, geraet);
  await tab(page, "Abwesenheiten");
  await page.getByRole("button", { name: "Abwesenheit beantragen" }).click();
  const felder = await page.locator("#fields").innerText();
  const optionen = await page.locator("#fields select[name=kind] option").allTextContents();
  await page.screenshot({ path: ti.outputPath("antrag.png") });
  await page.locator("#dialog").getByRole("button", { name: "Abbrechen" }).click();
  ist(ti, `Antragsfelder: ${felder.replace(/\s+/g, " ").trim()} · Arten: ${optionen.join(", ")} · Halbtagsoption: ${/halb|vormittag|nachmittag/i.test(felder) ? "vorhanden" : "keine"}`);
  expect(felder).toMatch(/halb|vormittag|nachmittag/i);
});

test("TF-AB-06-01 · Ferienguthaben (Anspruch, bezogen, Rest) sichtbar", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-AB-06", prio: 2, methode: "Funktionsprüfung Oberfläche", testperson: geraet,
    soll: "Abwesenheiten oder Übersicht zeigen Ferienanspruch, bezogene Tage und Restguthaben des laufenden Jahres." });
  await anmelden(page, geraet);
  const texte = [];
  for (const t of ["Übersicht", "Abwesenheiten", "Monatsauswertung"]) { await tab(page, t); texte.push(await page.locator("#view").innerText()); }
  const treffer = texte.join(" ").match(/(ferienguthaben|ferienanspruch|restguthaben|resttage)/gi) ?? [];
  ist(ti, `Begriffe zu Ferienguthaben in Übersicht/Abwesenheiten/Monatsauswertung: ${treffer.length ? treffer.join(", ") : "keine"}`);
  expect(treffer.length).toBeGreaterThan(0);
});

test("TF-ZE-07-01 · Wochenübersicht mit Tagestotal, Tagessoll, Differenz", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-ZE-07", prio: 2, methode: "Funktionsprüfung Oberfläche", testperson: login("TP-01"),
    soll: "Eine Wochenansicht (KW) zeigt je Tag Total, Soll und Differenz." });
  await anmelden(page, login("TP-01"));
  await monatWaehlen(page, MONAT);
  const gefunden = [];
  for (const t of ["Übersicht", "Arbeitszeiten", "Monatsauswertung"]) {
    await tab(page, t);
    const h = await page.locator("#view h2").allTextContents();
    gefunden.push(`${t}: ${h.join(" / ")}`);
  }
  const woche = gefunden.some((x) => /woche|KW/i.test(x));
  ist(ti, `Ansichten: ${gefunden.join("; ")}. Tageswerte (Soll/Arbeit/Differenz) gibt es nur als Monatsliste «Tagesauswertung»; Wochenansicht: ${woche ? "ja" : "keine"}.`);
  expect(woche).toBe(true);
});

test("TF-AR-10-01 · HR-Export der Monatswerte entspricht der Anzeige", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-AR-10, Q04", prio: 2, methode: "Vergleich Export ↔ API/Anzeige", testperson: login("TP-10"),
    soll: "CSV enthält alle Personen der Stundenauswertung (50 + Testkonten), Werte identisch mit der Stundenauswertung; Personen eindeutig identifizierbar." });
  const hr = await Sitzung.an(login("TP-10"));
  const apiRows = (await hr.get(`/api/hr/hours?month=${MONAT}`)).json;
  await hr.schliessen();
  await anmelden(page, login("TP-10"));
  await monatWaehlen(page, MONAT);
  await tab(page, "Personalbüro");
  const [dl] = await Promise.all([page.waitForEvent("download"), page.getByRole("button", { name: "Stundenliste als CSV" }).click()]);
  const datei = ti.outputPath(dl.suggestedFilename());
  await dl.saveAs(datei);
  const roh = fs.readFileSync(datei, "utf8");
  const zeilen = roh.replace(/^\ufeff/, "").split("\r\n").map((z) => z.split(";").map((c) => c.replace(/^"|"$/g, "").replace(/""/g, '"')));
  const [kopf, ...daten] = zeilen;
  const rows = Array.isArray(apiRows) ? apiRows : apiRows.rows ?? apiRows.people ?? [];
  let abweichungen = 0;
  daten.forEach((z, i) => {
    const r = rows[i];
    const soll = [MONAT, r?.name, r?.sum?.actual, r?.sum?.target, r?.sum?.credit, r?.unpaid, r?.sum?.delta, r?.sum?.balance, r?.closed ? "Abgeschlossen" : "Offen"].map(String);
    if (JSON.stringify(z) !== JSON.stringify(soll)) abweichungen++;
  });
  const namen = daten.map((z) => z[1]);
  const doppelt = [...new Set(namen.filter((n, i) => namen.indexOf(n) !== i))];
  await ti.attach("HR-Export", { path: datei });
  ist(ti, `Datei ${dl.suggestedFilename()}: BOM ${roh.startsWith("\ufeff") ? "ja" : "nein"}, Trennzeichen ;, Kopf «${kopf.join(" | ")}», ${daten.length} Personen, Abweichungen zur API ${abweichungen}. Doppelte Namen ohne Unterscheidungsmerkmal (kein Login/Personalnummer): ${doppelt.join(", ") || "keine"}.`);
  expect(daten.length, "alle Personen der Stundenauswertung").toBe(rows.length);
  expect(abweichungen).toBe(0);
  expect.soft(doppelt, "Personen im Export eindeutig identifizierbar").toEqual([]);
});

test("TF-AR-10-02 · Personenauswahl unterscheidet gleichnamige Personen", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-AR-10, FA-BR-07, Q04", prio: 2, methode: "Explorativ: gleichnamige Konten", testperson: login("TP-10"),
    soll: "In der Personenauswahl des Personalbüros sind gleichnamige Personen unterscheidbar (z. B. Login oder Personalnummer)." });
  await anmelden(page, login("TP-10"));
  const opts = await page.locator("#person option").allTextContents();
  const doppelt = [...new Set(opts.filter((n, i) => opts.indexOf(n) !== i))];
  ist(ti, `${opts.length} Einträge in der Auswahl «Person»; mehrfach mit identischem Text: ${doppelt.join(", ") || "keine"}`);
  expect(doppelt).toEqual([]);
});

test("TF-PA-04-01 · Export der Projektauswertung (CSV/Excel)", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-PA-04", prio: 2, methode: "Funktionsprüfung Oberfläche", testperson: login("TP-08"),
    soll: "Die Ansicht «Projektstunden» bietet einen Export als CSV oder Excel." });
  await anmelden(page, login("TP-08"));
  await monatWaehlen(page, MONAT);
  await tab(page, "Projektstunden");
  const knoepfe = await page.locator("main .actions button, #view button").allTextContents();
  await page.screenshot({ path: ti.outputPath("projektstunden.png"), fullPage: true });
  ist(ti, `Schaltflächen in «Projektstunden»: ${knoepfe.join(", ") || "keine"}`);
  expect(knoepfe.some((k) => /csv|excel|export/i.test(k))).toBe(true);
});

test("TF-BR-07-02 · Personaldaten: Austritt und Ferienanspruch erfassbar", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-BR-07, FA-AR-05", prio: 2, methode: "Funktionsprüfung Oberfläche (Dialog «Konto anlegen»)", testperson: login("TP-11"),
    soll: "Neben Eintritt und Pensum sind Austrittsdatum und Ferienanspruch erfassbar." });
  await anmelden(page, login("TP-11"));
  await tab(page, "Verwaltung");
  await page.getByRole("button", { name: "Konto anlegen" }).click();
  const felder = (await page.locator("#fields label").allTextContents()).map((t) => t.split("\n")[0].trim());
  await page.locator("#dialog").getByRole("button", { name: "Abbrechen" }).click();
  ist(ti, `Felder «Konto anlegen»: ${felder.join(" | ")}`);
  expect.soft(felder.join(" "), "Austritt").toMatch(/austritt/i);
  expect.soft(felder.join(" "), "Ferienanspruch").toMatch(/ferien/i);
});

test("TF-BR-08-01 · Konto deaktivieren", async ({ page }, ti) => {
  meta(ti, { anforderung: "FA-BR-08", prio: 2, methode: "Funktionsprüfung Oberfläche", testperson: login("TP-11"),
    soll: "Die Verwaltung bietet eine Funktion, ein Konto zu deaktivieren/sperren; Daten bleiben erhalten." });
  await anmelden(page, login("TP-11"));
  await tab(page, "Verwaltung");
  const knoepfe = await page.locator("#view button").allTextContents();
  ist(ti, `Schaltflächen in «Verwaltung»: ${[...new Set(knoepfe)].join(", ")}`);
  expect(knoepfe.some((k) => /deaktiv|sperr|austritt/i.test(k))).toBe(true);
});

test("TF-WA-01-01 · Softwareversion in der Anwendung ablesbar", async ({ page }, ti) => {
  meta(ti, { anforderung: "NFA-WA-01", prio: 2, methode: "Sichtprüfung Anmeldeseite und Anwendung", testperson: geraet,
    soll: "Versionsnummer und Build-Datum sind sichtbar (Fusszeile oder «Info») und stimmen mit 1.1.0 überein." });
  await page.goto("/");
  const vorher = await page.locator("body").innerText();
  await anmelden(page, geraet);
  const nachher = await page.locator("body").innerText();
  const v = (vorher + nachher).match(/(version|v)\s*\d+\.\d+(\.\d+)?/i);
  ist(ti, `Versionsangabe auf Anmeldeseite/Anwendung: ${v ? v[0] : "keine"}`);
  expect(v).not.toBeNull();
});
