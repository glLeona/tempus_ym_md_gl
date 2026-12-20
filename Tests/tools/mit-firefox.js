// Startet die Firefox-Stichprobe (TF mit @stichprobe), plattformunabhängig ohne Zusatzpaket.
import { spawnSync } from "node:child_process";
const r = spawnSync("npx", ["playwright", "test", ...process.argv.slice(2)], { stdio: "inherit", shell: true, env: { ...process.env, TVZES_FIREFOX: "1" } });
process.exit(r.status ?? 1);
