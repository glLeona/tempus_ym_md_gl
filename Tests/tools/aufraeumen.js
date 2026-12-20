// Stellt den Ausgangszustand der Testumgebung wieder her (TK 5.3 «Zurücksetzen», Annahme TK-A4).
// Entfernt nur Daten, die von den Tests stammen (Notiz beginnt mit «TVZES»), und setzt
// geänderte Zuordnungen (Projektleitung, Wochenplan TP-03, Monatsabschlüsse TP-13/TP-14) zurück.
// Aufruf einzeln: npm run aufraeumen
import { Sitzung, ENV, PERSONEN, monat, plusTage } from "../lib/tempus.js";
import { fileURLToPath } from "node:url";
import fs from "node:fs";
import path from "node:path";
import { ROOT } from "../lib/tempus.js";

const TESTNOTIZ = /^TVZES/;
export const ALT_PASSWORT = () => ENV.passwort + "-TVZES";

export async function aufraeumen({ still = false } = {}) {
  const log = (...a) => { if (!still) console.log(...a); };
  const hr = await Sitzung.an("TP-09");
  const hr2 = await Sitzung.an("TP-10");
  const admin = await Sitzung.an("TP-11");
  const st = await hr.state();
  const heute = st.today;
  const monate = [];
  for (let m = "2026-10"; m <= monat(heute); m = monat(plusTage(m + "-28", 7))) monate.push(m);
  const nachLogin = new Map(st.people.map((p) => [p.login, p]));
  let geloescht = 0, antraege = 0;

  // 1. Passwort von TP-15 zurücksetzen, falls ein früherer Lauf abgebrochen wurde.
  try { (await Sitzung.an("TP-15")).schliessen(); }
  catch {
    try {
      const s = await Sitzung.an("TP-15", ALT_PASSWORT());
      await s.post("/api/password", { old: ALT_PASSWORT(), newPassword: ENV.passwort });
      log("Passwort TP-15 zurückgesetzt");
    } catch { /* Konto evtl. kurz gesperrt */ }
  }

  // 2. Monatsabschlüsse und Lohnblätter der Zustandstests öffnen (jüngster zuerst).
  for (const tp of ["TP-13", "TP-14"]) {
    const p = nachLogin.get(PERSONEN.testpersonen[tp].login);
    if (!p) continue;
    for (const m of [...monate].reverse()) {
      const s = await hr.state(p.id, m);
      if (!s.closed) continue;
      const slip = await hr.get(`/api/hr/slip/${p.id}?month=${m}`);
      if (slip.json?.slip?.eingabe?.definitiv) await hr.post(`/api/hr/slip/${p.id}/reopen?month=${m}`);
      const r = await hr.post(`/api/people/${p.id}/close`, { month: m, closed: false });
      log(`Monat ${m} von ${p.login} geöffnet: ${r.status}`);
    }
  }

  // 3. Buchungen, Anträge und Uhren mit Testnotiz entfernen (je Person mit deren eigener Sitzung).
  const offen = new Map();
  for (const p of st.people) {
    for (const m of monate) {
      const s = await hr.state(p.id, m);
      const e = s.entries.filter((x) => TESTNOTIZ.test(x.note)).map((x) => x.id);
      const a = m === monate[0] ? s.absences.filter((x) => TESTNOTIZ.test(x.note) && ["Beantragt", "Bewilligt"].includes(x.status)) : [];
      const t = m === monate[0] && s.timer ? 1 : 0;
      if (e.length || a.length || t) {
        const o = offen.get(p.login) ?? { p, e: [], a: [], t: 0 };
        o.e.push(...e); o.a.push(...a); o.t ||= t; offen.set(p.login, o);
      }
    }
  }
  for (const [login, o] of offen) {
    for (const a of o.a.filter((x) => x.status === "Bewilligt")) {
      const entscheider = login === hr.login ? hr2 : hr;
      await entscheider.put(`/api/absences/${a.id}`, { status: "Widerrufen" });
      antraege++;
    }
    let s;
    try { s = await Sitzung.an(login); } catch (e) { log(`Anmeldung ${login} nicht möglich: ${e.message}`); continue; }
    for (const a of o.a.filter((x) => x.status === "Beantragt")) { await s.put(`/api/absences/${a.id}`, { status: "Zurückgezogen" }); antraege++; }
    for (const id of o.e) { const r = await s.del(`/api/entries/${id}`); if (r.status === 204) geloescht++; }
    if (o.t) {
      const me = await s.state();
      if (me.timer && TESTNOTIZ.test(me.timer.note ?? "")) await s.del("/api/timer");
    }
    await s.schliessen();
  }

  // 4. Projektleitungen auf den festgehaltenen Ausgangsstand (testdaten/ausgangsstand.json), übrige Projekte ohne Leitung.
  const leitung = JSON.parse(fs.readFileSync(path.join(ROOT, "testdaten", "ausgangsstand.json"), "utf8")).projektleitungen;
  const ad = await admin.state();
  for (const pr of ad.projects) {
    const soll = leitung[pr.name] ? nachLogin.get(leitung[pr.name])?.id : null;
    if ((pr.leadId ?? null) !== (soll ?? null)) {
      await admin.put(`/api/projects/${pr.id}/lead`, { personId: soll ?? null });
      log(`Leitung ${pr.name} zurückgesetzt`);
    }
  }

  // 5. Wochenplan TP-03: ein im Test gesetzter Plan ab 16.11.2026 wird auf 100 % zurückgestellt.
  const tp3 = nachLogin.get(PERSONEN.testpersonen["TP-03"].login);
  if (tp3) {
    const s = await admin.state(tp3.id, "2026-11");
    const p = s.plans.find((x) => x.since === "2026-11-16");
    if (p && p.minutes !== "480,480,480,480,480,0,0") {
      await admin.post(`/api/people/${tp3.id}/plan`, { since: "2026-11-16", minutes: [480, 480, 480, 480, 480, 0, 0] });
      log("Wochenplan TP-03 zurückgesetzt");
    }
  }
  await Promise.all([hr.schliessen(), hr2.schliessen(), admin.schliessen()]);
  log(`Aufgeräumt: ${geloescht} Buchungen, ${antraege} Anträge.`);
  return { geloescht, antraege };
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  aufraeumen().catch((e) => { console.error(e); process.exit(1); });
}
