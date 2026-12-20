// TB-3 Zeiterfassung und Eingabeprüfung (Testkonzept 3.1, Reihenfolge 3; Geräte-Tests in tests/ui)
// Testbasis: PH TV-ZES 6.1.1 (FA-ZE), 6.1.2 (FA-VA); Pflichtenheft Tempus F01–F06, Q03.
// Methoden: Grenzwertanalyse, Äquivalenzklassen, Negativtest mit Vorher/Nachher-Vergleich des Datenbestands.
import { test } from "@playwright/test";
import { Sitzung, expect, meta, ist, REFERENZ, PERSONEN, login, freierTag, plusTage, monat, pruefeMeldung, hhmm, netto } from "../../lib/tempus.js";

let nora, el, hr, D, M, noraId;
test.beforeAll(async () => {
  [nora, el, hr] = await Promise.all([Sitzung.an("TP-01"), Sitzung.an("TP-08"), Sitzung.an("TP-09")]);
  noraId = (await nora.ich()).id;
  D = await freierTag(nora); // vergangener Werktag ohne Buchungen
  M = monat(D);
});
test.afterAll(async () => {
  // eigene Testbuchungen am Testtag entfernen
  for (const e of (await nora.state(undefined, M)).entries.filter((x) => x.note.startsWith("TVZES"))) await nora.del(`/api/entries/${e.id}`);
  await Promise.all([nora, el, hr].map((s) => s.schliessen()));
});
const tagesbuchungen = async () => (await nora.state(undefined, M)).entries.filter((e) => e.day === D);
const bericht = async () => (await el.get(`/api/project-report?month=${M}`)).json;
const beitrag = (rep, pr) => rep.projekte.find((p) => p.id === pr)?.beteiligte.find((b) => b.id === noraId)?.minuten ?? 0;
const snapshot = async () => { const s = await nora.state(undefined, M); return { entries: s.entries, summary: s.summary }; };

test("TF-ZE-01-01 · Arbeitszeit erfassen: Werte gespeichert, Netto 240 min (Büro, API)", async ({}, ti) => {
  const ref = REFERENZ["TF-ZE-01-01"];
  meta(ti, { anforderung: "FA-ZE-01, F01, F06", prio: 1, methode: "Positivtest, Referenzbeispiel Tempus F06", testperson: "TP-01",
    soll: `Buchung ${ref.von}–${ref.bis}, ${ref.pause} min Pause erscheint mit identischen Werten im Journal; Tageswert, Projektstatistik und Projektsumme je ${ref.netto} min.` });
  const repV = await bericht();
  const r = await nora.buchen({ day: D, from: ref.von, to: ref.bis, pause: ref.pause, projectId: 1, note: "TVZES-ZE-01 Notiz äöü «»" });
  expect(r.status, r.text).toBe(204);
  const st = await nora.state(undefined, M);
  const e = st.entries.find((x) => x.day === D && x.note.startsWith("TVZES-ZE-01"));
  expect(e).toMatchObject({ day: D, fromMin: 480, toMin: 750, pause: 30, projectId: 1, note: "TVZES-ZE-01 Notiz äöü «»" });
  expect.soft(netto(e)).toBe(ref.netto);
  expect.soft(st.days.find((x) => x.day === D).arbeit).toBe(ref.netto);
  const rep = await bericht();
  expect.soft(beitrag(rep, 1) - beitrag(repV, 1), "Projektsumme").toBe(ref.netto);
  expect.soft(st.audit[0].action).toContain("erfasst");
  ist(ti, `Buchung ${e.id} am ${D}: ${hhmm(e.fromMin)}–${hhmm(e.toMin)}, Pause ${e.pause}, Netto ${netto(e)}; Tageswert ${st.days.find((x) => x.day === D).arbeit}; Projektbericht +${beitrag(rep, 1) - beitrag(repV, 1)}; Protokoll «${st.audit[0].action}»`);
});

test("TF-ZE-04-01 · Eigene Buchung ändern und löschen: Summen sofort nachgeführt", async ({}, ti) => {
  meta(ti, { anforderung: "FA-ZE-04, FA-PA-03, F01", prio: 1, methode: "Zustandstest", testperson: "TP-01",
    soll: "Änderung auf 07:30–12:00, 15 min Pause, Projekt Betrieb & Support: Netto 255, Projektsummen verschieben sich; nach Löschen Ausgangsstand." });
  let e = (await tagesbuchungen()).find((x) => x.note.startsWith("TVZES-ZE-01"));
  if (!e) { await nora.buchen({ day: D, from: "08:00", to: "12:30", pause: 30, projectId: 1, note: "TVZES-ZE-01" }); e = (await tagesbuchungen()).find((x) => x.note.startsWith("TVZES-ZE-01")); }
  const repV = await bericht();
  const r = await nora.put(`/api/entries/${e.id}`, { day: D, from: "07:30", to: "12:00", pause: 15, projectId: 2, note: "TVZES-ZE-04 geändert" });
  expect(r.status, r.text).toBe(204);
  const g = (await tagesbuchungen()).find((x) => x.id === e.id);
  expect(g).toMatchObject({ fromMin: 450, toMin: 720, pause: 15, projectId: 2, note: "TVZES-ZE-04 geändert" });
  const rep = await bericht();
  expect.soft(beitrag(rep, 1) - beitrag(repV, 1)).toBe(-240);
  expect.soft(beitrag(rep, 2) - beitrag(repV, 2)).toBe(255);
  const d = await nora.del(`/api/entries/${e.id}`);
  expect(d.status).toBe(204);
  expect((await tagesbuchungen()).some((x) => x.id === e.id)).toBe(false);
  const rep2 = await bericht();
  expect.soft(beitrag(rep2, 2) - beitrag(repV, 2)).toBe(0);
  expect.soft(rep2.gesamt).toBe(repV.gesamt - 240);
  ist(ti, `Geändert: ${hhmm(g.fromMin)}–${hhmm(g.toMin)}, Pause ${g.pause}, Projekt ${g.project}, Netto ${netto(g)}; Projekt 1 ${beitrag(rep, 1) - beitrag(repV, 1)}, Projekt 2 +${beitrag(rep, 2) - beitrag(repV, 2)}; gelöscht ${d.status}, Gesamt danach ${rep2.gesamt} (vorher ${repV.gesamt})`);
});

test("TF-ZE-02-01 · Drei Buchungen auf drei Projekten am selben Tag", async ({}, ti) => {
  meta(ti, { anforderung: "FA-ZE-02, F01", prio: 1, methode: "Positivtest", testperson: "TP-01", soll: "3 Buchungen (08:00–10:00, 10:00–12:00 mit 15 min Pause, 13:00–17:30 mit 30 min) auf P1–P3 gespeichert; Tagestotal = 120 + 105 + 240 = 465." });
  for (const [v, b, p, pr] of [["08:00", "10:00", 0, 1], ["10:00", "12:00", 15, 2], ["13:00", "17:30", 30, 3]])
    expect((await nora.buchen({ day: D, from: v, to: b, pause: p, projectId: pr, note: "TVZES-ZE-02" })).status).toBe(204);
  const st = await nora.state(undefined, M);
  const t = st.days.find((x) => x.day === D).arbeit;
  ist(ti, `${st.entries.filter((x) => x.day === D).length} Buchungen, Tagestotal ${t} min`);
  expect(t).toBe(465);
  for (const e of st.entries.filter((x) => x.note === "TVZES-ZE-02")) await nora.del(`/api/entries/${e.id}`);
});

test("TF-ZE-03-01 · Projektauswahl nur mit aktiven, zugewiesenen Projekten", async ({}, ti) => {
  meta(ti, { anforderung: "FA-ZE-03", prio: 1, methode: "Äquivalenzklassen Projekt (zugewiesen / nicht zugewiesen)", testperson: "TP-01, Projekt P4 (niemandem zugewiesen)",
    soll: "P4 erscheint nicht in der Auswahl von TP-01; Buchung auf P4 wird abgewiesen." });
  // Vorbedingung selbst herstellen: P4 anlegen, falls TF-BR-06-01 nicht vorher gelaufen ist (Projekte lassen sich nicht löschen, Anlage ist idempotent).
  const name = PERSONEN.projekte.P4.name;
  if (!(await nora.state()).projects.some((p) => p.name === name)) {
    const ad = await Sitzung.an("TP-11");
    const a = await ad.post("/api/projects", { name });
    await ad.schliessen();
    expect(a.status, `Vorbedingung P4 anlegen: ${a.text}`).toBe(204);
  }
  const pr = (await nora.state()).projects;
  const p4 = pr.find((p) => p.name === name);
  const r = await nora.buchen({ day: D, from: "18:00", to: "18:30", projectId: p4.id, note: "TVZES-ZE-03" });
  for (const e of (await tagesbuchungen()).filter((x) => x.note === "TVZES-ZE-03")) await nora.del(`/api/entries/${e.id}`);
  ist(ti, `Auswahl TP-01: ${pr.map((p) => p.name).join(", ")}; Buchung auf P4: HTTP ${r.status}. Tempus kennt keine Projektzuweisung an Mitarbeitende (F16: alle buchen auf alle Projekte).`);
  expect.soft(r.status, "Buchung auf nicht zugewiesenes Projekt abgewiesen").toBe(400);
  expect(pr.some((p) => p.id === p4.id), "P4 in Auswahl").toBe(false);
});

test("TF-VA-01-01 · Pflichtfelder fehlen", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-01, FA-VA-06, FA-VA-07", prio: 1, methode: "Negativtest je Pflichtfeld", testperson: "TP-01",
    soll: "Je fehlendes Feld (Datum, Projekt, Beginn, Ende) Ablehnung mit Meldung, die das Feld nennt; kein Eintrag gespeichert." });
  const vorher = await snapshot();
  const basis = { day: D, from: "14:00", to: "15:00", pause: 0, projectId: 1, note: "TVZES-VA-01" };
  const faelle = [["Datum", { day: "" }, /datum/i], ["Projekt", { projectId: 0 }, /projekt/i], ["Beginn", { from: "" }, /beginn/i], ["Ende", { to: "" }, /ende/i]];
  const res = [];
  for (const [feld, d, nenntFeld] of faelle) {
    const r = await nora.buchen({ ...basis, ...d });
    const msg = pruefeMeldung(r);
    res.push(`${feld} fehlt: «${msg}»`);
    expect.soft(msg, `Meldung nennt Feld ${feld}`).toMatch(nenntFeld);
  }
  expect(await snapshot()).toEqual(vorher);
  ist(ti, res.join(" | ") + " | Datenbestand unverändert.");
});

test("TF-VA-02-01 · Grenzwerte Beginn/Ende (08:00–08:00, 08:00–07:59, 08:00–08:01, 24:00)", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-02, F02", prio: 1, methode: "Grenzwertanalyse", testperson: "TP-01",
    soll: "08:00–08:00 und 08:00–07:59 abgelehnt; 08:00–08:01 gespeichert (1 min); 23:59–24:00 gespeichert; 24:00 als Beginn abgelehnt." });
  const res = [];
  for (const [v, b, ok] of [["08:00", "08:00", false], ["08:00", "07:59", false], ["08:00", "08:01", true], ["23:59", "24:00", true], ["24:00", "24:00", false]]) {
    const r = await nora.buchen({ day: D, from: v, to: b, projectId: 1, note: "TVZES-VA-02" });
    res.push(`${v}–${b}: ${r.status}${r.json?.error ? " «" + r.json.error + "»" : ""}`);
    if (ok) expect.soft(r.status, `${v}–${b}`).toBe(204); else pruefeMeldung(r);
  }
  const bu = (await tagesbuchungen()).filter((x) => x.note === "TVZES-VA-02");
  expect.soft(bu.map(netto).sort()).toEqual([1, 1]);
  for (const e of bu) await nora.del(`/api/entries/${e.id}`);
  ist(ti, res.join(" | "));
});

test("TF-VA-03-01 · Überschneidung abgelehnt, angrenzende Buchung erlaubt", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-03, F03, Q03", prio: 1, methode: "Grenzwertanalyse Intervall", testperson: "TP-01",
    soll: "Vorhanden 08:00–10:00. 09:30–11:00 abgelehnt mit Meldung «überschneidet»; 10:00–11:00 und 07:00–08:00 gespeichert; 07:59–08:01 abgelehnt." });
  expect((await nora.buchen({ day: D, from: "08:00", to: "10:00", projectId: 1, note: "TVZES-VA-03" })).status).toBe(204);
  const res = [];
  for (const [v, b, ok] of [["09:30", "11:00", false], ["10:00", "11:00", true], ["07:00", "08:00", true], ["07:59", "08:01", false], ["08:30", "09:00", false]]) {
    const r = await nora.buchen({ day: D, from: v, to: b, projectId: 2, note: "TVZES-VA-03" });
    res.push(`${v}–${b}: ${r.status}${r.json?.error ? " «" + r.json.error + "»" : ""}`);
    if (ok) expect.soft(r.status, `${v}–${b}`).toBe(204); else pruefeMeldung(r, { enthaelt: /überschneid/i });
  }
  for (const e of (await tagesbuchungen()).filter((x) => x.note === "TVZES-VA-03")) await nora.del(`/api/entries/${e.id}`);
  ist(ti, res.join(" | "));
});

test("TF-VA-04-01 · Ungültige Datums- und Zeitformate", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-04, FA-VA-06, F02", prio: 1, methode: "Äquivalenzklassen ungültiger Formate", testperson: "TP-01",
    soll: "31.02.2026, 2026-02-31, 2026-13-01, 24:60, 25:00, Buchstaben werden mit verständlicher Meldung abgelehnt." });
  const vorher = await snapshot();
  const basis = { day: D, from: "14:00", to: "15:00", pause: 0, projectId: 1, note: "TVZES-VA-04" };
  const faelle = [["Datum 31.02.2026", { day: "31.02.2026" }], ["Datum 2026-02-31", { day: "2026-02-31" }], ["Datum 2026-13-01", { day: "2026-13-01" }], ["Datum abc", { day: "abc" }],
    ["Ende 24:60", { to: "24:60" }], ["Ende 25:00", { to: "25:00" }], ["Beginn ab:cd", { from: "ab:cd" }], ["Ende 9:5", { to: "9:5" }], ["Pause Text", { pause: "zehn" }]];
  const res = [];
  for (const [t, d] of faelle) {
    const r = await nora.buchen({ ...basis, ...d });
    res.push(`${t}: ${r.status} «${r.json?.error ?? ""}»`);
    pruefeMeldung(r);
  }
  expect(await snapshot()).toEqual(vorher);
  ist(ti, res.join(" | "));
});

test("TF-VA-05-01 · Arbeitszeit in der Zukunft abgelehnt, Abwesenheit in der Zukunft erlaubt", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-05, F02", prio: 2, methode: "Grenzwertanalyse Datum/Uhrzeit", testperson: "TP-01",
    soll: "Arbeitszeit morgen: abgelehnt mit Meldung; heute mit Ende 23:59 (nach jetzt): abgelehnt; Ferien nächster Monat: gespeichert." });
  const heute = (await nora.state()).today;
  const morgen = await nora.buchen({ day: plusTage(heute, 1), from: "08:00", to: "09:00", projectId: 1, note: "TVZES-VA-05" });
  const spaeter = await nora.buchen({ day: heute, from: "23:58", to: "23:59", projectId: 1, note: "TVZES-VA-05" });
  pruefeMeldung(morgen);
  if (new Date().getHours() < 23) pruefeMeldung(spaeter, { enthaelt: /zukunft/i });
  const naechster = plusTage(heute.slice(0, 7) + "-28", 10).slice(0, 7) + "-12";
  const fer = await nora.post("/api/absences", { von: naechster, bis: naechster, kind: "Ferien", note: "TVZES-VA-05" });
  expect(fer.status, fer.text).toBe(204);
  for (const a of (await nora.state()).absences.filter((x) => x.note === "TVZES-VA-05" && x.status === "Beantragt")) await nora.put(`/api/absences/${a.id}`, { status: "Zurückgezogen" });
  ist(ti, `morgen: ${morgen.status} «${morgen.json?.error}»; heute bis 23:59: ${spaeter.status} «${spaeter.json?.error ?? ""}»; Ferien ${naechster}: ${fer.status}`);
});

test("TF-VA-05-02 · Datum vor Eintritt und ausserhalb 2000–2099", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-05, F02, F09", prio: 2, methode: "Grenzwertanalyse", testperson: "TP-01 (Eintritt 01.10.2026)",
    soll: "Buchung am 30.09.2026 und im Jahr 1999 abgelehnt; Abwesenheit vor Eintritt und umgekehrter Zeitraum abgelehnt." });
  const res = [];
  for (const [t, r] of [
    ["Buchung 30.09.2026", await nora.buchen({ day: "2026-09-30", from: "08:00", to: "09:00", projectId: 1, note: "TVZES" })],
    ["Buchung 1999-12-31", await nora.buchen({ day: "1999-12-31", from: "08:00", to: "09:00", projectId: 1, note: "TVZES" })],
    ["Antrag vor Eintritt", await nora.post("/api/absences", { von: "2026-09-28", bis: "2026-10-02", kind: "Ferien", note: "TVZES" })],
    ["Antrag umgekehrt", await nora.post("/api/absences", { von: "2027-03-10", bis: "2027-03-09", kind: "Ferien", note: "TVZES" })],
  ]) { res.push(`${t}: ${r.status} «${r.json?.error ?? ""}»`); pruefeMeldung(r); }
  ist(ti, res.join(" | "));
});

test("TF-VA-06-01 · Pause und Notiz an den Grenzen, Verständlichkeit der Meldungen", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-06, F01, F02, Q03", prio: 1, methode: "Grenzwertanalyse", testperson: "TP-01",
    soll: "Pause = Anwesenheit (60) und −1 abgelehnt mit Meldung «Pause»; Pause 59 gespeichert (Netto 1); Notiz 301 Zeichen abgelehnt, 300 gespeichert. Meldungen deutsch, ohne Technik, mit Anlass." });
  const res = [];
  const t = async (txt, b, ok, muster) => {
    const r = await nora.buchen({ day: D, from: "15:00", to: "16:00", projectId: 1, note: "TVZES-VA-06", ...b });
    res.push(`${txt}: ${r.status}${r.json?.error ? " «" + r.json.error + "»" : ""}`);
    if (ok) { expect.soft(r.status, txt).toBe(204); for (const e of (await tagesbuchungen()).filter((x) => x.note.startsWith("TVZES-VA-06"))) await nora.del(`/api/entries/${e.id}`); }
    else pruefeMeldung(r, { enthaelt: muster });
  };
  await t("Pause 60 = Anwesenheit", { pause: 60 }, false, /pause/i);
  await t("Pause −1", { pause: -1 }, false, /pause/i);
  await t("Pause 59", { pause: 59 }, true);
  await t("Notiz 301 Zeichen", { note: "TVZES-VA-06" + "x".repeat(290) }, false, /zeichen/i);
  await t("Notiz 300 Zeichen", { note: "TVZES-VA-06" + "x".repeat(289) }, true);
  ist(ti, res.join(" | "));
});

test("TF-VA-07-01 · Gespeicherte Daten vor und nach einer Serie von Fehleingaben identisch", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-07, Q06", prio: 1, methode: "Negativtest mit Vorher/Nachher-Vergleich (Journal, Summen, Protokoll)", testperson: "TP-01",
    soll: "Eine gültige Buchung bleibt nach 12 abgelehnten Eingaben (neu und Änderung) unverändert; Summen und Anzahl gleich; kein Protokolleintrag für abgelehnte Eingaben." });
  expect((await nora.buchen({ day: D, from: "08:00", to: "10:00", projectId: 1, note: "TVZES-VA-07 gültig" })).status).toBe(204);
  const st0 = await nora.state(undefined, M);
  const e = st0.entries.find((x) => x.note === "TVZES-VA-07 gültig");
  const vorher = { entries: st0.entries, summary: st0.summary, audit: st0.audit.length };
  const falsch = [{ to: "07:00" }, { from: "10:00" }, { pause: 120 }, { day: "2026-02-30" }, { projectId: 99999 }, { to: "25:00" }, { note: "x".repeat(301) }];
  const g = { day: D, from: "08:00", to: "10:00", pause: 0, projectId: 1, note: "TVZES-VA-07 gültig" };
  let n = 0;
  for (const f of falsch) { if ((await nora.put(`/api/entries/${e.id}`, { ...g, ...f })).status === 400) n++; }
  for (const f of [{ from: "09:00", to: "11:00" }, { from: "07:00", to: "08:30" }, { pause: -5 }, { day: "" }, { to: "" }]) { if ((await nora.buchen({ ...g, ...f, note: "TVZES-VA-07 falsch" })).status === 400) n++; }
  const st1 = await nora.state(undefined, M);
  expect(n, "alle 12 Fehleingaben abgelehnt").toBe(12);
  expect(st1.entries).toEqual(vorher.entries);
  expect(st1.summary).toEqual(vorher.summary);
  expect(st1.audit.length).toBe(vorher.audit);
  ist(ti, `${n}/12 Fehleingaben abgelehnt; Buchung ${e.id} (${hhmm(e.fromMin)}–${hhmm(e.toMin)}) unverändert; Summen identisch (Ist ${st1.summary.actual}); ${st1.entries.length} Buchungen vorher und nachher.`);
  await nora.del(`/api/entries/${e.id}`);
});

test("TF-VA-08-01 · Warnung bei Ruhezeit unter 11 Stunden (ArG)", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-08", prio: 2, methode: "Grenzwertanalyse (10 h 59 min)", testperson: "TP-01",
    soll: "Arbeit bis 21:01 und am Folgetag ab 08:00 (Ruhezeit 10 h 59 min): Speichern möglich, Warnung erscheint." });
  const d2 = await freierTag(nora, { vor: D }); // Vortag ohne Buchungen
  const a = await nora.buchen({ day: d2, from: "13:00", to: "21:01", projectId: 1, note: "TVZES-VA-08" });
  const nachfolger = plusTage(d2, 1);
  const b = await nora.buchen({ day: nachfolger, from: "08:00", to: "09:00", projectId: 1, note: "TVZES-VA-08" });
  for (const m of new Set([monat(d2), monat(nachfolger)])) for (const e of (await nora.state(undefined, m)).entries.filter((x) => x.note === "TVZES-VA-08")) await nora.del(`/api/entries/${e.id}`);
  ist(ti, `Speichern: ${a.status}/${b.status}; Antwort ohne Inhalt (204), keine Warnung. Tempus prüft weder Ruhezeit noch Wochenhöchstarbeitszeit.`);
  expect(b.status).toBe(204);
  expect(b.text, "Warnhinweis in der Antwort").toMatch(/ruhezeit|warn/i);
});

test("TF-VA-09-01 · Gleichzeitige Bearbeitung derselben Buchung in zwei Sitzungen", async ({}, ti) => {
  meta(ti, { anforderung: "FA-VA-09, Q06", prio: 2, methode: "Szenariotest (PC und Smartphone)", testperson: "TP-01 mit zwei Sitzungen",
    soll: "Zweite Speicherung auf veraltetem Stand führt zu Konfliktmeldung, keine Änderung geht unbemerkt verloren." });
  const pc = nora, handy = await Sitzung.an("TP-01");
  expect((await pc.buchen({ day: D, from: "18:00", to: "19:00", projectId: 1, note: "TVZES-VA-09" })).status).toBe(204);
  const e = (await tagesbuchungen()).find((x) => x.note === "TVZES-VA-09");
  const a = await pc.put(`/api/entries/${e.id}`, { day: D, from: "18:00", to: "19:30", pause: 0, projectId: 1, note: "TVZES-VA-09 PC" });
  const b = await handy.put(`/api/entries/${e.id}`, { day: D, from: "18:00", to: "19:00", pause: 0, projectId: 2, note: "TVZES-VA-09 Handy" });
  const end = (await tagesbuchungen()).find((x) => x.id === e.id);
  await pc.del(`/api/entries/${e.id}`);
  await handy.schliessen();
  ist(ti, `PC speichert 18:00–19:30: ${a.status}; Smartphone (veralteter Stand) speichert: ${b.status}; Endstand ${hhmm(end.fromMin)}–${hhmm(end.toMin)}, Notiz «${end.note}» → Änderung vom PC ohne Hinweis überschrieben.`);
  expect(b.status, "Konflikt erkannt").toBe(409);
});

test("TF-ZE-10-01 · Stempeluhr: starten, doppelt starten, verwerfen, stoppen nach einer Minute", async ({}, ti) => {
  test.setTimeout(240_000);
  meta(ti, { anforderung: "F04, F03 (Pflichtenheft Tempus), FA-ZE-01", prio: 1, methode: "Zustandstest Uhr (gestoppt → läuft → gestoppt)", testperson: "TP-18 (noemi.gasser)",
    soll: "Start legt laufende Uhr an; zweiter Start abgelehnt; Buchung über laufende Uhr abgelehnt; Stopp vor voller Minute abgelehnt; Verwerfen ohne Buchung; Stopp nach ≥ 1 min erzeugt Buchung ab Startzeit." });
  const s = await Sitzung.an("TP-18");
  const res = [];
  try {
    const heute = (await s.state()).today;
    const anzahl = async () => (await s.state(undefined, monat(heute))).entries.length;
    const n0 = await anzahl();
    res.push(`Start ${(await s.post("/api/timer/start", { projectId: 2, note: "TVZES-UHR" })).status}`);
    const t = (await s.state()).timer;
    expect(t).toBeTruthy();
    const doppelt = await s.post("/api/timer/start", { projectId: 1, note: "TVZES-UHR" });
    res.push(`zweiter Start ${doppelt.status} «${doppelt.json?.error}»`);
    pruefeMeldung(doppelt, { enthaelt: /läuft bereits/i });
    const sofort = await s.post("/api/timer/stop", { pause: 0 });
    res.push(`Stopp sofort ${sofort.status} «${sofort.json?.error ?? ""}»`);
    if (sofort.status === 204) { // Minutenwechsel zwischen Start und Stopp
      for (const e of (await s.state(undefined, monat(heute))).entries.filter((x) => x.note === "TVZES-UHR")) await s.del(`/api/entries/${e.id}`);
    } else {
      const verw = await s.del("/api/timer");
      res.push(`Verwerfen ${verw.status}`);
      expect.soft((await s.state()).timer).toBeNull();
      expect.soft(await anzahl(), "keine Buchung nach Verwerfen").toBe(n0);
    }
    expect((await s.post("/api/timer/start", { projectId: 2, note: "TVZES-UHR" })).status).toBe(204);
    const start = (await s.state()).timer.fromMin;
    await new Promise((r) => setTimeout(r, 62_000));
    // F03: Buchung, die sich mit der laufenden Uhr überschneidet (Startminute bis jetzt)
    const ueber = await s.buchen({ day: heute, from: hhmm(start), to: hhmm(start + 1), projectId: 1, note: "TVZES-UHR" });
    res.push(`Buchung über laufende Uhr ${ueber.status} «${ueber.json?.error ?? ""}»`);
    pruefeMeldung(ueber, { enthaelt: /stempeluhr/i });
    const stopp = await s.post("/api/timer/stop", { pause: 0 });
    expect(stopp.status, stopp.text).toBe(204);
    const neu = (await s.state(undefined, monat(heute))).entries.filter((x) => x.note === "TVZES-UHR");
    expect.soft(neu.length).toBe(1);
    expect.soft(neu[0]?.fromMin).toBe(start);
    expect.soft(netto(neu[0])).toBeGreaterThanOrEqual(1);
    res.push(`Stopp nach 62 s ${stopp.status}: Buchung ${hhmm(neu[0].fromMin)}–${hhmm(neu[0].toMin)} Projekt ${neu[0].project}`);
    for (const e of neu) await s.del(`/api/entries/${e.id}`);
  } finally {
    if ((await s.state()).timer) await s.del("/api/timer");
    await s.schliessen();
  }
  ist(ti, res.join(" | "));
});
