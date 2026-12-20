// Playwright-Konfiguration TV-ZES (Testkonzept Kap. 4.4 und 5.1)
// Projekte = Nutzungsumgebungen aus TK 5.1. Die API-Tests laufen ohne Browser und seriell,
// weil sie gemeinsame Daten der Testumgebung verändern und danach wiederherstellen.
import { defineConfig, devices } from "@playwright/test";
import { ladeEnv } from "./lib/tempus.js";

const env = ladeEnv();
const ui = { baseURL: env.url, httpCredentials: env.eingang, locale: "de-CH", timezoneId: "Europe/Zurich", screenshot: "on", trace: "retain-on-failure" };

export default defineConfig({
  timeout: 180_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  workers: 4,
  retries: 0,
  globalSetup: "./tools/global-setup.js",
  globalTeardown: "./tools/global-teardown.js",
  outputDir: "ergebnisse/artefakte",
  reporter: [
    ["list"],
    ["json", { outputFile: process.env.TVZES_JSON || "ergebnisse/playwright-results.json" }],
    ["html", { outputFolder: process.env.TVZES_HTML || "ergebnisse/html-report", open: "never" }],
  ],
  projects: [
    { name: "api", testDir: "tests/api", workers: 1, use: { baseURL: env.url } },
    { name: "buero-edge", testDir: "tests/ui", use: { ...devices["Desktop Edge"], channel: "msedge", viewport: { width: 1920, height: 1080 }, ...ui } },
    { name: "homeoffice-chrome", testDir: "tests/ui", use: { ...devices["Desktop Chrome"], channel: "chrome", viewport: { width: 1366, height: 768 }, ...ui } },
    // Abweichung (siehe Abschlussbericht): Auf dem Testrechner blockiert die Windows-Sicherheit die Programme von
    // Playwright-WebKit und -Firefox (Permission denied / spawn UNKNOWN). «Unterwegs» wird deshalb mit der
    // Smartphone-Emulation von Chrome (iPhone-13-Bildschirm, Touch, Mobile-User-Agent) geprüft; die Firefox-Stichprobe
    // ist vorhanden und läuft auf Rechnern, auf denen Firefox starten darf (TVZES_FIREFOX=1).
    { name: "unterwegs-iphone", testDir: "tests/ui", use: { ...devices["iPhone 13"], browserName: "chromium", channel: "chrome", ...ui } },
    ...(process.env.TVZES_FIREFOX ? [{ name: "stichprobe-firefox", testDir: "tests/ui", grep: /@stichprobe/, use: { ...devices["Desktop Firefox"], ...ui } }] : []),
  ],
});
