// Kurzübersicht eines Playwright-JSON-Berichts (nur zur Kontrolle auf der Konsole)
import fs from "node:fs";
const r = JSON.parse(fs.readFileSync(process.argv[2] ?? "ergebnisse/playwright-results.json", "utf8"));
const walk = (s, out = []) => { for (const x of s.suites ?? []) walk(x, out); for (const sp of s.specs ?? []) for (const t of sp.tests) out.push({ title: sp.title, project: t.projectName, r: t.results.at(-1), ann: t.annotations }); return out; };
const nur = process.argv[3];
for (const t of walk(r)) {
  if (nur && t.r.status !== nur) continue;
  const ist = t.ann.filter((a) => a.type === "Ist").map((a) => a.description).join(" / ");
  const err = (t.r.errors?.[0]?.message ?? "").split("\n").slice(0, 4).join(" ").replace(/\x1b\[[0-9;]*m/g, "");
  console.log(`${t.r.status.toUpperCase().padEnd(7)} [${t.project}] ${t.title}\n   IST: ${ist}\n   ${t.r.status !== "passed" ? "ERR: " + err : ""}`);
}
