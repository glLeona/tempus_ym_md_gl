// TB-4 Last und Datenintegrität (PH NFA-LE-01..03, NFA-ZU-01/02; TK Kap. 4.4/5.4)
// Ersatz für JMeter (auf dem Testrechner ist kein Java vorhanden): gleiches Lastprofil als Node-Skript.
//
//   node last/lasttest.mjs gleichzeitig        50 Benutzer buchen gleichzeitig je 10 Einträge (= 500) + Wettlauf-Test
//   node last/lasttest.mjs auswertung          Auswertungen (HR-Stundenliste, Projektauswertung) unter paralleler Abfrage
//   node last/lasttest.mjs dauer [--minuten=60] Dauerlast 50 Benutzer: Übersicht laden, buchen, löschen mit Denkzeit
//   node last/lasttest.mjs kurz                 alle drei Phasen, Dauerlast nur 5 Minuten (Rauchtest)
//
// Alle erzeugten Daten tragen die Notiz «TVZES-LAST» und werden am Ende wieder gelöscht.
import fs from "node:fs";
import path from "node:path";
import { Sitzung, ROOT, REFERENZ, login, monat } from "../lib/tempus.js";

const KONTEN = JSON.parse(fs.readFileSync(path.join(ROOT, "testdaten", "lastkonten.json"), "utf8"));
const LOGINS = (Array.isArray(KONTEN) ? KONTEN : KONTEN.konten).map((k) => (typeof k === "string" ? k : k.login));
const ZIEL = REFERENZ["TB-4"] ?? {};
const P95_MS = ZIEL.p95_ms ?? 2000, FEHLER_MAX = (ZIEL.fehlerquote_max ?? 0.01) * 100, AUSWERTUNG_MS = ZIEL.auswertung_max_ms ?? 5000;
const OUT = process.env.TVZES_OUT || path.join(ROOT, "ergebnisse");
fs.mkdirSync(OUT, { recursive: true });
const NOTIZ = "TVZES-LAST";
const TAG_GLEICHZEITIG = "2026-12-13", TAG_WETTLAUF = "2026-12-12", TAG_DAUER = "2026-12-06"; // Wochenenden ohne Bestandsbuchungen
const arg = (n, d) => (process.argv.find((a) => a.startsWith(`--${n}=`))?.split("=")[1] ?? d);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const hh = (m) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;

function stat(werte) {
  const v = [...werte].sort((a, b) => a - b);
  const q = (p) => (v.length ? v[Math.min(v.length - 1, Math.ceil((p / 100) * v.length) - 1)] : null);
  return { n: v.length, min: v[0] ?? null, median: q(50), p95: q(95), max: v.at(-1) ?? null, mittel: v.length ? Math.round(v.reduce((a, b) => a + b, 0) / v.length) : null };
}
const r0 = (o) => JSON.parse(JSON.stringify(o, (k, x) => (typeof x === "number" ? Math.round(x) : x)));

async function alleAnmelden() {
  const t0 = performance.now();
  const sitzungen = await Promise.all(LOGINS.map((l) => Sitzung.an(l).catch((e) => ({ fehler: e.message, login: l }))));
  const fehler = sitzungen.filter((s) => s.fehler);
  return { sitzungen: sitzungen.filter((s) => !s.fehler), fehler, ms: performance.now() - t0 };
}
async function aufraeumen(sitzungen, tage) {
  let n = 0;
  for (const s of sitzungen) for (const t of tage) {
    const st = await s.state(undefined, monat(t));
    for (const e of st.entries.filter((e) => e.note.startsWith(NOTIZ))) { await s.del(`/api/entries/${e.id}`); n++; }
  }
  return n;
}

// ---------------- Phase 1: gleichzeitige Erfassung ----------------
async function gleichzeitig() {
  const { sitzungen, fehler: anmeldefehler, ms: anmeldeMs } = await alleAnmelden();
  await aufraeumen(sitzungen, [TAG_GLEICHZEITIG, TAG_WETTLAUF]);
  const zeiten = [], fehler = [];
  const t0 = performance.now();
  // alle 50 Benutzer gleichzeitig, jeder sendet seine 10 Einträge ebenfalls gleichzeitig
  await Promise.all(sitzungen.map((s, ui) => Promise.all(Array.from({ length: 10 }, async (_, i) => {
    const von = 7 * 60 + i * 50;
    const r = await s.buchen({ day: TAG_GLEICHZEITIG, from: hh(von), to: hh(von + 45), projectId: 1, note: `${NOTIZ} ${ui}-${i}` }).catch((e) => ({ status: 0, text: e.message, ms: 0 }));
    zeiten.push(r.ms);
    if (r.status !== 200 && r.status !== 201 && r.status !== 204) fehler.push(`${s.login} #${i}: HTTP ${r.status} ${r.text?.slice(0, 120)}`);
  }))));
  const dauer = performance.now() - t0;
  // Integrität: jede Person hat genau ihre 10 Einträge, Werte unverändert
  let gespeichert = 0, falsch = 0, fremd = 0;
  for (const [ui, s] of sitzungen.entries()) {
    const e = (await s.state(undefined, monat(TAG_GLEICHZEITIG))).entries.filter((x) => x.day === TAG_GLEICHZEITIG && x.note.startsWith(NOTIZ));
    gespeichert += e.length;
    for (const x of e) {
      const [u, i] = x.note.slice(NOTIZ.length + 1).split("-").map(Number);
      if (u !== ui) fremd++;
      else if (x.fromMin !== 420 + i * 50 || x.toMin !== 465 + i * 50) falsch++;
    }
  }
  // Wettlauf: 10 gleichzeitige, sich überschneidende Buchungen derselben Person
  const w = sitzungen[0];
  const wr = await Promise.all(Array.from({ length: 10 }, (_, i) => w.buchen({ day: TAG_WETTLAUF, from: "09:00", to: "10:00", projectId: 1, note: `${NOTIZ} Wettlauf ${i}` })));
  const wGespeichert = (await w.state(undefined, monat(TAG_WETTLAUF))).entries.filter((x) => x.day === TAG_WETTLAUF && x.note.startsWith(NOTIZ)).length;
  const geloescht = await aufraeumen(sitzungen, [TAG_GLEICHZEITIG, TAG_WETTLAUF]);
  await Promise.all(sitzungen.map((s) => s.abmelden().catch(() => {})));
  const soll = sitzungen.length * 10;
  const erg = {
    phase: "gleichzeitig", zeitpunkt: new Date().toISOString(), benutzer: sitzungen.length, anmeldefehler, anmeldungAlleMs: anmeldeMs,
    gesendet: soll, fehler: fehler.length, fehlerBeispiele: fehler.slice(0, 5), gespeichert, falscheWerte: falsch, fremdeZuordnung: fremd,
    antwortzeitenMs: stat(zeiten), gesamtdauerMs: dauer,
    wettlauf: { anfragen: 10, statusCodes: wr.map((r) => r.status), gespeichert: wGespeichert },
    aufgeraeumt: geloescht,
    bewertung: {
      "Alle 50 Benutzer gleichzeitig angemeldet (keine Fehler)": anmeldefehler.length === 0,
      "500 Einträge vollständig und korrekt": gespeichert === 500 && falsch === 0 && fremd === 0 && fehler.length === 0,
      "p95 Speichern ≤ 2 s": stat(zeiten).p95 <= P95_MS,
      "Wettlauf: höchstens 1 von 10 überschneidenden Buchungen gespeichert": wGespeichert <= 1,
    },
  };
  return r0(erg);
}

// ---------------- Phase 2: Auswertungen ----------------
async function auswertung() {
  const hr = await Sitzung.an(login("TP-10"));
  const el = await Sitzung.an(login("TP-08"));
  const mon = arg("monat", "2026-11");
  const runden = [];
  for (let r = 0; r < 5; r++) {
    runden.push(...(await Promise.all([
      ...Array.from({ length: 5 }, () => hr.get(`/api/hr/hours?month=${mon}`).then((x) => ({ art: "HR-Stundenliste", ...x }))),
      ...Array.from({ length: 5 }, () => el.get(`/api/project-report?month=${mon}`).then((x) => ({ art: "Projektauswertung", ...x }))),
    ])));
  }
  await hr.abmelden(); await el.abmelden();
  const proArt = {};
  for (const x of runden) (proArt[x.art] ??= []).push(x);
  const erg = { phase: "auswertung", zeitpunkt: new Date().toISOString(), monat: mon, parallel: 5, runden: 5, arten: {} };
  for (const [art, xs] of Object.entries(proArt)) {
    erg.arten[art] = { anfragen: xs.length, fehler: xs.filter((x) => x.status !== 200).length, antwortzeitenMs: stat(xs.map((x) => x.ms)), bytes: xs[0]?.text.length };
  }
  erg.bewertung = Object.fromEntries(Object.entries(erg.arten).map(([a, v]) => [`${a}: max ≤ ${AUSWERTUNG_MS / 1000} s, keine Fehler`, v.antwortzeitenMs.max <= AUSWERTUNG_MS && v.fehler === 0]));
  return r0(erg);
}

// ---------------- Phase 3: Dauerlast ----------------
async function dauer(minuten = Number(arg("minuten", ZIEL.dauer_min ?? 60))) {
  const ende = Date.now() + minuten * 60_000;
  const proArt = { anmeldung: [], uebersicht: [], buchen: [], loeschen: [] };
  const fehler = [];
  const verlauf = [];
  let anfragen = 0;
  const messen = (art, r, ok) => { anfragen++; proArt[art].push(r.ms); if (!ok) fehler.push({ t: new Date().toISOString(), art, status: r.status, text: r.text?.slice(0, 100) }); };
  const minute = setInterval(() => verlauf.push({ t: new Date().toISOString(), anfragen, fehler: fehler.length }), 60_000);
  async function benutzer(l, ui) {
    await sleep(ui * 600); // gestaffelter Start über 30 s
    let s = null, zyklus = 0;
    while (Date.now() < ende) {
      try {
        if (!s || zyklus % 10 === 0) {
          if (s) await s.abmelden().catch(() => {});
          const t0 = performance.now();
          s = await Sitzung.an(l);
          messen("anmeldung", { ms: performance.now() - t0, status: 204 }, true);
        }
        const st = await s.get(`/api/state?month=${monat(TAG_DAUER)}`);
        messen("uebersicht", st, st.status === 200);
        const von = 6 * 60 + (zyklus % 20) * 30;
        const b = await s.buchen({ day: TAG_DAUER, from: hh(von), to: hh(von + 25), projectId: 1, note: `${NOTIZ} Dauer` });
        messen("buchen", b, b.status === 200 || b.status === 201 || b.status === 204);
        const id = b.json?.id ?? (await s.state(undefined, monat(TAG_DAUER))).entries.find((e) => e.day === TAG_DAUER && e.fromMin === von && e.note.startsWith(NOTIZ))?.id;
        if (id) { const d = await s.del(`/api/entries/${id}`); messen("loeschen", d, d.status === 204 || d.status === 200); }
      } catch (e) {
        fehler.push({ t: new Date().toISOString(), art: "ausnahme", status: 0, text: String(e.message).slice(0, 100) });
        anfragen++; s = null;
      }
      zyklus++;
      await sleep(5000 + Math.random() * 10000); // Denkzeit 5–15 s
    }
    if (s) { await aufraeumen([s], [TAG_DAUER]).catch(() => {}); await s.abmelden().catch(() => {}); }
  }
  const t0 = Date.now();
  await Promise.all(LOGINS.map((l, i) => benutzer(l, i)));
  clearInterval(minute);
  const alle = Object.values(proArt).flat();
  const quote = anfragen ? (fehler.length / anfragen) * 100 : 0;
  const erg = {
    phase: "dauer", zeitpunkt: new Date().toISOString(), minutenGeplant: minuten, minutenTatsaechlich: (Date.now() - t0) / 60000, benutzer: LOGINS.length,
    anfragen, fehler: fehler.length, fehlerquoteProzent: Math.round(quote * 100) / 100, fehlerBeispiele: fehler.slice(0, 10),
    antwortzeitenMs: Object.fromEntries(Object.entries(proArt).map(([a, v]) => [a, stat(v)])), gesamt: stat(alle), verlauf,
    bewertung: { [`p95 ≤ ${P95_MS} ms`]: stat(alle).p95 <= P95_MS, [`Fehlerquote < ${FEHLER_MAX} %`]: quote < FEHLER_MAX, [`Dauer ≥ ${minuten} min`]: (Date.now() - t0) / 60000 >= minuten - 0.5 },
  };
  return { ...r0(erg), fehlerquoteProzent: erg.fehlerquoteProzent, minutenTatsaechlich: Math.round(erg.minutenTatsaechlich * 10) / 10 };
}

// Verfehlte Lastkriterien zählen, damit der Lauf mit Exit-Code 1 endet (sonst wäre ein verfehltes Soll nirgends rot).
let nichtErfuellt = 0;
function speichern(erg) {
  nichtErfuellt += Object.values(erg.bewertung).filter((ok) => !ok).length;
  fs.writeFileSync(path.join(OUT, `last-${erg.phase}.json`), JSON.stringify(erg, null, 2));
  const zeilen = [`# Lasttest Phase «${erg.phase}» (${erg.zeitpunkt})`, "", "| Kriterium | Ergebnis |", "|---|---|", ...Object.entries(erg.bewertung).map(([k, v]) => `| ${k} | ${v ? "erfüllt" : "**nicht erfüllt**"} |`), "", "```json", JSON.stringify({ ...erg, verlauf: undefined }, null, 2), "```", ""];
  fs.writeFileSync(path.join(OUT, `last-${erg.phase}.md`), zeilen.join("\n"));
  console.log(zeilen.slice(0, 4 + Object.keys(erg.bewertung).length).join("\n"));
}

const phase = process.argv[2] ?? "kurz";
const plan = { gleichzeitig: [gleichzeitig], auswertung: [auswertung], dauer: [() => dauer()], kurz: [gleichzeitig, auswertung, () => dauer(Number(arg("minuten", 5)))] }[phase];
if (!plan) { console.error("Phase unbekannt: " + phase); process.exit(2); }
for (const f of plan) speichern(await f());
if (nichtErfuellt) {
  console.error(`\n${nichtErfuellt} Lastkriterium/-kriterien nicht erfüllt (Details in ergebnisse/last-*.md).`);
  process.exitCode = 1;
}
