// Nachtest nach einer Korrektur: führt nur die Testfälle der genannten Fehlerberichte erneut aus.
//
//   npm run nachtest -- FB-01 FB-02          bestimmte Fehlerberichte
//   npm run nachtest -- alle                 alle offenen Fehlerberichte
//   npm run nachtest -- FB-01 --version="1.1.1 (Korrektur Feiertage)"
//
// Die Hauptergebnisse (playwright-results.json, umgebung.json, last-*.json) bleiben unverändert.
// Alles landet unter ergebnisse/nachtest/<Zeitstempel>/, dazu Nachtest.md mit dem Urteil je Fehlerbericht:
// «behoben» nur, wenn alle zugehörigen Testfälle bestanden haben.
import fs from "node:fs";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const fehler = JSON.parse(fs.readFileSync(path.join(ROOT, "berichte", "fehler.json"), "utf8"));

const args = process.argv.slice(2);
const version = (args.find((a) => a.startsWith("--version=")) || "").slice(10) || null;
const ids = args.filter((a) => !a.startsWith("--")).map((a) => a.toUpperCase());
if (!ids.length) {
  console.log("Aufruf: npm run nachtest -- FB-01 [FB-02 …] | alle  [--version=\"…\"]");
  console.log("Fehlerberichte: " + fehler.map((f) => f.id).join(", "));
  process.exit(1);
}
const auswahl = ids.includes("ALLE") ? fehler : ids.map((id) => {
  const f = fehler.find((x) => x.id === id);
  if (!f) { console.error(`Unbekannter Fehlerbericht: ${id}`); process.exit(1); }
  return f;
});

// Lasttest-Fälle laufen über das Lastskript, alle anderen über Playwright.
const LAST = { "TF-ZU-02-01": "gleichzeitig", "TF-LE-02-01": "auswertung", "TF-LE-01-01": "dauer" };
const alleTf = [...new Set(auswahl.flatMap((f) => f.testfaelle))];
const pwTf = alleTf.filter((t) => !LAST[t]);
const lastPhasen = [...new Set(alleTf.filter((t) => LAST[t]).map((t) => LAST[t]))];

const stempel = new Date().toISOString().replace(/[:.]/g, "-").slice(0, 19);
const OUT = path.join(ROOT, "ergebnisse", "nachtest", stempel);
fs.mkdirSync(OUT, { recursive: true });
const env = {
  ...process.env,
  TVZES_JSON: path.join(OUT, "playwright-results.json"),
  TVZES_HTML: path.join(OUT, "html-report"),
  TVZES_UMGEBUNG: path.join(OUT, "umgebung.json"),
  TVZES_OUT: OUT,
};
const esc = (s) => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");

console.log(`Nachtest ${auswahl.map((f) => f.id).join(", ")}: ${pwTf.length} Testfälle${lastPhasen.length ? ", Lastphasen " + lastPhasen.join(", ") : ""}`);
if (pwTf.length) {
  const grep = `(${pwTf.map(esc).join("|")}) ·`; // Playwright prüft den ganzen Titel inkl. Projekt und Datei
  // ohne Shell, sonst deutet cmd.exe das «|» im Muster als Pipe
  const cli = path.join(ROOT, "node_modules", "@playwright", "test", "cli.js");
  spawnSync(process.execPath, [cli, "test", "--grep", grep, "--output", path.join(OUT, "artefakte")], { cwd: ROOT, env, stdio: "inherit" });
}
for (const phase of lastPhasen) {
  const extra = phase === "dauer" ? ["--minuten=60"] : [];
  spawnSync(process.execPath, ["last/lasttest.mjs", phase, ...extra], { cwd: ROOT, env, stdio: "inherit" });
}

// Ergebnisse je Testfall einsammeln: Status pro Projekt (Gerät).
const status = {}; // tf -> [{projekt, status}]
const merke = (tf, projekt, st) => (status[tf] ||= []).push({ projekt, status: st });
const pwDatei = env.TVZES_JSON;
if (fs.existsSync(pwDatei)) {
  const lauf = (suite) => {
    for (const s of suite.suites || []) lauf(s);
    for (const spec of suite.specs || []) {
      const tf = spec.title.split(" · ")[0].trim();
      for (const t of spec.tests || []) {
        const r = t.results?.[t.results.length - 1];
        const st = t.status === "skipped" || r?.status === "skipped" ? "nicht anwendbar"
          : r?.status === "passed" ? "bestanden" : "nicht bestanden";
        merke(tf, t.projectName, st);
      }
    }
  };
  for (const s of JSON.parse(fs.readFileSync(pwDatei, "utf8")).suites || []) lauf(s);
}
for (const [tf, phase] of Object.entries(LAST)) {
  const datei = path.join(OUT, `last-${phase}.json`);
  if (!alleTf.includes(tf) || !fs.existsSync(datei)) continue;
  const erg = JSON.parse(fs.readFileSync(datei, "utf8"));
  const krit = Object.values(erg.bewertung || {});
  const ok = krit.length > 0 && krit.every(Boolean);
  merke(tf, "last", ok ? "bestanden" : "nicht bestanden");
}

const umgebung = fs.existsSync(env.TVZES_UMGEBUNG) ? JSON.parse(fs.readFileSync(env.TVZES_UMGEBUNG, "utf8")) : {};
const z = [];
z.push(`# Nachtest ${auswahl.map((f) => f.id).join(", ")}`, "");
z.push(`| Angabe | Wert |`, `|---|---|`);
z.push(`| Zeitpunkt | ${new Date().toLocaleString("de-CH", { timeZone: "Europe/Zurich" })} |`);
z.push(`| Version laut Lieferung | ${version || "nicht angegeben (Option --version)"} |`);
z.push(`| Version laut Umgebung | ${umgebung.version || "–"} |`);
z.push(`| Prüfsumme tempus.js | ${umgebung.tempus_js_sha256 || "–"} (Hauptlauf: fe03e9264b4702ee) |`);
z.push(`| Server | ${umgebung.url || "–"} |`, "");
z.push(`| Fehlerbericht | Schweregrad | Testfall | Ergebnis je Gerät | Urteil |`, `|---|---|---|---|---|`);
const urteile = [];
for (const f of auswahl) {
  const zeilen = f.testfaelle.map((tf) => {
    const s = status[tf] || [];
    const relevant = s.filter((x) => x.status !== "nicht anwendbar");
    const ok = relevant.length > 0 && relevant.every((x) => x.status === "bestanden");
    return { tf, ok, text: s.length ? s.map((x) => `${x.projekt}: ${x.status}`).join("; ") : "nicht gelaufen" };
  });
  const urteil = zeilen.every((r) => r.ok) ? "behoben" : zeilen.some((r) => r.text === "nicht gelaufen") ? "nicht geprüft" : "weiterhin offen";
  urteile.push({ id: f.id, urteil });
  zeilen.forEach((r, i) => z.push(`| ${i ? "" : f.id} | ${i ? "" : f.schweregrad} | ${r.tf} | ${r.text} | ${i ? "" : "**" + urteil + "**"} |`));
}
z.push("", "Nach einem Nachtest mit «behoben» zusätzlich den vollständigen Regressionstest ausführen:",
  "`npm test`, `npm run last:gleichzeitig`, `npm run protokoll`. Erst dann den Fehlerbericht in `berichte/fehler.json` schliessen.");
fs.writeFileSync(path.join(OUT, "Nachtest.md"), z.join("\n") + "\n");

spawnSync(process.execPath, ["tools/schwaerzen.js"], { cwd: ROOT, stdio: "inherit" });
console.log("");
for (const u of urteile) console.log(`${u.id}: ${u.urteil}`);
console.log(`Protokoll: ${path.relative(ROOT, path.join(OUT, "Nachtest.md"))}`);
