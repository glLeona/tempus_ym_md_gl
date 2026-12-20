// TB-1 Abrechnung, Abwesenheiten und Projektsummen (Testkonzept 3.1, Risiko RK-1, Reihenfolge 1)
// Testbasis: PH TV-ZES 6.1.3 (FA-AB), 6.1.4 (FA-AR), 6.1.5 (FA-PA); Klärung F-1 über Pflichtenheft Tempus F07/F08/F11.
// Methoden: Entscheidungstabelle, Grenzwerte, Szenario- und Zustandstest. Sollwerte: testdaten/referenzwerte.json.
import { test } from "@playwright/test";
import {
  Sitzung, ENV, expect, meta, ist, REFERENZ, PERSONEN, login, referenzMonat, freierTag,
  plusTage, monat, fmtH, netto, tageZwischen,
} from "../../lib/tempus.js";

let hr, hr2, admin, el;
let leute; // Personenliste aus HR-Sicht
const id = (tp) => leute.find((p) => p.login === login(tp))?.id;

test.beforeAll(async () => {
  [hr, hr2, admin, el] = await Promise.all([Sitzung.an("TP-09"), Sitzung.an("TP-10"), Sitzung.an("TP-11"), Sitzung.an("TP-08")]);
  leute = (await hr.state()).people;
});
test.afterAll(async () => { await Promise.all([hr, hr2, admin, el].map((s) => s?.schliessen())); });

const projektbericht = async (s, m) => {
  const r = await s.get(`/api/project-report?month=${m}`);
  expect(r.status, r.text).toBe(200);
  return r.json;
};
const beitrag = (rep, projektId, personId) => rep.projekte.find((p) => p.id === projektId)?.beteiligte.find((b) => b.id === personId)?.minuten ?? 0;
const projektSumme = (rep, projektId) => rep.projekte.find((p) => p.id === projektId)?.minuten ?? 0;
const hrZeile = async (m, pid) => (await hr.get(`/api/hr/hours?month=${m}`)).json.find((r) => r.id === pid);

/** Stellt ein Testkonto her, falls es fehlt (TP-04, TP-14). Idempotent. */
async function sichereKonto(loginName, daten) {
  leute = (await hr.state()).people;
  let p = leute.find((x) => x.login === loginName);
  if (!p) {
    const r = await admin.post("/api/people", { login: loginName, password: ENV.passwort, role: "Mitarbeit", opening: 0, ...daten });
    expect(r.status, `Konto ${loginName} anlegen: ${r.text}`).toBe(204);
    leute = (await hr.state()).people;
    p = leute.find((x) => x.login === loginName);
  }
  return p;
}

// ---------------------------------------------------------------- FA-AR-01 / FA-AR-02 / FA-AR-03
test("TF-AR-01-01 · Monatssoll bei Teilzeit 50 % (Okt/Nov 2026)", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-01-01"];
  meta(ti, { anforderung: "FA-AR-01", prio: 1, methode: "Äquivalenzklasse Teilzeit, Referenzrechnung", testperson: "TP-02 (olivia.zeller, 50 %)",
    vorbedingung: "Ausgangsstand, Monate offen", soll: ref.rechnung + ". " + ref.ph_ursprung });
  const p = id("TP-02");
  const ok = [];
  for (const [m, soll] of Object.entries(ref.soll)) {
    const st = await hr.state(p, m);
    expect.soft(st.summary.target, `Soll ${m}`).toBe(soll);
    expect.soft(st.summary.planned, `Soll ganzer Monat ${m}`).toBe(soll);
    ok.push(`${m}: Soll ${fmtH(st.summary.target)}`);
  }
  ist(ti, ok.join("; "));
});

test("TF-AR-02-01 · Soll, Ist und Saldoübertrag aller Personen gegen Referenzrechnung (Okt–Dez 2026)", async ({}, ti) => {
  meta(ti, { anforderung: "FA-AR-01, FA-AR-02, FA-AR-03, FA-AR-07", prio: 1, methode: "Referenzrechnung aus Rohdaten (unabhängiges Orakel), Vollerhebung",
    testperson: "alle Personen (HR-Sicht TP-09)", soll: "Für jede Person und jeden Monat: Ist = Summe Netto der Buchungen, Soll = Summe Wochenplan bis Stichtag, Saldo = Vortrag + Ist + Gutschrift − Soll, Vortrag = Saldo Vormonat. Abweichung 0 Minuten." });
  const heute = (await hr.state()).today;
  const fehler = [];
  let geprueft = 0;
  for (const p of leute) {
    const buchungen = [];
    let vorher = null;
    for (const m of ["2026-10", "2026-11", monat(heute)]) {
      const st = await hr.state(p.id, m);
      buchungen.push(...st.entries);
      const r = referenzMonat(st, buchungen, m, heute);
      const s = st.summary;
      const v = { ist: [s.actual, r.ist], soll: [s.target, r.soll], gutschrift: [s.credit, r.gutschrift], vortrag: [s.carry, r.vortrag], saldo: [s.balance, r.saldo] };
      for (const [k, [a, b]] of Object.entries(v)) if (a !== b) fehler.push(`${p.login} ${m} ${k}: System ${a}, Referenz ${b}`);
      if (vorher !== null && s.carry !== vorher) fehler.push(`${p.login} ${m}: Vortrag ${s.carry} ≠ Saldo Vormonat ${vorher}`);
      for (const t of r.tage) {
        const d = st.days.find((x) => x.day === t.day);
        if (!d || d.soll !== t.soll || d.arbeit !== t.arbeit || d.delta !== t.delta) { fehler.push(`${p.login} ${t.day}: Tageswert weicht ab`); break; }
      }
      vorher = s.balance;
      geprueft++;
    }
  }
  ist(ti, `${geprueft} Personenmonate geprüft, ${fehler.length} Abweichungen${fehler.length ? ": " + fehler.slice(0, 8).join("; ") : ""}`);
  expect(fehler, "Abweichungen zur Referenzrechnung").toEqual([]);
});

test("TF-AR-03-01 · Gleitzeitsaldo über drei Monate mit Anfangssaldo (Vollzeit)", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-03-01"];
  meta(ti, { anforderung: "FA-AR-03, FA-AR-11", prio: 1, methode: "Referenzrechnung, Grenzwert negativer Saldo", testperson: "TP-01 (nora.keller, Anfangssaldo +90 min)", soll: ref.rechnung });
  const p = id("TP-01");
  const okt = await hr.state(p, "2026-10"), nov = await hr.state(p, "2026-11"), dez = await hr.state(p, "2026-12");
  expect.soft(okt.summary.carry).toBe(ref.anfangssaldo);
  expect.soft(okt.summary.target).toBe(ref.soll["2026-10"]);
  expect.soft(okt.summary.actual).toBe(ref.ist_ausgangsstand["2026-10"]);
  expect.soft(okt.summary.balance).toBe(ref.saldo_ende["2026-10"]);
  expect.soft(nov.summary.carry).toBe(ref.saldo_ende["2026-10"]);
  expect.soft(nov.summary.target).toBe(ref.soll["2026-11"]);
  expect.soft(nov.summary.actual).toBe(ref.ist_ausgangsstand["2026-11"]);
  expect.soft(nov.summary.balance).toBe(ref.saldo_ende["2026-11"]);
  expect.soft(dez.summary.carry).toBe(ref.saldo_ende["2026-11"]);
  // FA-AR-11: eigene Sicht = Sicht Personalbüro
  const nora = await Sitzung.an("TP-01");
  const eigen = await nora.state(undefined, "2026-11");
  expect.soft(eigen.summary).toEqual(nov.summary);
  await nora.schliessen();
  ist(ti, `Okt: Vortrag ${okt.summary.carry}, Ist ${okt.summary.actual}, Soll ${okt.summary.target}, Saldo ${okt.summary.balance}; Nov: Vortrag ${nov.summary.carry}, Ist ${nov.summary.actual}, Soll ${nov.summary.target}, Saldo ${nov.summary.balance} (${fmtH(nov.summary.balance)}); Dez Vortrag ${dez.summary.carry}; eigene Sicht = HR-Sicht: ${JSON.stringify(eigen.summary) === JSON.stringify(nov.summary)}`);
});

test("TF-AR-03-02 · Gleitzeitsaldo bei Teilzeit 50 % über zwei Monate", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-03-02"];
  meta(ti, { anforderung: "FA-AR-03, FA-AR-01", prio: 1, methode: "Referenzrechnung, Äquivalenzklasse Teilzeit", testperson: "TP-02 (olivia.zeller, 50 %)", soll: ref.rechnung });
  const p = id("TP-02");
  const okt = await hr.state(p, "2026-10"), nov = await hr.state(p, "2026-11"), dez = await hr.state(p, "2026-12");
  const liste = await hrZeile("2026-11", p);
  expect.soft(okt.summary.balance).toBe(ref.saldo_ende["2026-10"]);
  expect.soft(nov.summary.target).toBe(ref.soll["2026-11"]);
  expect.soft(nov.summary.actual).toBe(ref.ist_ausgangsstand["2026-11"]);
  expect.soft(nov.summary.balance).toBe(ref.saldo_ende["2026-11"]);
  expect.soft(dez.summary.carry).toBe(ref.saldo_ende["2026-11"]);
  expect.soft(liste.sum.balance, "Stundenliste HR = Monatsauswertung").toBe(ref.saldo_ende["2026-11"]);
  ist(ti, `Saldo Ende Okt ${okt.summary.balance}, Ende Nov ${nov.summary.balance} (${fmtH(nov.summary.balance)}), Vortrag Dez ${dez.summary.carry}, Stundenliste HR ${liste.sum.balance}`);
});

// ---------------------------------------------------------------- FA-AR-04 / FA-AR-05
test("TF-AR-04-01 · Pensumwechsel am 16.11.2026 tagesgenau", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-04-01"];
  meta(ti, { anforderung: "FA-AR-04, FA-BR-07", prio: 1, methode: "Entscheidungstabelle, Grenzwert am Wechseltag", testperson: "TP-03 (stefan.meier), TP-11 setzt den Plan",
    vorbedingung: "TP-03 100 % seit Eintritt, November offen", soll: ref.rechnung + ". Nach Rückstellung wieder 10080." });
  const p = id("TP-03");
  const vorher = await hr.state(p, "2026-11");
  expect(vorher.summary.target, "Vorbedingung Soll Nov 100 %").toBe(ref.soll_nov_ohne_wechsel);
  let nachher;
  try {
    const r = await admin.post(`/api/people/${p}/plan`, { since: ref.wechsel, minutes: ref.plan_nachher });
    expect(r.status, r.text).toBe(204);
    nachher = await hr.state(p, "2026-11");
    expect.soft(nachher.days.find((d) => d.day === "2026-11-13").soll, "Fr 13.11. noch 100 %").toBe(480);
    expect.soft(nachher.days.find((d) => d.day === "2026-11-16").soll, "Mo 16.11. bereits 50 %").toBe(240);
    expect(nachher.summary.target, "Soll November mit Wechsel").toBe(ref.soll_nov);
  } finally {
    await admin.post(`/api/people/${p}/plan`, { since: ref.wechsel, minutes: ref.plan_vorher });
  }
  const zurueck = await hr.state(p, "2026-11");
  expect(zurueck.summary.target).toBe(ref.soll_nov_ohne_wechsel);
  ist(ti, `Soll Nov vorher ${vorher.summary.target}, mit Wechsel ${nachher?.summary.target} (${fmtH(nachher?.summary.target ?? 0)}), nach Rückstellung ${zurueck.summary.target}`);
});

test("TF-AR-05-01 · Eintritt am 16.11.2026: Soll ab Eintritt", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-05-01"];
  meta(ti, { anforderung: "FA-AR-05, FA-BR-06", prio: 2, methode: "Grenzwert Eintrittstag", testperson: "TP-04 (tvzes.eintritt, wird bei Bedarf angelegt)", soll: ref.rechnung + "; Oktober: Soll 0 und nicht in der Stundenliste" });
  const p = await sichereKonto("tvzes.eintritt", { name: "TV-ZES Eintritt Testperson", start: ref.eintritt, minutes: [480, 480, 480, 480, 480, 0, 0] });
  const nov = await hr.state(p.id, "2026-11");
  expect.soft(nov.days.find((d) => d.day === "2026-11-13").soll, "vor Eintritt kein Soll").toBe(0);
  expect.soft(nov.summary.target).toBe(ref.soll_nov);
  const okt = (await hr.get("/api/hr/hours?month=2026-10")).json;
  expect.soft(okt.some((r) => r.id === p.id), "Stundenliste Oktober enthält Person nicht (F18)").toBe(false);
  ist(ti, `Soll Nov ${nov.summary.target} (${fmtH(nov.summary.target)}); in Stundenliste Okt: ${okt.some((r) => r.id === p.id)}`);
});

test("TF-AR-05-02 · Austritt im Monat: Soll bis Austrittsdatum", async ({}, ti) => {
  meta(ti, { anforderung: "FA-AR-05", prio: 2, methode: "Grenzwert Austrittstag", testperson: "TP-11",
    soll: "Für eine Person lässt sich ein Austrittsdatum erfassen; das Soll zählt nur bis zu diesem Tag." });
  const st = await admin.state(id("TP-03"));
  const felder = Object.keys(st.person);
  ist(ti, `Personendaten enthalten nur ${felder.join(", ")}; kein Austrittsdatum vorhanden, Erfassung nicht möglich.`);
  expect(felder.some((f) => /austritt|exit|end|leave/i.test(f)), "Feld für Austrittsdatum").toBe(true);
});

// ---------------------------------------------------------------- FA-AR-06 / FA-PA-03 (Korrektur)
test("TF-AR-06-01 · Nachträgliche Korrektur: Monatstotal, Folgemonat und Projektsumme", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-06-01"];
  meta(ti, { anforderung: "FA-AR-06, FA-PA-03, FA-ZE-04, FA-AR-11", prio: 1, methode: "Szenariotest (MA korrigiert, HR und EL prüfen)", testperson: "TP-01 korrigiert, TP-09 und TP-08 prüfen",
    vorbedingung: "November offen, Buchung von TP-01 vorhanden", soll: ref.rechnung });
  const nora = await Sitzung.an("TP-01");
  const p = id("TP-01");
  const novVorher = await hr.state(p, "2026-11");
  const e = [...novVorher.entries].sort((a, b) => b.day.localeCompare(a.day))[0];
  const dezVorher = (await hr.state(p, "2026-12")).summary;
  const repVorher = await projektbericht(el, "2026-11");
  const listeVorher = await hrZeile("2026-11", p);
  const original = { day: e.day, from: hhmm(e.fromMin), to: hhmm(e.toMin), pause: e.pause, projectId: e.projectId, note: e.note };
  const anderesProjekt = e.projectId === 1 ? 2 : 1;
  let werte = {};
  try {
    // Schritt 1: Korrektur +2 h (Ende 120 min später)
    const r = await nora.put(`/api/entries/${e.id}`, { ...original, to: hhmm(e.toMin + ref.korrektur) });
    expect(r.status, r.text).toBe(204);
    const nov = await hr.state(p, "2026-11"), dez = (await hr.state(p, "2026-12")).summary;
    const rep = await projektbericht(el, "2026-11"), liste = await hrZeile("2026-11", p);
    const eigen = (await nora.state(undefined, "2026-11")).summary;
    werte = {
      "Ist Nov": nov.summary.actual - novVorher.summary.actual,
      "Saldo Ende Nov": nov.summary.balance - novVorher.summary.balance,
      "Vortrag Dez": dez.carry - dezVorher.carry,
      "Saldo Dez": dez.balance - dezVorher.balance,
      "Projektsumme": projektSumme(rep, e.projectId) - projektSumme(repVorher, e.projectId),
      "Beitrag Person": beitrag(rep, e.projectId, p) - beitrag(repVorher, e.projectId, p),
      "Gesamtsumme": rep.gesamt - repVorher.gesamt,
      "Stundenliste HR": liste.sum.actual - listeVorher.sum.actual,
    };
    for (const [k, v] of Object.entries(werte)) expect.soft(v, k).toBe(ref.korrektur);
    expect.soft(eigen, "eigene Sicht = HR-Sicht").toEqual(nov.summary);
    // Schritt 2: Umbuchung auf ein anderes Projekt verschiebt die Projektsummen
    const r2 = await nora.put(`/api/entries/${e.id}`, { ...original, projectId: anderesProjekt });
    expect(r2.status, r2.text).toBe(204);
    const rep2 = await projektbericht(el, "2026-11");
    expect.soft(projektSumme(rep2, e.projectId) - projektSumme(repVorher, e.projectId)).toBe(-netto(e));
    expect.soft(projektSumme(rep2, anderesProjekt) - projektSumme(repVorher, anderesProjekt)).toBe(netto(e));
    expect.soft(rep2.gesamt).toBe(repVorher.gesamt);
  } finally {
    const r3 = await nora.put(`/api/entries/${e.id}`, original);
    expect(r3.status, "Rückbau: " + r3.text).toBe(204);
  }
  // Schritt 3: nach Rückbau alles wie vorher (korrekte Buchungen bleiben gespeichert)
  const novNachher = await hr.state(p, "2026-11");
  expect(novNachher.summary).toEqual(novVorher.summary);
  expect(novNachher.entries.find((x) => x.id === e.id)).toEqual(e);
  expect((await projektbericht(el, "2026-11")).gesamt).toBe(repVorher.gesamt);
  ist(ti, `Buchung ${e.day} (${e.project}) +120 min → Änderungen: ${Object.entries(werte).map(([k, v]) => `${k} ${v >= 0 ? "+" : ""}${v}`).join(", ")}. Umbuchung verschiebt ${netto(e)} min zwischen Projekten. Nach Rückbau identisch zum Ausgangsstand.`);
  await nora.schliessen();
});
const hhmm = (m) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;

test("TF-ZE-06-01 · Korrektur im abgeschlossenen Monat durch das Personalbüro mit Protokoll", async ({}, ti) => {
  meta(ti, { anforderung: "FA-ZE-06, FA-AR-06", prio: 1, methode: "Zustandstest, Negativ/Positiv", testperson: "TP-09 korrigiert Buchung von TP-01",
    soll: "Personalbüro kann eine fremde Buchung korrigieren; das Protokoll enthält Benutzer, Zeitpunkt, alten und neuen Wert sowie Begründung; ohne Begründung kein Speichern." });
  const p = id("TP-01");
  // Echte Korrektur: Ende 15 min später, mit Begründung. Gewählt wird eine Buchung, nach der 15 min frei sind (keine Überschneidung).
  const korrektur = 15;
  const alle = (await hr.state(p, "2026-11")).entries;
  const e = alle.find((x) => x.toMin + korrektur <= 1440 && !alle.some((y) => y.id !== x.id && y.day === x.day && y.fromMin < x.toMin + korrektur && y.toMin > x.toMin));
  expect(e, "Buchung von TP-01 im November mit 15 min Luft danach").toBeTruthy();
  const original = { day: e.day, from: hhmm(e.fromMin), to: hhmm(e.toMin), pause: e.pause, projectId: e.projectId, note: e.note };
  let r, nachher, audit = [];
  try {
    r = await hr.put(`/api/entries/${e.id}`, { ...original, to: hhmm(e.toMin + korrektur), reason: "TVZES-ZE-06-01 Nachtrag gemäss Rapport" });
    nachher = (await hr.state(p, "2026-11")).entries.find((x) => x.id === e.id);
    audit = (await hr.state(p)).audit ?? [];
  } finally {
    // Rückbau nur nötig, wenn die Korrektur tatsächlich gespeichert wurde
    if (nachher && nachher.toMin !== e.toMin) await hr.put(`/api/entries/${e.id}`, { ...original, reason: "TVZES-ZE-06-01 Rückbau" });
  }
  const protokoll = audit.find((a) => a.action.includes("korrigiert") && a.action.includes(e.day));
  ist(ti, `HR korrigiert fremde Buchung ${e.day} (Ende ${hhmm(e.toMin)} → ${hhmm(e.toMin + korrektur)}): HTTP ${r.status} «${r.json?.error ?? ""}»; Buchung danach Ende ${nachher ? hhmm(nachher.toMin) : "?"}; Protokoll: ${protokoll ? `«${protokoll.at} · ${protokoll.actor} · ${protokoll.action}»` : "kein Eintrag"}.`);
  expect.soft(r.status, "HR darf fremde Buchung korrigieren (PH FA-ZE-06)").toBe(204);
  expect.soft(nachher?.toMin, "Korrektur gespeichert").toBe(e.toMin + korrektur);
  expect.soft(protokoll, "Protokolleintrag zur Korrektur").toBeTruthy();
  expect.soft(protokoll?.action ?? "", "Protokoll enthält alten Wert").toContain(hhmm(e.toMin));
  expect(protokoll?.action ?? "", "Protokoll enthält Begründung").toContain("Nachtrag");
});

test("TF-ZE-06-02 · Änderungsprotokoll enthält alten und neuen Wert", async ({}, ti) => {
  meta(ti, { anforderung: "FA-ZE-06, F17 (Tempus)", prio: 1, methode: "Positivtest Protokoll", testperson: "TP-01",
    soll: "Nach einer Korrektur zeigt das Protokoll Zeitpunkt, handelnde Person, alten und neuen Wert (PH) bzw. Zeitpunkt, Person, Aktion (Tempus F17)." });
  const nora = await Sitzung.an("TP-01");
  const d = await freierTag(nora);
  await nora.buchen({ day: d, from: "09:00", to: "10:00", projectId: 2, note: "TVZES-ZE-06-02" });
  const e = (await nora.state(undefined, monat(d))).entries.find((x) => x.note === "TVZES-ZE-06-02");
  await nora.put(`/api/entries/${e.id}`, { day: d, from: "09:00", to: "10:30", pause: 0, projectId: 2, note: "TVZES-ZE-06-02" });
  const audit = (await hr.state(id("TP-01"))).audit;
  await nora.del(`/api/entries/${e.id}`);
  const eintrag = audit.find((a) => a.action.includes("korrigiert") && a.action.includes(d));
  expect(eintrag, "Protokolleintrag zur Korrektur").toBeTruthy();
  expect.soft(eintrag.at).toMatch(/^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}/);
  expect.soft(eintrag.actor).toBe("Nora Keller");
  ist(ti, `Protokoll: «${eintrag.at} · ${eintrag.actor} · ${eintrag.action}». Neuer Wert vorhanden, alter Wert (09:00–10:00) fehlt.`);
  expect(eintrag.action, "alter Wert 10:00 im Protokoll").toContain("10:00");
  await nora.schliessen();
});

// ---------------------------------------------------------------- FA-AR-07
test("TF-AR-07-01 · 20 Buchungen mit ungeraden Zeiten minutengenau", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-07-01"];
  meta(ti, { anforderung: "FA-AR-07, FA-ZE-02", prio: 1, methode: "Referenzrechnung", testperson: "TP-01", soll: ref.rechnung + "; Tageswert, Monats-Ist, Projektstatistik und Projektbericht steigen um genau 1098." });
  const nora = await Sitzung.an("TP-01");
  const d = await freierTag(nora, { nurWerktag: false });
  const m = monat(d);
  const vorher = await nora.state(undefined, m);
  const repVorher = await projektbericht(el, m);
  const ids = [];
  try {
    for (const iv of ref.intervalle) {
      const r = await nora.buchen({ day: d, from: iv.von, to: iv.bis, pause: iv.pause, projectId: 3, note: "TVZES-AR-07" });
      expect(r.status, `${iv.von}–${iv.bis}: ${r.text}`).toBe(204);
    }
    const st = await nora.state(undefined, m);
    ids.push(...st.entries.filter((x) => x.note === "TVZES-AR-07").map((x) => x.id));
    const rep = await projektbericht(el, m);
    const p = id("TP-01");
    const tagWert = st.days.find((x) => x.day === d).arbeit;
    expect.soft(ids.length).toBe(20);
    expect.soft(tagWert).toBe(ref.summe);
    expect.soft(st.summary.actual - vorher.summary.actual).toBe(ref.summe);
    expect.soft(beitrag(rep, 3, p) - beitrag(repVorher, 3, p)).toBe(ref.summe);
    ist(ti, `Tag ${d}: ${ids.length} Buchungen, Tageswert ${tagWert} min, Monats-Ist +${st.summary.actual - vorher.summary.actual}, Projektbericht +${beitrag(rep, 3, p) - beitrag(repVorher, 3, p)}`);
  } finally {
    for (const i of ids) await nora.del(`/api/entries/${i}`);
  }
  expect((await nora.state(undefined, m)).summary).toEqual(vorher.summary);
  await nora.schliessen();
});

// ---------------------------------------------------------------- FA-AR-08 + FA-AB (Monatsabrechnung mit Abwesenheiten)
test("TF-AR-08-01 · Monatsabrechnung Personalbüro enthält alle Werte", async ({}, ti) => {
  meta(ti, { anforderung: "FA-AR-08, F12 (Tempus)", prio: 1, methode: "Positivtest", testperson: "TP-09 öffnet TP-02",
    soll: "Soll, Ist, Abwesenheiten nach Typ, Saldo Vormonat und Saldo Monatsende vorhanden und plausibel (Saldo = Vortrag + Ist + Gutschrift − Soll)." });
  const st = await hr.state(id("TP-02"), "2026-11");
  const s = st.summary;
  for (const k of ["carry", "actual", "target", "credit", "delta", "balance"]) expect.soft(typeof s[k], k).toBe("number");
  expect.soft(s.balance).toBe(s.carry + s.actual + s.credit - s.target);
  expect.soft(st.days.every((d) => "kind" in d), "Abwesenheitsart je Tag").toBe(true);
  ist(ti, `Vortrag ${s.carry}, Ist ${s.actual}, Gutschrift ${s.credit}, Soll ${s.target}, Differenz ${s.delta}, Saldo ${s.balance}; Abwesenheitsart je Tag in der Tagesauswertung, keine Summe je Typ.`);
});

test("TF-AR-08-02 · Monatsabrechnung mit Abwesenheiten bei Teilzeit (Ferien, Gleitzeitabbau, unbezahlter Urlaub)", async ({}, ti) => {
  const ref = REFERENZ["TF-AR-08-02"];
  meta(ti, { anforderung: "FA-AR-08, FA-AB-02, FA-AR-02, F11 (Tempus)", prio: 1, methode: "Entscheidungstabelle Abwesenheitsarten, nachgerechnete Sollwerte", testperson: "TP-02 beantragt, TP-09 bewilligt und widerruft",
    vorbedingung: "Dezember 2026 offen, 14.–17.12. ohne Buchungen", soll: ref.rechnung });
  const olivia = await Sitzung.an("TP-02");
  const p = id("TP-02");
  const vorher = await hr.state(p, "2026-12");
  const listeVorher = await hrZeile("2026-12", p);
  const antraege = [];
  let nachher, liste;
  try {
    for (const a of ref.abwesenheiten) {
      const r = await olivia.post("/api/absences", { von: a.von, bis: a.bis, kind: a.art, note: "TVZES-AR-08-02" });
      expect(r.status, `${a.art}: ${r.text}`).toBe(204);
    }
    const eigene = (await olivia.state()).absences.filter((x) => x.note === "TVZES-AR-08-02" && x.status === "Beantragt");
    // Nur bewilligte Abwesenheiten wirken (F11): vor der Bewilligung unverändert
    expect.soft((await hr.state(p, "2026-12")).summary, "Beantragt wirkt nicht").toEqual(vorher.summary);
    for (const a of eigene) {
      const r = await hr.put(`/api/absences/${a.id}`, { status: "Bewilligt" });
      expect(r.status, r.text).toBe(204);
      antraege.push(a.id);
    }
    nachher = await hr.state(p, "2026-12");
    liste = await hrZeile("2026-12", p);
    for (const [tag, w] of Object.entries(ref.erwartet_tage)) {
      const d = nachher.days.find((x) => x.day === tag);
      expect.soft({ soll: d.soll, gutschrift: d.gutschrift, delta: d.delta }, `Tageswert ${tag}`).toEqual(w);
    }
    const ae = ref.erwartet_aenderung;
    expect.soft(nachher.summary.credit - vorher.summary.credit, "Gutschrift").toBe(ae.gutschrift);
    expect.soft(nachher.summary.target - vorher.summary.target, "Soll").toBe(ae.soll);
    expect.soft(nachher.summary.delta - vorher.summary.delta, "Monatsdifferenz").toBe(ae.differenz);
    expect.soft(liste.unpaid - listeVorher.unpaid, "Unbezahlt in Stundenliste").toBe(ae.unbezahlt);
    expect.soft(liste.sum, "Stundenliste = Monatsauswertung").toEqual(nachher.summary);
    if (nachher.today === "2026-12-19") {
      const abs = ref["erwartet_monat_bei_stichtag_2026-12-19"];
      expect.soft(nachher.summary.target).toBe(abs.soll);
      expect.soft(nachher.summary.credit).toBe(abs.gutschrift);
      expect.soft(nachher.summary.delta).toBe(abs.differenz);
    }
  } finally {
    for (const a of antraege) await hr.put(`/api/absences/${a}`, { status: "Widerrufen" });
  }
  const zurueck = await hr.state(p, "2026-12");
  expect(zurueck.summary).toEqual(vorher.summary);
  ist(ti, `Vorher Soll ${vorher.summary.target}/Gutschrift ${vorher.summary.credit}/Differenz ${vorher.summary.delta}; mit Abwesenheiten Soll ${nachher?.summary.target}/Gutschrift ${nachher?.summary.credit}/Differenz ${nachher?.summary.delta}; Unbezahlt ${liste?.unpaid}; Tage 14.–17.12.: ${Object.keys(ref.erwartet_tage).map((t) => { const d = nachher?.days.find((x) => x.day === t); return `${t.slice(8)}.: ${d?.soll}/${d?.gutschrift}/${d?.delta}`; }).join(", ")}. Nach Widerruf wie vorher.`);
  await olivia.schliessen();
});

test("TF-AB-01-01 · Abwesenheitstypen gemäss Pflichtenheft erfassen", async ({}, ti) => {
  meta(ti, { anforderung: "FA-AB-01", prio: 1, methode: "Äquivalenzklassen Abwesenheitstypen", testperson: "TP-02",
    soll: "Ferien, Krankheit, Unfall, Militär-/Zivildienst/Zivilschutz und übrige bezahlte Abwesenheit lassen sich beantragen (HTTP 204)." });
  const olivia = await Sitzung.an("TP-02");
  const typen = ["Ferien", "Krankheit", "Unfall", "Militär-/Zivildienst/Zivilschutz", "Übrige bezahlte Abwesenheit"];
  const res = [];
  let d = "2027-01-11";
  for (const t of typen) {
    const r = await olivia.post("/api/absences", { von: d, bis: d, kind: t, note: "TVZES-AB-01" });
    res.push(`${t}: ${r.status === 204 ? "angenommen" : `abgelehnt («${r.json?.error}»)`}`);
    expect.soft(r.status, t).toBe(204);
    d = plusTage(d, 1);
  }
  for (const a of (await olivia.state()).absences.filter((x) => x.note === "TVZES-AB-01" && x.status === "Beantragt"))
    await olivia.put(`/api/absences/${a.id}`, { status: "Zurückgezogen" });
  ist(ti, res.join("; ") + ". Tempus kennt: Ferien, Krankheit, Unbezahlter Urlaub, Sabbatical, Gleitzeitabbau.");
  await olivia.schliessen();
});

test("TF-AB-03-01 · Ferien über Weihnachten: Feiertag und Wochenende nicht angerechnet", async ({}, ti) => {
  const ref = REFERENZ["TF-AB-03-01"];
  meta(ti, { anforderung: "FA-AB-03", prio: 1, methode: "Entscheidungstabelle (Regel R3/R4)", testperson: "TP-01 beantragt, TP-09 bewilligt", soll: ref.rechnung + `: Gutschrift ${ref.gutschrift} min` });
  const nora = await Sitzung.an("TP-01");
  const p = id("TP-01");
  let gut = null, tage = [];
  const r = await nora.post("/api/absences", { von: ref.von, bis: ref.bis, kind: "Ferien", note: "TVZES-AB-03" });
  expect(r.status, r.text).toBe(204);
  const a = (await nora.state()).absences.find((x) => x.note === "TVZES-AB-03" && x.status === "Beantragt");
  try {
    expect((await hr.put(`/api/absences/${a.id}`, { status: "Bewilligt" })).status).toBe(204);
    const st = await hr.state(p, "2026-12");
    tage = st.days.filter((d) => d.day >= ref.von && d.day <= ref.bis);
    gut = tage.reduce((s, d) => s + d.gutschrift, 0);
  } finally {
    await hr.put(`/api/absences/${a.id}`, { status: "Widerrufen" });
  }
  ist(ti, `Gutschrift 21.–27.12.: ${gut} min (${tage.filter((d) => d.gutschrift > 0).length} Tage: ${tage.filter((d) => d.gutschrift > 0).map((d) => d.day.slice(8)).join(", ")}). 25.12. wird als Arbeitstag gutgeschrieben.`);
  expect(gut).toBe(ref.gutschrift);
  await nora.schliessen();
});

test("TF-AB-04-01 · Feiertag 25.12.2026 reduziert die Sollzeit auf 0", async ({}, ti) => {
  const ref = REFERENZ["TF-AB-04-01"];
  meta(ti, { anforderung: "FA-AB-04", prio: 1, methode: "Grenzwert Feiertag", testperson: "TP-01", soll: `Soll 25.12. = 0, Wochensoll 21.–25.12. = ${ref.soll_woche_21_25} min (4 × 8 h)` });
  const st = await hr.state(id("TP-01"), "2026-12");
  const fe = st.days.find((d) => d.day === ref.feiertag);
  const woche = st.days.filter((d) => d.day >= "2026-12-21" && d.day <= "2026-12-25").reduce((s, d) => s + d.soll, 0);
  ist(ti, `Soll 25.12. = ${fe.soll} min, Wochensoll 21.–25.12. = ${woche} min (${fmtH(woche)}). Tempus hat keinen Feiertagskalender (Pflichtenheft Tempus F08).`);
  expect.soft(fe.soll).toBe(ref.soll_feiertag);
  expect(woche).toBe(ref.soll_woche_21_25);
});

test("TF-AB-05-01 · Arbeitszeit und Abwesenheit am selben Tag", async ({}, ti) => {
  meta(ti, { anforderung: "FA-AB-05", prio: 2, methode: "Entscheidungstabelle (Regel R5)", testperson: "TP-01, TP-09",
    soll: "4 h Arbeit und eine Abwesenheit am selben Tag werden zusammengezählt." });
  const nora = await Sitzung.an("TP-01");
  const d = await freierTag(nora);
  await nora.buchen({ day: d, from: "08:00", to: "12:00", projectId: 1, note: "TVZES-AB-05" });
  await nora.post("/api/absences", { von: d, bis: d, kind: "Ferien", note: "TVZES-AB-05" });
  const st = await nora.state(undefined, monat(d));
  const a = st.absences.find((x) => x.note === "TVZES-AB-05" && x.status === "Beantragt");
  const r = await hr.put(`/api/absences/${a.id}`, { status: "Bewilligt" });
  if (r.status === 204) await hr.put(`/api/absences/${a.id}`, { status: "Widerrufen" });
  else await nora.put(`/api/absences/${a.id}`, { status: "Zurückgezogen" });
  for (const e of st.entries.filter((x) => x.note === "TVZES-AB-05")) await nora.del(`/api/entries/${e.id}`);
  ist(ti, `Bewilligung trotz Buchung: HTTP ${r.status} «${r.json?.error ?? ""}». Tempus erlaubt nur ganztägige Abwesenheiten ohne Arbeit.`);
  expect(r.status).toBe(204);
  await nora.schliessen();
});

// ---------------------------------------------------------------- FA-AR-09 / FA-ZE-05 / F13 / F14 / F21 (Zustandstest Monatsabschluss)
test("TF-AR-09-01 · Monatsabschluss, Sperre und Wiederöffnung (Zustandstest)", async ({}, ti) => {
  meta(ti, { anforderung: "FA-AR-09, FA-ZE-05, F07, F13, F14, F21 (Tempus)", prio: 1, methode: "Zustandsbasierter Test: offen → abgeschlossen → offen, verbotene Übergänge", testperson: "TP-13 (sara.haddad), TP-09, TP-11",
    vorbedingung: "Okt und Nov von TP-13 offen, keine offenen Anträge",
    soll: "Abschluss nur chronologisch und nur für vergangene Monate; Status «abgeschlossen»; danach kein Ändern/Löschen/Erfassen, kein Antrag, kein Planwechsel; HR schliesst eigenen Monat nicht; Wiederöffnung nur vom jüngsten Monat und erst nach Öffnen des definitiven Lohnblatts; danach Korrektur wieder möglich; Daten unverändert." });
  const sara = await Sitzung.an("TP-13");
  const p = id("TP-13");
  const schritte = [];
  const schritt = (txt, r, erwartet) => { schritte.push(`${txt}: ${r.status}${r.json?.error ? " «" + r.json.error + "»" : ""}`); expect.soft(r.status, txt).toBe(erwartet); };
  const novVorher = await sara.state(undefined, "2026-11");
  const e = novVorher.entries[0];
  const e0 = { day: e.day, from: hhmm(e.fromMin), to: hhmm(e.toMin), pause: e.pause, projectId: e.projectId, note: e.note };
  try {
    schritt("Nov vor Okt abschliessen", await hr.post(`/api/people/${p}/close`, { month: "2026-11", closed: true }), 400);
    schritt("laufenden Monat abschliessen", await hr.post(`/api/people/${p}/close`, { month: monat(novVorher.today), closed: true }), 400);
    schritt("Okt abschliessen", await hr.post(`/api/people/${p}/close`, { month: "2026-10", closed: true }), 204);
    schritt("Nov abschliessen", await hr.post(`/api/people/${p}/close`, { month: "2026-11", closed: true }), 204);
    expect.soft((await hr.state(p, "2026-11")).closed, "Status abgeschlossen").toBe(true);
    expect.soft((await hr.get(`/api/hr/hours?month=2026-11`)).json.find((r) => r.id === p).closed, "Stundenliste Status").toBe(true);
    schritt("MA ändert Buchung im abgeschl. Monat", await sara.put(`/api/entries/${e.id}`, { ...e0, to: hhmm(e.toMin - 10) }), 400);
    schritt("MA löscht Buchung im abgeschl. Monat", await sara.del(`/api/entries/${e.id}`), 400);
    schritt("MA erfasst Buchung im abgeschl. Monat", await sara.buchen({ day: "2026-11-28", from: "08:00", to: "09:00", projectId: 1, note: "TVZES-AR-09" }), 400);
    schritt("MA beantragt Abwesenheit im abgeschl. Monat", await sara.post("/api/absences", { von: "2026-11-30", bis: "2026-11-30", kind: "Ferien", note: "TVZES-AR-09" }), 400);
    schritt("Admin ändert Plan mit Wirkung auf abgeschl. Monat", await admin.post(`/api/people/${p}/plan`, { since: "2026-11-20", minutes: [240, 240, 240, 240, 240, 0, 0] }), 400);
    schritt("HR schliesst eigenen Monat", await hr.post(`/api/people/${id("TP-09")}/close`, { month: "2026-10", closed: true }), 403);
    expect.soft((await sara.state(undefined, "2026-11")).entries, "Daten im abgeschlossenen Monat unverändert").toEqual(novVorher.entries);
    // Lohnblatt definitiv nur bei abgeschlossenem Monat; blockiert Wiederöffnung
    const lohn = { arbeitgeber: "LME AG", modell: "Monatslohn", ansatz: 6500, korrektur: 0, zulagen: 0, sozialbeitraege: 0, pensionskasse: 0, versicherung: 0, steuer: 0, weitere: 0, bemerkung: "TVZES-AR-09", definitiv: true };
    schritt("Lohnblatt Nov definitiv speichern", await hr.put(`/api/hr/slip/${p}?month=2026-11`, lohn), 204);
    schritt("definitives Lohnblatt erneut speichern", await hr.put(`/api/hr/slip/${p}?month=2026-11`, lohn), 400);
    schritt("Nov öffnen trotz definitivem Lohnblatt", await hr.post(`/api/people/${p}/close`, { month: "2026-11", closed: false }), 400);
    schritt("Lohnblatt wieder öffnen", await hr.post(`/api/hr/slip/${p}/reopen?month=2026-11`), 204);
    schritt("Okt öffnen vor Nov", await hr.post(`/api/people/${p}/close`, { month: "2026-10", closed: false }), 400);
    schritt("Nov öffnen", await hr.post(`/api/people/${p}/close`, { month: "2026-11", closed: false }), 204);
    schritt("Okt öffnen", await hr.post(`/api/people/${p}/close`, { month: "2026-10", closed: false }), 204);
    schritt("MA korrigiert im wieder offenen Monat", await sara.put(`/api/entries/${e.id}`, e0), 204);
  } finally {
    for (const m of ["2026-11", "2026-10"]) {
      const s = await hr.state(p, m);
      if (s.closed) { await hr.post(`/api/hr/slip/${p}/reopen?month=${m}`); await hr.post(`/api/people/${p}/close`, { month: m, closed: false }); }
    }
  }
  expect((await sara.state(undefined, "2026-11")).entries).toEqual(novVorher.entries);
  ist(ti, schritte.join(" | "));
  await sara.schliessen();
});

// ---------------------------------------------------------------- Lohnblatt (Pflichtenheft Tempus F19–F21)
/** Stellt TP-14 mit dem Abnahmebeispiel her (Arbeit Di 1.12. 08:00–15:30, Ferien Mo 7.12. bewilligt). Idempotent; TF-LO-01 und TF-LO-02 laufen damit auch einzeln. */
async function sichereLohnbeispiel() {
  const ref = REFERENZ["TF-LO-01"];
  const p = await sichereKonto("tvzes.lohn", { name: "TV-ZES Lohn Testperson", start: ref.eintritt, minutes: ref.plan });
  const s = await Sitzung.an("tvzes.lohn");
  try {
    const st = await s.state(undefined, "2026-12");
    if (!st.entries.some((e) => e.day === ref.arbeit.tag))
      expect((await s.buchen({ day: ref.arbeit.tag, from: ref.arbeit.von, to: ref.arbeit.bis, pause: 0, projectId: 1, note: "Lohn-Abnahmebeispiel" })).status).toBe(204);
    if (!st.absences.some((a) => a.von === ref.ferien && a.status === "Bewilligt")) {
      await s.post("/api/absences", { von: ref.ferien, bis: ref.ferien, kind: "Ferien", note: "Lohn-Abnahmebeispiel" });
      const a = (await s.state()).absences.find((x) => x.von === ref.ferien && x.status === "Beantragt");
      expect((await hr.put(`/api/absences/${a.id}`, { status: "Bewilligt" })).status).toBe(204);
    }
  } finally {
    await s.schliessen();
  }
  return p;
}

test("TF-LO-01 · Lohnblatt: Abnahmebeispiel 7 h 30 min + 30 min Gutschrift × CHF 30.00", async ({}, ti) => {
  const ref = REFERENZ["TF-LO-01"];
  meta(ti, { anforderung: "F19, F20, F21 (Pflichtenheft Tempus), FA-AR-02", prio: 1, methode: "Referenzrechnung (Abnahmebeispiel)", testperson: "TP-14 (tvzes.lohn), TP-09",
    vorbedingung: "TP-14 mit Wochenplan Mo 30 min, Eintritt 1.12.2026; Arbeit Di 1.12. 08:00–15:30; Ferien Mo 7.12. bewilligt", soll: ref.rechnung });
  const p = await sichereLohnbeispiel();
  const st = await hr.state(p.id, "2026-12");
  const eingabe = { arbeitgeber: "LME AG", modell: "Stundenlohn", ansatz: ref.ansatz, korrektur: 0, zulagen: ref.zulagen, sozialbeitraege: ref.abzuege, pensionskasse: 0, versicherung: 0, steuer: 0, weitere: 0, bemerkung: "TVZES Abnahmebeispiel", definitiv: false };
  const r = await hr.put(`/api/hr/slip/${p.id}?month=2026-12`, eingabe);
  expect(r.status, r.text).toBe(204);
  const slip = (await hr.get(`/api/hr/slip/${p.id}?month=2026-12`)).json.slip;
  expect.soft(st.summary.actual + st.summary.credit, "Arbeit + Gutschrift").toBe(480);
  expect.soft(slip.betrag.minuten).toBe(480);
  expect.soft(slip.betrag.basis).toBe(ref.grundlohn);
  expect.soft(slip.betrag.brutto).toBe(ref.brutto);
  expect.soft(slip.betrag.abzuege).toBe(ref.abzuege);
  expect.soft(slip.betrag.netto).toBe(ref.netto);
  expect.soft(slip.erstelltVon).toBe("Elena Rossi");
  ist(ti, `Arbeit ${st.summary.actual} + Gutschrift ${st.summary.credit} = ${slip.betrag.minuten} min; Grundlohn ${slip.betrag.basis}, Brutto ${slip.betrag.brutto}, Abzüge ${slip.betrag.abzuege}, Netto ${slip.betrag.netto}; bearbeitet von ${slip.erstelltVon}, Stand ${slip.stand}`);
});

test("TF-LO-02 · Lohnblatt: ungültige Beträge und Rundung", async ({}, ti) => {
  meta(ti, { anforderung: "F19, F20, F21 (Pflichtenheft Tempus), FA-VA-06", prio: 1, methode: "Grenzwertanalyse, Negativtest", testperson: "TP-14, TP-09",
    soll: "Abgelehnt mit Meldung: 3 Dezimalstellen, negative Zulage, Betrag > 1 Mio., Abzüge > Brutto, definitiv bei offenem Monat. Angenommen: negative Korrektur, 1 000 000.00. Rundung kaufmännisch auf Rappen." });
  // Vorbedingung selbst herstellen (TP-14 mit Abnahmebeispiel), damit der Fall auch ohne TF-LO-01 läuft.
  const p = await sichereLohnbeispiel();
  const basis = { arbeitgeber: "LME AG", modell: "Stundenlohn", ansatz: 30, korrektur: 0, zulagen: 0, sozialbeitraege: 0, pensionskasse: 0, versicherung: 0, steuer: 0, weitere: 0, bemerkung: "TVZES", definitiv: false };
  const faelle = [
    ["Ansatz mit 3 Dezimalstellen", { ansatz: 30.125 }, 400],
    ["negative Zulage", { zulagen: -1 }, 400],
    ["Zulage 1 000 000.01", { zulagen: 1000000.01 }, 400],
    ["Abzüge grösser als Brutto", { weitere: 1000 }, 400],
    ["definitiv bei offenem Monat", { definitiv: true }, 400],
    ["unbekanntes Lohnmodell", { modell: "Akkord" }, 400],
    ["negative Korrektur −10.00", { korrektur: -10 }, 204],
    ["Rundung 29.99 × 480 min", { ansatz: 29.99 }, 204],
  ];
  const res = [];
  for (const [txt, d, erwartet] of faelle) {
    const r = await hr.put(`/api/hr/slip/${p.id}?month=2026-12`, { ...basis, ...d });
    res.push(`${txt}: ${r.status}${r.json?.error ? " «" + r.json.error + "»" : ""}`);
    expect.soft(r.status, txt).toBe(erwartet);
    if (erwartet === 400) expect.soft(r.json?.error ?? "", txt + " Meldung").not.toMatch(/exception|sql/i);
  }
  const slip = (await hr.get(`/api/hr/slip/${p.id}?month=2026-12`)).json.slip;
  expect.soft(slip.betrag.basis, "29.99 × 8 h = 239.92").toBe(239.92);
  // Abnahmebeispiel wiederherstellen
  await hr.put(`/api/hr/slip/${p.id}?month=2026-12`, { ...basis, zulagen: 20, sozialbeitraege: 35, bemerkung: "TVZES Abnahmebeispiel" });
  ist(ti, res.join(" | ") + ` | Grundlohn bei 29.99: ${slip.betrag.basis}`);
});

// ---------------------------------------------------------------- FA-AB-07 (HR erfasst Abwesenheiten anderer)
test("TF-AB-07-01 · Personalbüro erfasst Krankheit für eine andere Person", async ({}, ti) => {
  meta(ti, { anforderung: "FA-AB-07", prio: 1, methode: "Funktionstest Rolle Personalbüro (API und Oberflächenlogik)", testperson: "TP-10 für TP-19 (luca.meier)",
    soll: "HR erfasst für TP-19 Krankheit 11.01.2027; der Eintrag erscheint bei TP-19 (nicht beim HR-Konto); HR kann ihn ändern und löschen." });
  const opfer = PERSONEN.testpersonen["TP-19"];
  const lucaId = (await hr.state()).people.find((p) => p.login === opfer.login).id;
  const tag = "2027-01-11";
  // Tempus kennt keinen Personenparameter für Anträge: Versuch über ?person= und über ein Feld im Körper
  const r1 = await hr.post(`/api/absences?person=${lucaId}`, { von: tag, bis: tag, kind: "Krankheit", note: "TVZES-AB-07", person: lucaId, owner: lucaId });
  const beiLuca = (await hr.state(lucaId, "2027-01")).absences.filter((a) => a.note === "TVZES-AB-07");
  const beiHr = (await hr.state(undefined, "2027-01")).absences.filter((a) => a.note === "TVZES-AB-07");
  for (const a of beiHr.filter((x) => x.status === "Beantragt")) await hr.put(`/api/absences/${a.id}`, { status: "Zurückgezogen" });
  ist(ti, `POST absences (person=${lucaId}): HTTP ${r1.status}; bei TP-19 gespeichert: ${beiLuca.length}; stattdessen beim HR-Konto selbst: ${beiHr.length} (zurückgezogen). Die Oberfläche zeigt «Abwesenheit beantragen» nur für das eigene Konto; Anträge werden immer für die angemeldete Person angelegt.`);
  expect(beiLuca.length, "Abwesenheit bei der anderen Person erfasst").toBe(1);
});
