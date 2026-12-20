// Smoke-Test (TK 7.4): Anmeldung mit jeder Rolle, einen Eintrag speichern, Monatsabrechnung einer Person öffnen.
// Fällt er durch, wird die Version an das Entwicklungsteam zurückgegeben.
import { test } from "@playwright/test";
import { Sitzung, expect, meta, ist, freierTag } from "../../lib/tempus.js";

test("TF-SM-01 · Smoke-Test: Anmeldung je Rolle, Eintrag speichern, Monatsabrechnung öffnen", async ({}, ti) => {
  meta(ti, { anforderung: "TK 7.4 (Eintrittskriterium)", prio: 1, methode: "Smoke-Test", testperson: "TP-01, TP-06, TP-08, TP-09, TP-11",
    soll: "Alle fünf Rollen melden sich an (HTTP 204), Rolle stimmt; TP-01 speichert und löscht einen Eintrag; HR öffnet die Monatsabrechnung von TP-01." });
  const rollen = { "TP-01": "Mitarbeit", "TP-06": "Projektleitung", "TP-08": "Entwicklungsleitung", "TP-09": "HR", "TP-11": "Administration" };
  const ergebnis = [];
  for (const [tp, rolle] of Object.entries(rollen)) {
    const s = await Sitzung.an(tp);
    const me = await s.ich();
    expect(me.role, `Rolle von ${tp}`).toBe(rolle);
    ergebnis.push(`${me.login}=${me.role}`);
    await s.schliessen();
  }
  const nora = await Sitzung.an("TP-01");
  const d = await freierTag(nora);
  const r = await nora.buchen({ day: d, from: "08:00", to: "08:30", projectId: 1, note: "TVZES-SMOKE" });
  expect(r.status, r.text).toBe(204);
  const e = (await nora.state(undefined, d.slice(0, 7))).entries.find((x) => x.note === "TVZES-SMOKE" && x.day === d);
  expect(e).toBeTruthy();
  expect((await nora.del(`/api/entries/${e.id}`)).status).toBe(204);
  const hr = await Sitzung.an("TP-09");
  const rep = await hr.state((await nora.ich()).id, "2026-11");
  expect(rep.summary).toHaveProperty("balance");
  ist(ti, `Anmeldungen ok (${ergebnis.join(", ")}); Eintrag ${d} gespeichert und gelöscht; Monatsabrechnung Nov TP-01 geöffnet (Saldo ${rep.summary.balance} min).`);
  await Promise.all([nora.schliessen(), hr.schliessen()]);
});
