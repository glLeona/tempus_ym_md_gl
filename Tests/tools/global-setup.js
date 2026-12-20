// Hält vor jedem Testlauf Version, Konfiguration und Umgebung fest (RB-06, TK 5.1, LO-03).
import crypto from "node:crypto";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { ENV, ROOT, anonym } from "../lib/tempus.js";
import { aufraeumen } from "./aufraeumen.js";

export default async function globalSetup() {
  const ctx = await anonym({});
  const index = await ctx.get("/");
  const js = await ctx.get("/tempus.js");
  const css = await ctx.get("/tempus.css");
  const sha = async (r) => crypto.createHash("sha256").update(await r.body()).digest("hex").slice(0, 16);
  const umgebung = {
    lauf: new Date().toISOString(),
    lauf_lokal: new Date().toLocaleString("de-CH", { timeZone: "Europe/Zurich" }),
    tester: process.env.TESTER || "unbekannt",
    testobjekt: "Tempus · Zeiterfassung",
    version: "1.1.0 (Unterrichtsausgabe vom 26.11.2026, Quellstand 009b57c gemäss Pflichtenheft Tempus; in der Anwendung nicht ablesbar, NFA-WA-01)",
    url: ENV.url,
    server: index.headers()["server"] || "",
    index_last_modified: index.headers()["last-modified"] || "",
    tempus_js_sha256: await sha(js),
    tempus_css_sha256: await sha(css),
    testrechner: `${os.type()} ${os.release()} ${os.arch()}, Node ${process.version}`,
    zeitzone: Intl.DateTimeFormat().resolvedOptions().timeZone,
  };
  await ctx.dispose();
  fs.mkdirSync(path.join(ROOT, "ergebnisse"), { recursive: true });
  fs.writeFileSync(process.env.TVZES_UMGEBUNG || path.join(ROOT, "ergebnisse", "umgebung.json"), JSON.stringify(umgebung, null, 2));
  console.log(`\nTestumgebung ${umgebung.url} · Frontend ${umgebung.tempus_js_sha256} · Stand ${umgebung.index_last_modified}`);
  // Ausgangszustand herstellen: Reste früherer Läufe (TVZES-Buchungen, offene Anträge, Uhren) entfernen.
  await aufraeumen({ still: true });
}
