// Entfernt Zugangsdaten aus allen Ergebnisdateien (Playwright schreibt die Konfiguration inkl. httpCredentials mit).
// Läuft automatisch am Ende von «npm run protokoll»; vor jeder Weitergabe von ergebnisse/ zusätzlich: npm run schwaerzen
import fs from "node:fs";
import path from "node:path";
import { ROOT } from "../lib/tempus.js";
export function schwaerzen() {
  const geheim = ["TEMPUS_PASSWORT", "TEMPUS_EINGANG_PASSWORT", "TEMPUS_EINGANG_BENUTZER"].map((k) => process.env[k]).filter((v) => v && v.length >= 4);
  let n = 0;
  const lauf = (d) => { if (!fs.existsSync(d)) return; for (const e of fs.readdirSync(d, { withFileTypes: true })) {
    const p = path.join(d, e.name);
    if (e.isDirectory()) lauf(p);
    else if (/\.(json|md|csv|txt|log)$/i.test(e.name)) {
      let t = fs.readFileSync(p, "utf8"); const vorher = t;
      for (const g of geheim) t = t.split(g).join("***");
      t = t.replace(/("password"\s*:\s*)"[^"]*"/g, '$1"***"').replace(/("username"\s*:\s*)"[^"]*"/g, '$1"***"');
      if (t !== vorher) { fs.writeFileSync(p, t); n++; }
    } } };
  lauf(path.join(ROOT, "ergebnisse"));
  return n;
}
if (process.argv[1] && import.meta.url.endsWith(path.basename(process.argv[1]))) console.log(`Geschwärzt: ${schwaerzen()} Dateien`);
