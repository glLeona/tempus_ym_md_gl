// Erzeugt aus den Ergebnissen eines Laufs das Testprotokoll (PH LO-03/LO-04):
//   ergebnisse/Testprotokoll.md, ergebnisse/Testprotokoll.csv, ergebnisse/TV-ZES_Testfaelle_und_Protokoll.xlsx
// Quellen: ergebnisse/playwright-results.json, ergebnisse/umgebung.json, ergebnisse/last-*.json, berichte/fehler.json
import fs from "node:fs";
import path from "node:path";
import ExcelJS from "exceljs";
import { chromium } from "@playwright/test";
import { ROOT } from "../lib/tempus.js";

const E = path.join(ROOT, "ergebnisse");
const lies = (f, d = null) => (fs.existsSync(f) ? JSON.parse(fs.readFileSync(f, "utf8")) : d);
const pw = lies(path.join(E, "playwright-results.json"));
if (!pw) { console.error("ergebnisse/playwright-results.json fehlt – zuerst «npm test» ausführen."); process.exit(1); }
const umgebung = lies(path.join(E, "umgebung.json"), {});
const fehlerListe = lies(path.join(ROOT, "berichte", "fehler.json"), []);

const UMGEBUNG = {
  api: "API (HTTP, ohne Browser)",
  "buero-edge": "Büro · Microsoft Edge · 1920×1080",
  "homeoffice-chrome": "Homeoffice · Google Chrome · 1366×768",
  "unterwegs-iphone": "Unterwegs · Chrome-Smartphone-Emulation iPhone 13 (390×844, Touch)",
  "stichprobe-firefox": "Stichprobe · Mozilla Firefox",
  last: "Lastskript Node (Ersatz JMeter)",
};
const browserVersion = {};
for (const [p, channel] of [["buero-edge", "msedge"], ["homeoffice-chrome", "chrome"], ["unterwegs-iphone", "chrome"]]) {
  try { const b = await chromium.launch({ channel }); browserVersion[p] = `${channel === "msedge" ? "Edge" : "Chrome"} ${b.version()}`; await b.close(); } catch { /* nicht installiert */ }
}

const ohneFarbe = (s) => String(s ?? "").replace(/\x1b\[[0-9;]*m/g, "");
const STATUS = { passed: "bestanden", failed: "nicht bestanden", timedOut: "nicht bestanden", interrupted: "blockiert", skipped: "nicht ausgeführt" };
const zeilen = [];
const walk = (s, datei) => {
  for (const x of s.suites ?? []) walk(x, x.file ?? datei);
  for (const sp of s.specs ?? []) for (const t of sp.tests) {
    const r = t.results.at(-1) ?? {};
    const a = (typ) => t.annotations.filter((x) => x.type === typ).map((x) => x.description).join(" / ");
    const m = sp.title.match(/^(TF-[A-Z]+-[0-9]+(?:-[0-9]+)?(?:-[A-Z]+)?)\s*·\s*(.*)$/);
    const tf = m ? m[1] : sp.title.split(" ")[0];
    let status = STATUS[r.status] ?? r.status;
    const skipGrund = a("skip");
    if (r.status === "skipped" && /nur |Referenzumgebung|nicht herstellbar|fehlt/i.test(skipGrund)) status = "nicht anwendbar";
    const err = (r.errors ?? []).map((e) => ohneFarbe(e.message).split("\n").filter(Boolean).slice(0, 3).join(" ")).join(" | ");
    const beleg = (r.attachments ?? []).filter((x) => x.path && /png|zip|csv/.test(x.path)).map((x) => path.relative(ROOT, x.path).replace(/\\/g, "/"));
    zeilen.push({
      tf, titel: (m ? m[2] : sp.title).replace(/\s*@stichprobe/, ""), datei: datei ?? sp.file, umgebung: t.projectName,
      anforderung: a("Anforderung"), prio: a("Prio"), methode: a("Methode"), testperson: a("Testperson"), vorbedingung: a("Vorbedingung"), soll: a("Soll"),
      ist: a("Ist") || (r.status === "skipped" ? `nicht ausgeführt: ${skipGrund}` : ""), status, abweichung: err, dauerS: Math.round((r.duration ?? 0) / 100) / 10,
      start: r.startTime, beleg,
    });
  }
};
walk(pw);

// Lasttests als Testfälle
const LAST = [
  ["gleichzeitig", "TF-ZU-02-01", "50 Benutzer erfassen gleichzeitig je 10 Einträge (500), Wettlauf überschneidender Buchungen", "NFA-ZU-02, NFA-LE-01, Q06", "Alle 50 angemeldet, 500 Einträge vollständig, korrekt und richtig zugeordnet; p95 ≤ 2 s; von 10 gleichzeitigen überschneidenden Buchungen höchstens 1 gespeichert."],
  ["auswertung", "TF-LE-02-01", "Auswertungen unter paralleler Abfrage (HR-Stundenliste, Projektauswertung)", "NFA-LE-02", "Jede Auswertung ≤ 5 s bei 5 parallelen Abfragen × 5 Runden, keine Fehler."],
  ["dauer", "TF-LE-01-01", "Dauerlast 50 Benutzer (Anmelden, Übersicht, Buchen, Löschen, Denkzeit 5–15 s)", "NFA-LE-01, NFA-ZU-01", "p95 aller Anfragen ≤ 2 s, Fehlerquote < 1 %, Laufzeit ≥ 60 min."],
];
for (const [phase, tf, titel, anf, soll] of LAST) {
  const l = lies(path.join(E, `last-${phase}.json`));
  if (!l) { zeilen.push({ tf, titel, umgebung: "last", anforderung: anf, prio: "1", methode: "Last-/Integritätstest (Skript)", testperson: "50 Konten", soll, ist: "nicht ausgeführt", status: "nicht ausgeführt", abweichung: "", dauerS: 0, beleg: [] }); continue; }
  const ok = Object.values(l.bewertung).every(Boolean);
  const kurz = phase === "gleichzeitig"
    ? `${l.benutzer}/50 angemeldet (${l.anmeldefehler.length} × HTTP 503), Anmeldung aller ${Math.round(l.anmeldungAlleMs / 100) / 10} s; ${l.gespeichert}/${l.gesendet} gespeichert, falsch ${l.falscheWerte}, fremd ${l.fremdeZuordnung}; Speichern Median ${l.antwortzeitenMs.median} ms, p95 ${l.antwortzeitenMs.p95} ms; Wettlauf: ${l.wettlauf.gespeichert}/10 gespeichert.`
    : phase === "auswertung"
      ? Object.entries(l.arten).map(([a, v]) => `${a}: max ${v.antwortzeitenMs.max} ms, p95 ${v.antwortzeitenMs.p95} ms, Fehler ${v.fehler}`).join("; ")
      : `${l.minutenTatsaechlich} min, ${l.anfragen} Anfragen, Fehlerquote ${l.fehlerquoteProzent} %, p95 gesamt ${l.gesamt.p95} ms (Anmeldung ${l.antwortzeitenMs.anmeldung.p95}, Übersicht ${l.antwortzeitenMs.uebersicht.p95}, Buchen ${l.antwortzeitenMs.buchen.p95}, Löschen ${l.antwortzeitenMs.loeschen.p95} ms).`;
  zeilen.push({ tf, titel, umgebung: "last", anforderung: anf, prio: "1", methode: "Last-/Integritätstest (Skript)", testperson: "50 Konten", soll, ist: kurz, status: ok ? "bestanden" : "nicht bestanden",
    abweichung: Object.entries(l.bewertung).filter(([, v]) => !v).map(([k]) => k).join("; "), dauerS: 0, start: l.zeitpunkt, beleg: [`ergebnisse/last-${phase}.json`] });
}

// Fehler-IDs zuordnen
for (const z of zeilen) z.fehler = fehlerListe.filter((f) => (f.testfaelle ?? []).some((t) => z.tf === t || z.tf.startsWith(t + "-"))).map((f) => f.id).join(", ");

// ---------- Ausgabe ----------
const kopfDaten = {
  Testlauf: umgebung.lauf_lokal ?? new Date().toLocaleString("de-CH"), Tester: umgebung.tester ?? process.env.TESTER ?? "", Testobjekt: umgebung.testobjekt, Softwareversion: umgebung.version,
  "URL Testumgebung": umgebung.url, "Stand Frontend": `${umgebung.index_last_modified} · tempus.js ${umgebung.tempus_js_sha256}`, Testrechner: umgebung.testrechner,
  Browser: Object.entries(browserVersion).map(([p, v]) => `${p}: ${v}`).join("; "),
};
const zaehle = (s) => zeilen.filter((z) => z.status === s).length;
const summe = { bestanden: zaehle("bestanden"), "nicht bestanden": zaehle("nicht bestanden"), blockiert: zaehle("blockiert"), "nicht anwendbar": zaehle("nicht anwendbar"), "nicht ausgeführt": zaehle("nicht ausgeführt") };
const esc = (s) => String(s ?? "").replace(/\|/g, "\\|").replace(/\n/g, " ");
const md = [
  "# Testprotokoll TV-ZES – Tempus", "",
  ...Object.entries(kopfDaten).map(([k, v]) => `- **${k}:** ${v ?? ""}`), "",
  `**Ergebnis:** ${zeilen.length} Durchführungen · ${Object.entries(summe).map(([k, v]) => `${v} ${k}`).join(" · ")}`, "",
  "| TF-ID | Testfall | Umgebung | Anforderung | Prio | Ist-Ergebnis | Status | Fehler |", "|---|---|---|---|---|---|---|---|",
  ...zeilen.map((z) => `| ${z.tf} | ${esc(z.titel)} | ${esc(UMGEBUNG[z.umgebung] ?? z.umgebung)} | ${esc(z.anforderung)} | ${z.prio} | ${esc(z.ist)}${z.abweichung && z.status !== "bestanden" ? `<br>*Abweichung:* ${esc(z.abweichung).slice(0, 300)}` : ""} | **${z.status}** | ${z.fehler} |`),
  "", "Belege (Screenshots, Traces, Exportdateien): Ordner `ergebnisse/artefakte` und HTML-Bericht `ergebnisse/html-report/index.html`.", "",
];
fs.writeFileSync(path.join(E, "Testprotokoll.md"), md.join("\n"));
const csvZelle = (v) => `"${String(v ?? "").replace(/"/g, '""')}"`;
const csvKopf = ["Testlauf", "Tester", "Softwareversion", "TF-ID", "Testfall", "Umgebung", "Browser", "Anforderung", "Prio", "Methode", "Testperson", "Soll", "Ist", "Status", "Abweichung", "Fehler-ID", "Dauer s", "Beleg"];
fs.writeFileSync(path.join(E, "Testprotokoll.csv"), "\ufeff" + [csvKopf, ...zeilen.map((z) => [kopfDaten.Testlauf, kopfDaten.Tester, umgebung.version, z.tf, z.titel, UMGEBUNG[z.umgebung] ?? z.umgebung, browserVersion[z.umgebung] ?? "", z.anforderung, z.prio, z.methode, z.testperson, z.soll, z.ist, z.status, z.abweichung, z.fehler, z.dauerS, z.beleg.join(" ")])].map((r) => r.map(csvZelle).join(";")).join("\r\n"));

// ---------- Excel ----------
const wb = new ExcelJS.Workbook();
wb.creator = "TV-ZES (DM/MY/LG)";
const blatt = (name, spalten, daten) => {
  const ws = wb.addWorksheet(name, { views: [{ state: "frozen", ySplit: 1 }] });
  ws.columns = spalten.map(([header, key, width]) => ({ header, key, width }));
  ws.getRow(1).font = { bold: true, color: { argb: "FFFFFFFF" } };
  ws.getRow(1).fill = { type: "pattern", pattern: "solid", fgColor: { argb: "FF1F3A5F" } };
  for (const d of daten) ws.addRow(d);
  ws.eachRow((r, i) => { if (i > 1) r.alignment = { vertical: "top", wrapText: true }; });
  ws.autoFilter = { from: { row: 1, column: 1 }, to: { row: 1, column: spalten.length } };
  return ws;
};
const farbe = { bestanden: "FFD9F2D9", "nicht bestanden": "FFF8D7DA", blockiert: "FFFFF3CD", "nicht anwendbar": "FFEDEDED", "nicht ausgeführt": "FFEDEDED" };
const info = wb.addWorksheet("Testlauf");
info.columns = [{ width: 24 }, { width: 110 }];
for (const [k, v] of Object.entries(kopfDaten)) info.addRow([k, v]);
info.addRow([]);
for (const [k, v] of Object.entries(summe)) info.addRow([k, v]);
info.getColumn(1).font = { bold: true };

const tfEinmal = [...new Map(zeilen.map((z) => [z.tf, z])).values()];
blatt("Testfälle", [["TF-ID", "tf", 18], ["Testfall", "titel", 45], ["Anforderung", "anforderung", 24], ["Prio", "prio", 6], ["Methode", "methode", 30], ["Testperson / Daten", "testperson", 28], ["Vorbedingung", "vorbedingung", 30], ["Soll-Ergebnis", "soll", 70], ["Skript", "datei", 34]], tfEinmal);
const wp = blatt("Protokoll", [["Testlauf", "lauf", 18], ["TF-ID", "tf", 18], ["Testfall", "titel", 40], ["Umgebung", "umg", 30], ["Browser", "browser", 18], ["Ist-Ergebnis", "ist", 80], ["Status", "status", 16], ["Abweichung", "abweichung", 50], ["Fehler-ID", "fehler", 14], ["Dauer s", "dauerS", 9], ["Beleg", "beleg", 40]],
  zeilen.map((z) => ({ ...z, lauf: kopfDaten.Testlauf, umg: UMGEBUNG[z.umgebung] ?? z.umgebung, browser: browserVersion[z.umgebung] ?? "", beleg: z.beleg.join("\n") })));
wp.eachRow((r, i) => { if (i > 1) r.getCell("status").fill = { type: "pattern", pattern: "solid", fgColor: { argb: farbe[r.getCell("status").value] ?? "FFFFFFFF" } }; });

// Rückverfolgbarkeit: Hauptanforderung = erste ID eines Testfalls; weitere IDs sind «mitgeprüft».
// Ergebnis je Anforderung aus den Testfällen, für die sie Hauptanforderung ist (sonst aus den mitprüfenden).
const katalog = lies(path.join(ROOT, "testdaten", "anforderungen.json"), { anforderungen: [] }).anforderungen;
const anf = new Map(katalog.map((k) => [k.id, { anforderung: k.id, prio: k.prio, text: k.anforderung, tf: new Set(), haupt: [], neben: [], fehler: new Set() }]));
for (const z of zeilen) String(z.anforderung).split(/[,/]\s*/).map((x) => x.trim()).filter((x) => /^N?FA-/.test(x)).forEach((id, i) => {
  const e = anf.get(id) ?? { anforderung: id, prio: "", text: "", tf: new Set(), haupt: [], neben: [], fehler: new Set() };
  e.tf.add(z.tf); (i === 0 ? e.haupt : e.neben).push(z.status);
  if (i === 0 || z.status === "nicht bestanden") for (const f of String(z.fehler).split(", ").filter(Boolean)) if (i === 0) e.fehler.add(f);
  anf.set(id, e);
});
// Ein mitgeprüfter Testfall macht die Anforderung nur dann «nicht erfüllt», wenn ein Fehlerbericht sie ausdrücklich nennt.
const nenntFehler = (id) => fehlerListe.filter((f) => String(f.anforderung).includes(id)).map((f) => f.id);
const urteil = (e) => { if (e.neben.includes("nicht bestanden") && nenntFehler(e.anforderung).length) { nenntFehler(e.anforderung).forEach((x) => e.fehler.add(x)); return "nicht erfüllt"; }
  const s = e.haupt.length ? e.haupt : e.neben; return s.includes("nicht bestanden") ? "nicht erfüllt" : s.includes("bestanden") ? "erfüllt" : s.length ? "nicht ausgeführt" : "nicht getestet"; };
const anfZeilen = [...anf.values()].sort((a, b) => a.anforderung.localeCompare(b.anforderung, "de", { numeric: true }))
  .map((e) => ({ ergebnis: urteil(e), ...e })).map((e) => ({ ...e, tf: [...e.tf].join(", "), fehler: [...e.fehler].join(", "), bestanden: [...e.haupt, ...e.neben].filter((s) => s === "bestanden").length, nicht: e.haupt.filter((s) => s === "nicht bestanden").length }));
fs.writeFileSync(path.join(E, "Rueckverfolgbarkeit.csv"), "\ufeff" + [["Anforderung", "Prio", "Text", "Testfälle", "Ergebnis", "Fehler"], ...anfZeilen.map((e) => [e.anforderung, e.prio, e.text, e.tf, e.ergebnis, e.fehler])].map((r) => r.map(csvZelle).join(";")).join("\r\n"));
const wr = blatt("Rückverfolgbarkeit", [["Anforderung", "anforderung", 14], ["Prio", "prio", 6], ["Anforderung (PH)", "text", 60], ["Testfälle", "tf", 50], ["Durchf. bestanden", "bestanden", 10], ["Durchf. nicht bestanden (Haupt)", "nicht", 12], ["Ergebnis", "ergebnis", 16], ["Fehler", "fehler", 22]], anfZeilen);
wr.eachRow((r, i) => { if (i > 1) r.getCell("ergebnis").fill = { type: "pattern", pattern: "solid", fgColor: { argb: ({ "erfüllt": "FFD9F2D9", "nicht erfüllt": "FFF8D7DA" })[r.getCell("ergebnis").value] ?? "FFEDEDED" } }; });
if (fehlerListe.length) blatt("Fehler", [["ID", "id", 9], ["Titel", "titel", 50], ["Schweregrad", "schweregrad", 13], ["Priorität", "prioritaet", 10], ["Anforderung", "anforderung", 20], ["Testfälle", "tf", 28], ["Erwartet", "erwartet", 50], ["Tatsächlich", "tatsaechlich", 50], ["Status", "status", 10]],
  fehlerListe.map((f) => ({ ...f, tf: (f.testfaelle ?? []).join(", ") })));
await wb.xlsx.writeFile(path.join(E, "TV-ZES_Testfaelle_und_Protokoll.xlsx"));
console.log(`Testprotokoll geschrieben: ${zeilen.length} Durchführungen · ${Object.entries(summe).map(([k, v]) => `${v} ${k}`).join(" · ")}`);

// ---------- Fehlerberichte (PH LO-04) ----------
if (fehlerListe.length) {
  const fb = ["# Fehlerberichte TV-ZES – Tempus", "", `Softwareversion: ${umgebung.version} · Testumgebung ${umgebung.url} · Testlauf ${kopfDaten.Testlauf} · Tester ${kopfDaten.Tester}`, "",
    "Schweregrade gemäss PH Tab. 20 (kritisch / hoch / mittel / gering), Behebungspriorität «sofort» / «vor Einführung» / «später» (vom Auftraggeber mit dem Entwicklungsteam zu bestätigen).", "",
    "| ID | Titel | Schweregrad | Priorität | Anforderung | Status |", "|---|---|---|---|---|---|",
    ...fehlerListe.map((f) => `| ${f.id} | ${esc(f.titel)} | ${f.schweregrad} | ${f.prioritaet} | ${esc(f.anforderung)} | ${f.status} |`), ""];
  for (const f of fehlerListe) {
    const betroffen = zeilen.filter((z) => z.fehler.split(", ").includes(f.id));
    const umg = [...new Set(betroffen.map((z) => UMGEBUNG[z.umgebung] ?? z.umgebung))].join("; ");
    const belege = [...new Set(betroffen.flatMap((z) => z.beleg))].slice(0, 6);
    fb.push(`## ${f.id} – ${f.titel}`, "",
      `| Feld | Inhalt |`, `|---|---|`,
      `| Schweregrad / Priorität | **${f.schweregrad}** / ${f.prioritaet} |`, `| Anforderung / Risiko | ${esc(f.anforderung)} / ${f.risiko ?? ""} |`,
      `| Testfälle | ${f.testfaelle.join(", ")} (${betroffen.filter((z) => z.status === "nicht bestanden").length} Durchführungen nicht bestanden) |`,
      `| Softwareversion | ${esc(umgebung.version)} |`, `| Umgebung | ${esc(umg)} |`,
      `| Reproduktion | ${esc(f.schritte)} |`, `| Testdaten | ${esc(f.testdaten)} |`,
      `| Erwartet | ${esc(f.erwartet)} |`, `| Tatsächlich | ${esc(f.tatsaechlich)} |`,
      `| Auswirkung | ${esc(f.folge)} |`, `| Workaround | ${esc(f.workaround)} |`,
      `| Beleg | ${belege.map((b) => "`" + b + "`").join("<br>") || "Ist-Ergebnis im Testprotokoll, Trace im HTML-Bericht"} |`, `| Status | ${f.status} |`, "");
  }
  fs.mkdirSync(path.join(ROOT, "berichte"), { recursive: true });
  fs.writeFileSync(path.join(ROOT, "berichte", "Fehlerberichte.md"), fb.join("\n"));
  console.log(`Fehlerberichte geschrieben: ${fehlerListe.length}`);
}
