// Gemeinsame Hilfsfunktionen für die TV-ZES-Tests gegen die Tempus-Testumgebung.
// Alle Zugangsdaten kommen aus der Datei .env (siehe .env.example), nie aus dem Code.
import { request as pwRequest, expect } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
export const ROOT = path.resolve(here, "..");

// ---------- Konfiguration ----------
export function ladeEnv() {
  const file = path.join(ROOT, ".env");
  if (fs.existsSync(file)) {
    for (const line of fs.readFileSync(file, "utf8").split(/\r?\n/)) {
      const m = line.match(/^\s*([A-Z0-9_]+)\s*=\s*(.*)\s*$/);
      if (m && process.env[m[1]] === undefined) process.env[m[1]] = m[2];
    }
  }
  const fehlt = ["TEMPUS_URL", "TEMPUS_EINGANG_BENUTZER", "TEMPUS_EINGANG_PASSWORT", "TEMPUS_PASSWORT"].filter((k) => !process.env[k]);
  if (fehlt.length) throw new Error(`In .env fehlen: ${fehlt.join(", ")} (Vorlage: .env.example)`);
  return {
    url: process.env.TEMPUS_URL.replace(/\/$/, ""),
    eingang: { username: process.env.TEMPUS_EINGANG_BENUTZER, password: process.env.TEMPUS_EINGANG_PASSWORT, send: "always" },
    passwort: process.env.TEMPUS_PASSWORT,
  };
}
export const ENV = ladeEnv();
export const PERSONEN = JSON.parse(fs.readFileSync(path.join(ROOT, "testdaten", "testpersonen.json"), "utf8"));
export const REFERENZ = JSON.parse(fs.readFileSync(path.join(ROOT, "testdaten", "referenzwerte.json"), "utf8"));
/** Login einer Testperson (TP-xx) oder direkt ein Login-Name. */
export const login = (tp) => (PERSONEN.testpersonen[tp]?.login ?? tp);

// ---------- HTTP-Client ----------
/** Neuer, nicht angemeldeter Kontext (Eingangsschutz ist gesetzt, Tempus-Sitzung fehlt). */
export async function anonym(extraHeaders = { "X-Tempus": "1" }) {
  return pwRequest.newContext({ baseURL: ENV.url, httpCredentials: ENV.eingang, extraHTTPHeaders: extraHeaders, ignoreHTTPSErrors: false });
}

export class Sitzung {
  constructor(ctx, loginName) {
    this.ctx = ctx;
    this.login = loginName;
  }
  static async an(tpOderLogin, passwort = ENV.passwort) {
    const name = login(tpOderLogin);
    const ctx = await anonym();
    const r = await ctx.post("/api/login", { data: { login: name, password: passwort } });
    if (r.status() !== 204) throw new Error(`Anmeldung ${name} fehlgeschlagen: HTTP ${r.status()} ${await r.text()}`);
    const s = new Sitzung(ctx, name);
    s.loginAntwort = r;
    return s;
  }
  async roh(method, url, data) {
    const t0 = performance.now();
    const r = await this.ctx.fetch(url, { method, data });
    const ms = performance.now() - t0;
    const text = await r.text();
    let json = null;
    try { json = text ? JSON.parse(text) : null; } catch { /* keine JSON-Antwort */ }
    return { status: r.status(), json, text, ms, headers: r.headers() };
  }
  get(url) { return this.roh("GET", url); }
  post(url, data) { return this.roh("POST", url, data ?? {}); }
  put(url, data) { return this.roh("PUT", url, data ?? {}); }
  del(url) { return this.roh("DELETE", url); }
  async state(person, month) {
    const q = new URLSearchParams();
    if (person) q.set("person", person);
    if (month) q.set("month", month);
    const r = await this.get("/api/state?" + q);
    if (r.status !== 200) throw new Error(`state ${this.login} person=${person} month=${month}: HTTP ${r.status} ${r.text}`);
    return r.json;
  }
  async ich() { return (await this.state()).actor; }
  async buchen(b) { return this.post("/api/entries", { pause: 0, note: "", ...b }); }
  async abmelden() { await this.post("/api/logout"); await this.ctx.dispose(); }
  async schliessen() { await this.ctx.dispose(); }
}

// ---------- Datum und Zeit ----------
export const iso = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
export const tag = (s) => new Date(s + "T12:00:00");
export const plusTage = (s, n) => { const d = tag(s); d.setDate(d.getDate() + n); return iso(d); };
export const monat = (s) => s.slice(0, 7);
export const wochentag = (s) => (tag(s).getDay() + 6) % 7; // 0 = Montag
export const hhmm = (min) => `${String(Math.floor(min / 60)).padStart(2, "0")}:${String(min % 60).padStart(2, "0")}`;
export const netto = (e) => e.toMin - e.fromMin - e.pause;
export const fmtH = (min) => `${min < 0 ? "−" : ""}${Math.floor(Math.abs(min) / 60)} h ${String(Math.abs(min) % 60).padStart(2, "0")} min`;

/** Heute laut Server (state.today), damit Tests nicht von der Uhr des Testrechners abhängen. */
export async function heute(s) { return (await s.state()).today; }

/**
 * Sucht für die angemeldete Person einen vergangenen Tag (vor heute) ohne Buchungen und ohne bewilligte Abwesenheit.
 * nurWerktag: nur Tage mit Plan > 0 (wirkt aufs Soll), sonst beliebig.
 */
export async function freierTag(s, { nurWerktag = true, ueberspringen = 0, vor } = {}) {
  const st = await s.state();
  let d = plusTage(vor ?? st.today, -1);
  const blockiert = new Set(st.absences.filter((a) => a.status === "Bewilligt").flatMap((a) => tageZwischen(a.von, a.bis)));
  for (let i = 0; i < 60; i++, d = plusTage(d, -1)) {
    if (d < st.person.start) break;
    const m = await s.state(undefined, monat(d));
    if (m.closed) continue;
    const zeile = m.days.find((x) => x.day === d);
    if (nurWerktag && (!zeile || zeile.plan === 0)) continue;
    if (m.entries.some((e) => e.day === d) || blockiert.has(d)) continue;
    if (ueberspringen-- > 0) continue;
    return d;
  }
  throw new Error("Kein freier Testtag gefunden für " + s.login);
}
export function tageZwischen(a, b) { const out = []; for (let d = a; d <= b; d = plusTage(d, 1)) out.push(d); return out; }

// ---------- Unabhängige Referenzrechnung (Orakel) ----------
// Bildet die Regeln aus PH TV-ZES (FA-AR-01 bis 03) mit der Klärung F-1 (Wochenplan je Person, Pflichtenheft Tempus F07/F08/F11) nach.
// Sie verwendet nur Rohdaten (Pläne, Buchungen, Abwesenheiten), nie die vom System berechneten Summen.
export function referenzMonat({ person, plans, absences }, alleBuchungen, monatText, heuteText) {
  const first = monatText + "-01";
  const last = plusTage(iso(new Date(tag(first).getFullYear(), tag(first).getMonth() + 1, 1)), -1);
  const planAm = (d) => {
    let p = null;
    for (const x of [...plans].sort((a, b) => a.since.localeCompare(b.since))) if (x.since <= d) p = x;
    return (p ?? plans[0]).minutes.split(",").map(Number)[wochentag(d)];
  };
  const bewilligt = absences.filter((a) => a.status === "Bewilligt");
  const absenzAm = (d) => bewilligt.find((a) => a.von <= d && d <= a.bis)?.kind ?? null;
  const arbeitAm = new Map();
  for (const e of alleBuchungen) arbeitAm.set(e.day, (arbeitAm.get(e.day) ?? 0) + netto(e));
  let vortrag = person.opening, ist = 0, soll = 0, gut = 0, unbezahlt = 0;
  const tage = [];
  for (let d = person.start < first ? person.start : first; d <= last; d = plusTage(d, 1)) {
    const plan = d >= person.start ? planAm(d) : 0;
    const art = absenzAm(d);
    const s = art === "Unbezahlter Urlaub" || art === "Sabbatical" ? 0 : plan;
    const g = art === "Ferien" || art === "Krankheit" ? s : 0;
    const a = arbeitAm.get(d) ?? 0;
    if (d < first) { if (d <= heuteText) vortrag += a + g - s; continue; }
    if (d <= heuteText) { ist += a; soll += s; gut += g; if (s === 0 && plan > 0) unbezahlt += plan; }
    tage.push({ day: d, kind: art, plan, soll: s, arbeit: a, gutschrift: g, delta: d <= heuteText ? a + g - s : null });
  }
  if (person.start > last) vortrag = 0;
  return { vortrag, ist, soll, gutschrift: gut, differenz: ist + gut - soll, saldo: vortrag + ist + gut - soll, unbezahlt, tage };
}

/** Lädt alle Buchungen einer Person von Eintritt bis Monatsende (über HR-Sicht oder eigene Sicht). */
export async function buchungenBis(s, personId, monatText) {
  const st0 = await s.state(personId, monatText);
  const out = [];
  for (let m = monat(st0.person.start); m <= monatText; m = monat(plusTage(m + "-28", 7))) {
    const st = await s.state(personId, m);
    out.push(...st.entries);
  }
  return { st: st0, entries: out };
}

// ---------- Protokoll-Hilfen ----------
/** Hält das Ist-Ergebnis im Testprotokoll fest (erscheint in ergebnisse/Testprotokoll.*). */
export function ist(testInfo, text) { testInfo.annotations.push({ type: "Ist", description: String(text) }); }
export function meta(testInfo, { anforderung, prio, methode, testperson, soll, vorbedingung }) {
  if (anforderung) testInfo.annotations.push({ type: "Anforderung", description: anforderung });
  if (prio) testInfo.annotations.push({ type: "Prio", description: String(prio) });
  if (methode) testInfo.annotations.push({ type: "Methode", description: methode });
  if (testperson) testInfo.annotations.push({ type: "Testperson", description: testperson });
  if (vorbedingung) testInfo.annotations.push({ type: "Vorbedingung", description: vorbedingung });
  if (soll) testInfo.annotations.push({ type: "Soll", description: soll });
}

// Fehlermeldung verständlich? (FA-VA-06: Deutsch, keine technischen Details)
const TECHNISCH = /exception|stack|trace|sqlite|sql|null reference|at [A-Z]\w+\.|\bline \d+|System\.|HTTP \d{3}|undefined|NaN/i;
export function pruefeMeldung(antwort, { enthaelt } = {}) {
  // weiche Prüfungen: alle Fälle eines Testfalls werden ausgeführt und protokolliert
  expect.soft(antwort.status, `HTTP-Status für Fehleingabe (Antwort: ${antwort.text || "leer"})`).toBe(400);
  const msg = antwort.json?.error ?? "";
  expect.soft(msg.length, `Fehlermeldung vorhanden (Antwort: «${antwort.text}»)`).toBeGreaterThan(5);
  expect.soft(msg, "keine technischen Angaben in der Meldung").not.toMatch(TECHNISCH);
  if (enthaelt) expect.soft(msg, "Meldung nennt den Anlass").toMatch(enthaelt);
  return msg;
}

export { expect };
