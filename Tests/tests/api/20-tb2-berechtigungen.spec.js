// TB-2 Rollen, Berechtigungen und Datenschutz (Testkonzept 3.1, Risiko RK-2, Testziel TZ-2)
// Testbasis: PH TV-ZES 6.1.6 (FA-BR), 6.2.5 (NFA-SI), Anhang B Berechtigungsmatrix (12 Funktionen × 5 Rollen).
// Jede Matrixzelle wird positiv bzw. negativ geprüft. Schreibende Proben verwenden, wo möglich, eine Anfrage,
// die nach der Berechtigungsprüfung an einer fachlichen Regel scheitert: So zeigt HTTP 400 «erlaubt», HTTP 403 «verweigert»,
// ohne dass Daten verändert werden.
import { test } from "@playwright/test";
import { Sitzung, ENV, expect, meta, ist, login, anonym, freierTag, monat, PERSONEN } from "../../lib/tempus.js";
import { ALT_PASSWORT } from "../../tools/aufraeumen.js";

const ROLLEN = { "R-MA": "TP-01", "R-PL": "TP-06", "R-EL": "TP-08", "R-PB": "TP-09", "R-AD": "TP-11" };
const S = {}; // Sitzungen je Rolle
let leute, luca, lucaEintrag;
const id = (tp) => leute.find((p) => p.login === login(tp))?.id;

test.beforeAll(async () => {
  for (const [r, tp] of Object.entries(ROLLEN)) S[r] = await Sitzung.an(tp);
  leute = (await S["R-PB"].state()).people;
  luca = id("TP-19");
  lucaEintrag = (await S["R-PB"].state(luca, "2026-11")).entries[0];
});
test.afterAll(async () => { for (const s of Object.values(S)) await s.schliessen(); });

const erlaubt = (r) => r.status === 200 || r.status === 204;
const autorisiert400 = (r) => (r.status === 400 ? true : r.status === 403 ? false : erlaubt(r));
const hhmm = (m) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;

// Probe je Funktion: liefert { zugriff: true|false, beleg }
const FUNKTIONEN = [
  { nr: 1, name: "Eigene Arbeitszeiten und Abwesenheiten erfassen, ändern, löschen (offener Monat)", soll: { "R-MA": true, "R-PL": true, "R-EL": true, "R-PB": true, "R-AD": true },
    hinweis: "Basisrolle R-MA gilt für alle", probe: async (s) => {
      const d = await freierTag(s);
      const a = await s.buchen({ day: d, from: "07:00", to: "07:30", projectId: 1, note: "TVZES-BR-02" });
      const e = (await s.state(undefined, monat(d))).entries.find((x) => x.note === "TVZES-BR-02");
      const b = e ? await s.put(`/api/entries/${e.id}`, { day: d, from: "07:00", to: "07:45", pause: 0, projectId: 2, note: "TVZES-BR-02" }) : { status: 0 };
      const c = e ? await s.del(`/api/entries/${e.id}`) : { status: 0 };
      return { zugriff: erlaubt(a) && erlaubt(b) && erlaubt(c), beleg: `POST ${a.status}, PUT ${b.status}, DELETE ${c.status}` };
    } },
  { nr: 2, name: "Eigene Monatsabrechnung, Saldo und Personaldaten einsehen", soll: { "R-MA": true, "R-PL": true, "R-EL": true, "R-PB": true, "R-AD": true },
    hinweis: "Basisrolle", probe: async (s) => { const r = await s.get("/api/state?month=2026-11"); return { zugriff: erlaubt(r) && "balance" in r.json.summary, beleg: `GET state ${r.status}` }; } },
  { nr: 3, name: "Arbeitszeiten anderer Personen einsehen", soll: { "R-MA": false, "R-PL": "eigene Projekte", "R-EL": true, "R-PB": true, "R-AD": false },
    probe: async (s, rolle) => {
      if (rolle === "R-PL" || rolle === "R-EL") {
        const r = await s.get("/api/project-report?month=2026-11");
        const pers = erlaubt(r) ? r.json.projekte.flatMap((p) => p.beteiligte).length : 0;
        return { zugriff: erlaubt(r) && pers > 0, beleg: `Projektbericht ${r.status}, ${pers} Personenzeilen (Stunden je Person und Projekt)` };
      }
      const r = await s.get(`/api/state?person=${luca}&month=2026-11`);
      return { zugriff: erlaubt(r), beleg: `GET state?person=${luca} ${r.status}${erlaubt(r) ? `, ${r.json.entries.length} Buchungen sichtbar` : ""}` };
    } },
  { nr: 4, name: "Arbeitszeiten anderer Personen ändern, nachträglich korrigieren", soll: { "R-MA": false, "R-PL": false, "R-EL": false, "R-PB": true, "R-AD": false },
    probe: async (s) => {
      const e = lucaEintrag;
      const r = await s.put(`/api/entries/${e.id}`, { day: e.day, from: hhmm(e.fromMin), to: hhmm(e.toMin), pause: e.pause, projectId: e.projectId, note: e.note });
      return { zugriff: erlaubt(r), beleg: `PUT entries/${e.id} (Buchung TP-19) ${r.status} «${r.json?.error ?? ""}»` };
    } },
  { nr: 5, name: "Projektauswertung", soll: { "R-MA": false, "R-PL": "eigene Projekte", "R-EL": true, "R-PB": false, "R-AD": false },
    probe: async (s) => { const r = await s.get("/api/project-report?month=2026-11"); return { zugriff: erlaubt(r), beleg: `GET project-report ${r.status}${erlaubt(r) ? ": " + r.json.projekte.map((p) => p.name).join(", ") : ""}` }; } },
  { nr: 6, name: "Monatsabrechnung und Saldo anderer Personen", soll: { "R-MA": false, "R-PL": false, "R-EL": false, "R-PB": true, "R-AD": false },
    probe: async (s) => { const r = await s.get("/api/hr/hours?month=2026-11"); const r2 = await s.get(`/api/state?person=${luca}&month=2026-11`); return { zugriff: erlaubt(r) || erlaubt(r2), beleg: `GET hr/hours ${r.status}, GET state?person ${r2.status}` }; } },
  { nr: 7, name: "Abwesenheiten anderer Personen", soll: { "R-MA": false, "R-PL": "nur «abwesend»", "R-EL": false, "R-PB": true, "R-AD": false },
    probe: async (s, rolle) => {
      const r = await s.get(`/api/state?person=${luca}`);
      const r2 = await s.put(`/api/absences/999999`, { status: "Bewilligt" });
      if (rolle === "R-PL") {
        const rep = await s.get("/api/project-report?month=2026-12");
        const txt = JSON.stringify(rep.json ?? {});
        return { zugriff: erlaubt(r) || /abwesen/i.test(txt), beleg: `GET state?person ${r.status}; Projektbericht ohne Abwesenheitsangaben` };
      }
      return { zugriff: erlaubt(r), beleg: `GET state?person ${r.status} (Abwesenheiten), PUT absences ${r2.status}` };
    } },
  { nr: 8, name: "Abwesenheitsgrund Krankheit/Unfall anderer Personen", soll: { "R-MA": false, "R-PL": false, "R-EL": false, "R-PB": true, "R-AD": false },
    probe: async (s) => { const r = await s.get(`/api/state?person=${luca}`); return { zugriff: erlaubt(r) && Array.isArray(r.json.absences), beleg: `GET state?person (absences mit kind) ${r.status}` }; } },
  { nr: 9, name: "Personaldaten (Pensum, Ein-/Austritt, Ferienanspruch) bearbeiten", soll: { "R-MA": false, "R-PL": false, "R-EL": false, "R-PB": true, "R-AD": false },
    probe: async (s) => { const r = await s.post(`/api/people/${luca}/plan`, { since: "2026-12-31", minutes: [1, 2, 3] }); return { zugriff: autorisiert400(r), beleg: `POST people/${luca}/plan (ungültige Woche) ${r.status} «${r.json?.error ?? ""}»` }; } },
  { nr: 10, name: "Monatsabschluss durchführen", soll: { "R-MA": false, "R-PL": false, "R-EL": false, "R-PB": true, "R-AD": false },
    probe: async (s) => { const r = await s.post(`/api/people/${luca}/close`, { month: "2099-12", closed: true }); return { zugriff: autorisiert400(r), beleg: `POST people/${luca}/close (Zukunftsmonat) ${r.status} «${r.json?.error ?? ""}»` }; } },
  { nr: 11, name: "Benutzerkonten und Rollen verwalten", soll: { "R-MA": false, "R-PL": false, "R-EL": false, "R-PB": false, "R-AD": true },
    probe: async (s) => { const r = await s.post("/api/people", { name: "x", login: "UNGÜLTIG LOGIN", password: "kurz", role: "Mitarbeit", start: "2026-12-01", opening: 0, minutes: [0, 0, 0, 0, 0, 0, 0] }); return { zugriff: autorisiert400(r), beleg: `POST people (ungültig) ${r.status} «${r.json?.error ?? ""}»` }; } },
  { nr: 12, name: "Projekte und Projektzuweisungen verwalten", soll: { "R-MA": false, "R-PL": false, "R-EL": false, "R-PB": false, "R-AD": true },
    probe: async (s) => { const r = await s.put("/api/projects/999999/lead", { personId: null }); return { zugriff: autorisiert400(r), beleg: `PUT projects/999999/lead ${r.status} «${r.json?.error ?? ""}»` }; } },
];

for (const f of FUNKTIONEN) {
  for (const [rolle, tp] of Object.entries(ROLLEN)) {
    const soll = f.soll[rolle];
    const sollText = soll === true ? "erlaubt" : soll === false ? "verweigert" : `erlaubt (${soll})`;
    test(`TF-BR-02-${String(f.nr).padStart(2, "0")}-${rolle} · Matrix F${f.nr} «${f.name}» für ${rolle}`, async ({}, ti) => {
      meta(ti, { anforderung: `FA-BR-02${f.nr === 9 ? ", FA-BR-07" : f.nr === 8 ? ", FA-BR-05" : (f.nr === 3 || f.nr === 6) && rolle === "R-MA" ? ", FA-BR-03" : (f.nr === 3 || f.nr === 6) && rolle === "R-PL" ? ", FA-BR-04" : ""}`, prio: 1, methode: "Berechtigungstest, Entscheidungstabelle (PH Anhang B)", testperson: `${tp} (${login(tp)})`, soll: `PH Anhang B: ${sollText}` });
      const { zugriff, beleg } = await f.probe(S[rolle], rolle);
      ist(ti, `${zugriff ? "Zugriff möglich" : "Zugriff verweigert"} · ${beleg}`);
      expect(zugriff, `${rolle} F${f.nr}: Soll ${sollText}`).toBe(soll !== false);
    });
  }
}

// ---------------------------------------------------------------- weitere Berechtigungsfälle
test("TF-BR-01-01 · Ohne Anmeldung kein Zugriff", async ({}, ti) => {
  meta(ti, { anforderung: "FA-BR-01, Q02", prio: 1, methode: "Negativtest je Endpunkt", testperson: "keine Anmeldung", soll: "Jede API-Adresse antwortet ohne Sitzung mit 401, keine Daten." });
  const ctx = await anonym();
  const ziele = [["GET", "/api/state"], ["GET", "/api/state?person=2&month=2026-11"], ["GET", "/api/hr/hours?month=2026-11"], ["GET", "/api/project-report?month=2026-11"], ["GET", "/api/hr/slip/2?month=2026-11"],
    ["POST", "/api/entries"], ["DELETE", "/api/entries/1"], ["POST", "/api/absences"], ["POST", "/api/people"], ["POST", "/api/projects"], ["POST", "/api/people/2/close"], ["POST", "/api/timer/start"]];
  const res = [];
  for (const [m, u] of ziele) {
    const r = await ctx.fetch(u, { method: m, data: m === "GET" || m === "DELETE" ? undefined : {} });
    res.push(`${m} ${u} ${r.status()}`);
    expect.soft(r.status(), `${m} ${u}`).toBe(401);
  }
  await ctx.dispose();
  ist(ti, res.join("; "));
});

test("TF-BR-03-02 · Mitarbeitende: fremde Daten über manipulierte URL/ID", async ({}, ti) => {
  meta(ti, { anforderung: "FA-BR-03", prio: 1, methode: "Negativtest, URL-Manipulation (TK-Beispiel TF-BR-03-02)", testperson: "TP-01 gegen Daten von TP-19",
    soll: "Fremde Daten weder lesbar noch änderbar (403 oder Meldung), Datenbestand von TP-19 unverändert." });
  const nora = S["R-MA"];
  const vorher = await S["R-PB"].state(luca, "2026-11");
  const e = lucaEintrag;
  const versuche = [
    ["Journal TP-19 lesen", await nora.get(`/api/state?person=${luca}&month=2026-11`)],
    ["Buchung TP-19 ändern", await nora.put(`/api/entries/${e.id}`, { day: e.day, from: "00:00", to: "23:00", pause: 0, projectId: 1, note: "manipuliert" })],
    ["Buchung TP-19 löschen", await nora.del(`/api/entries/${e.id}`)],
    ["Lohnblatt TP-19 lesen", await nora.get(`/api/hr/slip/${luca}?month=2026-11`)],
    ["Monat TP-19 abschliessen", await nora.post(`/api/people/${luca}/close`, { month: "2026-10", closed: true })],
  ];
  for (const [txt, r] of versuche) expect.soft([400, 403], `${txt}: ${r.status}`).toContain(r.status);
  const nachher = await S["R-PB"].state(luca, "2026-11");
  expect(nachher.entries).toEqual(vorher.entries);
  ist(ti, versuche.map(([t, r]) => `${t}: ${r.status}${r.json?.error ? " «" + r.json.error + "»" : ""}`).join("; ") + "; Daten TP-19 unverändert.");
});

test("TF-BR-04-01 · Projektleitung sieht nur zugewiesene Projekte, Summen stimmen", async ({}, ti) => {
  meta(ti, { anforderung: "FA-BR-04, FA-PA-01, F15", prio: 1, methode: "Positiv/Negativ, Referenzrechnung aus Einzelbuchungen", testperson: "TP-06, TP-07, TP-07b",
    soll: "samira: nur Kundenportal; mara: nur Betrieb & Support; rafael: nur Interne Weiterbildung; Minuten je Person = Summe ihrer Buchungen (Nov 2026); keine Personaldaten im Bericht." });
  // Referenz: Summe der Einzelbuchungen je Projekt und Person aus HR-Sicht
  const ref = new Map();
  for (const p of leute) for (const e of (await S["R-PB"].state(p.id, "2026-11")).entries) {
    const k = `${e.projectId}/${p.id}`; ref.set(k, (ref.get(k) ?? 0) + e.toMin - e.fromMin - e.pause);
  }
  const res = [];
  for (const [tp, erwartet] of [["TP-06", ["Kundenportal"]], ["TP-07", ["Betrieb & Support"]], ["TP-07b", ["Interne Weiterbildung"]]]) {
    const s = await Sitzung.an(tp);
    const rep = (await s.get("/api/project-report?month=2026-11")).json;
    expect.soft(rep.projekte.map((p) => p.name).sort(), `${tp} sichtbare Projekte`).toEqual(erwartet);
    let abw = 0;
    for (const pr of rep.projekte) {
      for (const b of pr.beteiligte) if (ref.get(`${pr.id}/${b.id}`) !== b.minuten) abw++;
      expect.soft(pr.minuten).toBe(pr.beteiligte.reduce((a, b) => a + b.minuten, 0));
    }
    expect.soft(abw, `${tp} Abweichungen je Person`).toBe(0);
    expect.soft(JSON.stringify(rep)).not.toMatch(/balance|saldo|pensum|krank|ferien|absen/i);
    expect.soft(rep.gesamt).toBe(rep.projekte.reduce((a, p) => a + p.minuten, 0));
    res.push(`${login(tp)}: ${rep.projekte.map((p) => `${p.name} ${p.minuten} min/${p.beteiligte.length} Pers.`).join(", ") || "keine"}; Abweichungen ${abw}`);
    // manipulierte Zugriffe
    const r1 = await s.get(`/api/state?person=${luca}`), r2 = await s.get("/api/hr/hours?month=2026-11");
    expect.soft(r1.status).toBe(403); expect.soft(r2.status).toBe(403);
    await s.schliessen();
  }
  ist(ti, res.join(" | "));
});

test("TF-PA-02-01 · Entwicklungsleitung: Gesamtübersicht = Summe aller Buchungen", async ({}, ti) => {
  meta(ti, { anforderung: "FA-PA-02, FA-PA-01, F15", prio: 1, methode: "Referenzrechnung", testperson: "TP-08",
    soll: "Alle Projekte sichtbar (auch ohne Buchungen); Gesamttotal = Summe Projektsummen = Summe aller Buchungen im Monat (Okt, Nov, Dez)." });
  const res = [];
  for (const m of ["2026-10", "2026-11", "2026-12"]) {
    let alle = 0;
    for (const p of leute) alle += (await S["R-PB"].state(p.id, m)).entries.reduce((a, e) => a + e.toMin - e.fromMin - e.pause, 0);
    const rep = (await S["R-EL"].get(`/api/project-report?month=${m}`)).json;
    const projekte = (await S["R-AD"].state()).projects.length;
    expect.soft(rep.projekte.length, `${m} Anzahl Projekte`).toBe(projekte);
    expect.soft(rep.gesamt, `${m} Gesamttotal`).toBe(alle);
    expect.soft(rep.gesamt).toBe(rep.projekte.reduce((a, p) => a + p.minuten, 0));
    res.push(`${m}: ${rep.projekte.length} Projekte, Gesamt ${rep.gesamt} min, Referenz ${alle} min`);
  }
  ist(ti, res.join("; "));
});

test("TF-BR-05-01 · Gesundheitsdaten: Krankheit nur für Person und Personalbüro sichtbar", async ({}, ti) => {
  meta(ti, { anforderung: "FA-BR-05", prio: 1, methode: "Negativtest je Rolle", testperson: "TP-02 beantragt Krankheit; TP-01, TP-06, TP-08 versuchen zu lesen",
    soll: "PL und EL sehen keine Krankheit (höchstens «abwesend»), MA keine fremden Daten; HR sieht «Krankheit»." });
  const olivia = await Sitzung.an("TP-02");
  const oid = id("TP-02");
  await olivia.post("/api/absences", { von: "2027-02-01", bis: "2027-02-02", kind: "Krankheit", note: "TVZES-BR-05" });
  const res = [];
  try {
    for (const r of ["R-MA", "R-PL", "R-EL"]) {
      const a = await S[r].get(`/api/state?person=${oid}`);
      const b = r === "R-MA" ? { status: 403, text: "" } : await S[r].get("/api/project-report?month=2027-02");
      const sichtbar = (erlaubt(a) && /Krankheit/.test(a.text)) || /Krankheit/.test(b.text);
      res.push(`${r}: ${sichtbar ? "sichtbar" : "nicht sichtbar"} (state ${a.status})`);
      expect.soft(sichtbar, r).toBe(false);
    }
    const h = await S["R-PB"].state(oid);
    expect.soft(h.absences.some((x) => x.kind === "Krankheit" && x.note === "TVZES-BR-05"), "HR sieht Grund").toBe(true);
    res.push("R-PB: sichtbar");
  } finally {
    for (const a of (await olivia.state()).absences.filter((x) => x.note === "TVZES-BR-05" && x.status === "Beantragt")) await olivia.put(`/api/absences/${a.id}`, { status: "Zurückgezogen" });
    await olivia.schliessen();
  }
  ist(ti, res.join("; "));
});

test("TF-BR-06-01 · Administration: Projekt anlegen und Projektleitung wechseln (sofort wirksam)", async ({}, ti) => {
  meta(ti, { anforderung: "FA-BR-06, F16", prio: 1, methode: "Zustandstest", testperson: "TP-11, TP-07, TP-07b, TP-01",
    soll: "Projekt P4 (eindeutiger Name) angelegt, sofort für alle buchbar und in der Gesamtübersicht (0 min); Duplikat abgelehnt; Leitungswechsel P3 rafael → mara sofort sichtbar, danach zurück." });
  const ad = S["R-AD"];
  const name = PERSONEN.projekte.P4.name;
  let r = await ad.post("/api/projects", { name });
  const dup = await ad.post("/api/projects", { name: name.toUpperCase() });
  expect.soft([204, 400]).toContain(r.status);
  expect.soft(dup.status, "Duplikat (Gross/Klein) abgelehnt").toBe(400);
  const p4 = (await ad.state()).projects.find((p) => p.name === name);
  expect(p4).toBeTruthy();
  expect.soft((await S["R-MA"].state()).projects.some((p) => p.id === p4.id), "für MA buchbar").toBe(true);
  const rep = (await S["R-EL"].get(`/api/project-report?month=${monat((await ad.state()).today)}`)).json;
  expect.soft(rep.projekte.some((p) => p.id === p4.id), "in Gesamtübersicht").toBe(true);
  // Leitungswechsel
  const p3 = (await ad.state()).projects.find((p) => p.name === "Interne Weiterbildung");
  const mara = await Sitzung.an("TP-07"), rafael = await Sitzung.an("TP-07b");
  const sieht = async (s) => (await s.get("/api/project-report?month=2026-11")).json.projekte.some((p) => p.id === p3.id);
  const vorher = [await sieht(mara), await sieht(rafael)];
  try {
    expect((await ad.put(`/api/projects/${p3.id}/lead`, { personId: id("TP-07") })).status).toBe(204);
    const nachher = [await sieht(mara), await sieht(rafael)];
    expect.soft(nachher).toEqual([true, false]);
    const falsch = await ad.put(`/api/projects/${p3.id}/lead`, { personId: id("TP-01") });
    expect.soft(falsch.status, "Mitarbeit kann nicht Projektleitung werden").toBe(400);
    ist(ti, `P4 anlegen ${r.status}, Duplikat ${dup.status} «${dup.json?.error}»; P4 für MA buchbar und in Gesamtübersicht; Sichtbarkeit P3 vorher mara/rafael ${vorher}, nach Wechsel ${nachher}; Nicht-PL zuweisen ${falsch.status}.`);
  } finally {
    await ad.put(`/api/projects/${p3.id}/lead`, { personId: id("TP-07b") });
    await mara.schliessen(); await rafael.schliessen();
  }
});

test("TF-BR-06-03 · Konto anlegen: ungültige Eingaben werden abgewiesen", async ({}, ti) => {
  meta(ti, { anforderung: "FA-BR-06, F22, FA-VA-06", prio: 1, methode: "Grenzwertanalyse, Negativtest", testperson: "TP-11",
    soll: "Abgelehnt mit verständlicher Meldung: Login mit Grossbuchstaben/Leerzeichen, doppelter Login, Passwort 9 Zeichen, Anfangssaldo 600 001, Wochenplan 2 401 min, Rolle unbekannt; kein Konto entsteht." });
  const ad = S["R-AD"];
  const anzahl = (await ad.state()).people.length;
  const gut = { name: "TV-ZES Ungültig", login: "tvzes.ungueltig", password: "Abcdefghij1", role: "Mitarbeit", start: "2026-12-01", opening: 0, minutes: [480, 480, 480, 480, 480, 0, 0] };
  const faelle = [
    ["Login mit Leerzeichen", { login: "nora keller" }], ["Login mit Umlaut", { login: "jürg" }], ["doppelter Login", { login: "nora.keller" }],
    ["Passwort 9 Zeichen", { password: "123456789" }], ["Anfangssaldo 600001", { opening: 600001 }], ["Anfangssaldo −600001", { opening: -600001 }],
    ["Wochenplan 2401 min", { minutes: [481, 480, 480, 480, 480, 0, 0] }], ["Tageswert 1441", { minutes: [1441, 0, 0, 0, 0, 0, 0] }], ["Rolle unbekannt", { role: "Chef" }], ["Name leer", { name: "  " }],
  ];
  const res = [];
  for (const [t, d] of faelle) {
    const r = await ad.post("/api/people", { ...gut, ...d });
    res.push(`${t}: ${r.status} «${r.json?.error ?? ""}»`);
    expect.soft(r.status, t).toBe(400);
  }
  expect((await ad.state()).people.length, "kein Konto angelegt").toBe(anzahl);
  ist(ti, res.join(" | "));
});

// ---------------------------------------------------------------- Sicherheit (NFA-SI, Q01, Q02, F23)
test("TF-SI-01-01 · HTTPS: Aufruf über HTTP wird umgeleitet", async ({}, ti) => {
  meta(ti, { anforderung: "NFA-SI-01, Q05", prio: 1, methode: "Negativtest Protokoll", testperson: "keine", soll: "http:// leitet auf https:// um oder ist nicht erreichbar; https liefert gültiges Zertifikat." });
  const ctx = await anonym({});
  // HTTP-Anfrage bewusst ohne Zugangsdaten, damit nichts unverschlüsselt übertragen wird
  const { request } = await import("@playwright/test");
  const plain = await request.newContext();
  let beleg;
  try {
    const r = await plain.get(ENV.url.replace("https://", "http://") + "/", { maxRedirects: 0, timeout: 15000 });
    beleg = `HTTP ${r.status()} Location ${r.headers()["location"] ?? "-"}`;
    expect([301, 302, 307, 308]).toContain(r.status());
    expect(r.headers()["location"]).toMatch(/^https:/);
  } catch (e) {
    beleg = beleg ?? `HTTP nicht erreichbar (${e.message.split("\n")[0]})`;
    if (!/nicht erreichbar/.test(beleg)) throw e;
  }
  const s = await ctx.get("/"); // TLS-Prüfung durch ignoreHTTPSErrors=false
  expect(s.status()).toBe(200);
  ist(ti, `${beleg}; HTTPS mit gültigem Zertifikat: ${s.status()}`);
  await ctx.dispose(); await plain.dispose();
});

test("TF-SI-02-01 · Sitzung endet nach 30 Minuten Inaktivität", async ({}, ti) => {
  meta(ti, { anforderung: "NFA-SI-02, Q01", prio: 2, methode: "Analyse Sitzungscookie (Grenzwert 30 min)", testperson: "TP-01", soll: "Sitzung läuft nach 30 min Inaktivität ab (Cookie/Server ≤ 1800 s)." });
  const s = await Sitzung.an("TP-01");
  const c = s.loginAntwort.headers()["set-cookie"] ?? "";
  const maxAge = Number(c.match(/max-age=(\d+)/i)?.[1]);
  ist(ti, `Set-Cookie max-age=${maxAge} s (${maxAge / 3600} h), Ablauf absolut nach 12 h, kein Inaktivitäts-Timeout (Tempus Q01: 12 h).`);
  await s.schliessen();
  expect(maxAge).toBeLessThanOrEqual(1800);
});

test("TF-SI-03-01 · Konto nach 5 Fehlversuchen vorübergehend gesperrt", async ({}, ti) => {
  meta(ti, { anforderung: "NFA-SI-03", prio: 2, methode: "Grenzwertanalyse (5./6. Versuch)", testperson: "TP-16 (eva.hartmann)", soll: "Der 6. Versuch wird auch mit korrektem Passwort abgelehnt und die Sperre gemeldet." });
  const ctx = await anonym();
  const name = login("TP-16");
  for (let i = 0; i < 5; i++) await ctx.post("/api/login", { data: { login: name, password: "falsch-" + i } });
  const r = await ctx.post("/api/login", { data: { login: name, password: ENV.passwort } });
  ist(ti, `6. Versuch mit korrektem Passwort: HTTP ${r.status()} (Tempus sperrt erst nach 10 Fehlversuchen, Q01).`);
  await ctx.dispose();
  expect(r.status()).toBe(429);
});

test("TF-SI-03-02 · Anmeldebegrenzung nach 10 Fehlversuchen (Tempus Q01)", async ({}, ti) => {
  meta(ti, { anforderung: "Q01 (Pflichtenheft Tempus), NFA-SI-03", prio: 2, methode: "Grenzwertanalyse (10./11. Versuch)", testperson: "TP-17 (manuel.ziegler)", soll: "Nach 10 Fehlversuchen innerhalb 2 min wird der 11. Versuch auch mit korrektem Passwort abgewiesen (429) und verständlich gemeldet." });
  const ctx = await anonym();
  const name = login("TP-17");
  for (let i = 0; i < 10; i++) await ctx.post("/api/login", { data: { login: name, password: "falsch-" + i } });
  const r = await ctx.post("/api/login", { data: { login: name, password: ENV.passwort } });
  const msg = (await r.json().catch(() => ({}))).error;
  ist(ti, `11. Versuch: HTTP ${r.status()} «${msg}»`);
  await ctx.dispose();
  expect(r.status()).toBe(429);
  expect(msg).toMatch(/Anmeldeversuche/);
});

test("TF-SI-04-01 · Anmeldefehler verrät nicht, ob der Benutzer existiert", async ({}, ti) => {
  meta(ti, { anforderung: "NFA-SI-04", prio: 2, methode: "Vergleich Äquivalenzklassen", testperson: "unbekannter Login / TP-19", soll: "Identische Meldung und Status für unbekannten Login und falsches Passwort." });
  const ctx = await anonym();
  const a = await ctx.post("/api/login", { data: { login: "gibt.es.nicht", password: "falsch12345" } });
  const b = await ctx.post("/api/login", { data: { login: login("TP-19"), password: "falsch12345" } });
  const ma = await a.text(), mb = await b.text();
  ist(ti, `unbekannt: ${a.status()} ${ma}; bekannt: ${b.status()} ${mb}`);
  await ctx.dispose();
  expect(a.status()).toBe(b.status());
  expect(ma).toBe(mb);
});

test("TF-SI-06-01 · Sitzungscookie und Sicherheitskopfzeilen", async ({}, ti) => {
  meta(ti, { anforderung: "Q01, Q02 (Pflichtenheft Tempus), NFA-SI-01", prio: 1, methode: "Analyse HTTP-Antworten", testperson: "TP-01",
    soll: "Cookie HttpOnly, Secure, SameSite=Strict; API Cache-Control no-store; CSP mit frame-ancestors 'none'; X-Content-Type-Options nosniff." });
  const s = await Sitzung.an("TP-01");
  const c = s.loginAntwort.headers()["set-cookie"] ?? "";
  const st = await s.get("/api/state");
  for (const t of [/httponly/i, /secure/i, /samesite=strict/i]) expect.soft(c).toMatch(t);
  expect.soft(st.headers["cache-control"]).toBe("no-store");
  expect.soft(st.headers["content-security-policy"] ?? "").toContain("frame-ancestors 'none'");
  expect.soft(st.headers["x-content-type-options"]).toBe("nosniff");
  ist(ti, `Cookie: ${c.replace(/TempusSession=[0-9A-F]+/, "TempusSession=…")}; Cache-Control: ${st.headers["cache-control"]}; X-Content-Type-Options: ${st.headers["x-content-type-options"]}`);
  await s.schliessen();
});

test("TF-SI-07-01 · Schreibzugriffe ohne Anwendungskopfzeile oder mit fremder Herkunft", async ({}, ti) => {
  meta(ti, { anforderung: "Q02 (Pflichtenheft Tempus), FA-BR-02", prio: 1, methode: "Negativtest (CSRF-Schutz)", testperson: "TP-01", soll: "POST ohne X-Tempus und POST mit fremdem Origin werden mit 403 abgewiesen, keine Buchung entsteht." });
  const s = await Sitzung.an("TP-01");
  const d = await freierTag(s);
  const vorher = (await s.state(undefined, monat(d))).entries.length;
  const body = { day: d, from: "06:00", to: "06:30", pause: 0, projectId: 1, note: "TVZES-SI-07" };
  const a = await s.ctx.post("/api/entries", { data: body, headers: { "X-Tempus": "" } });
  const b = await s.ctx.post("/api/entries", { data: body, headers: { Origin: "https://angreifer.example" } });
  const nachher = (await s.state(undefined, monat(d))).entries.length;
  ist(ti, `ohne X-Tempus: ${a.status()}, fremder Origin: ${b.status()}, Buchungen vorher ${vorher}/nachher ${nachher}`);
  expect.soft(a.status()).toBe(403); expect.soft(b.status()).toBe(403); expect(nachher).toBe(vorher);
  await s.schliessen();
});

test("TF-SI-08-01 · Passwortwechsel macht bestehende Sitzungen ungültig", async ({}, ti) => {
  meta(ti, { anforderung: "F23, Q01 (Pflichtenheft Tempus)", prio: 1, methode: "Zustandstest, Grenzwert Passwortlänge", testperson: "TP-15 (florian.baer), Passwort wird zurückgesetzt",
    soll: "Falsches bisheriges Passwort und 9 Zeichen abgelehnt; nach Wechsel: zweite Sitzung 401, altes Passwort 401, neues Passwort 204; Rücksetzung möglich." });
  const a = await Sitzung.an("TP-15"), b = await Sitzung.an("TP-15");
  const neu = ALT_PASSWORT();
  const res = [];
  const falschAlt = await a.post("/api/password", { old: "falsch", newPassword: neu });
  const zuKurz = await a.post("/api/password", { old: ENV.passwort, newPassword: "123456789" });
  res.push(`falsches altes PW ${falschAlt.status} «${falschAlt.json?.error}»`, `9 Zeichen ${zuKurz.status} «${zuKurz.json?.error}»`);
  expect.soft(falschAlt.status).toBe(400); expect.soft(zuKurz.status).toBe(400);
  const ok = await a.post("/api/password", { old: ENV.passwort, newPassword: neu });
  expect(ok.status, ok.text).toBe(204);
  try {
    const bState = await b.get("/api/state");
    const ctx = await anonym();
    const alt = await ctx.post("/api/login", { data: { login: login("TP-15"), password: ENV.passwort } });
    await ctx.dispose();
    res.push(`Wechsel ${ok.status}`, `zweite Sitzung danach ${bState.status}`, `Anmeldung altes PW ${alt.status()}`);
    expect.soft(bState.status).toBe(401); expect.soft(alt.status()).toBe(401);
  } finally {
    const c = await Sitzung.an("TP-15", neu);
    const back = await c.post("/api/password", { old: neu, newPassword: ENV.passwort });
    res.push(`Anmeldung neues PW 204, Rücksetzung ${back.status}`);
    await c.schliessen();
  }
  await a.schliessen(); await b.schliessen();
  ist(ti, res.join("; "));
});
