import { readFileSync } from "node:fs";
import { defineConfig } from "vite";
import { pc } from "./pc.js";

// Written by the app itself: dotnet run --project tools/ExportCatalog
const { tweaks, apps } = JSON.parse(readFileSync(new URL("catalog.json", import.meta.url), "utf8"));

const areas = { Gaming: "Gaming", Graphics: "Graphics card", Network: "Network", Processes: "Processes", Privacy: "Privacy", Background: "Background", Look: "Look and feel" };
const brands = { Nvidia: "NVIDIA", Amd: "AMD", Intel: "Intel" };
const tags = { Recommended: "Recommended", Max: "Max performance" };
const needs = { Explorer: "Restart Explorer to see it", SignOut: "Sign out to finish", Reboot: "Restart to finish" };
const windows = { 22000: "Windows 11", 22621: "Windows 11 22H2 or later", 22631: "Windows 11 23H2 or later", 26100: "Windows 11 24H2 or later" };

const text = (s) => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
const list = (items) => items.map((i) => `<li>${i}</li>`).join("");
const lookup = (table, key) => table[key] ?? (() => { throw new Error(`No label for ${key}`); })();

function tweak(t) {
  const notes = [t.minBuild && lookup(windows, t.minBuild), t.needs !== "Nothing" && lookup(needs, t.needs)].filter(Boolean);
  return `<details><summary>${t.gpu ? `${lookup(brands, t.gpu)}: ` : ""}${text(t.name)}${t.tradeoff ? ` <span class="tag">Has a catch</span>` : ""}</summary>
    <p>${text(t.description)}</p>${t.tradeoff ? `<p class="cost">${text(t.tradeoff)}</p>` : ""}
    <ul>${list(t.changes.map((c) => `<code>${text(c).replace(/\\/g, "\\<wbr>")}</code>`))}</ul>
    <p>${[t.inPack ? `In the ${lookup(brands, t.gpu)} pack` : t.preset === "Optional" ? "In neither preset" : `Preset: ${lookup(tags, t.preset)}`, ...notes].join(". ")}.</p></details>`;
}

const inPreset = (preset) => tweaks.filter((t) => t.preset === preset);
const inArea = (items, area) => items.filter((t) => t.category === area);

const parts = {
  COUNT: tweaks.length,
  RECOMMENDED: inPreset("Recommended").length,
  MAX: inPreset("Recommended").length + inPreset("Max").length,
  APPCOUNT: apps.length,
  PC: pc,
  PACKS: Object.entries(brands).map(([gpu, label]) => `<div class="up"><h3>${label}</h3><ul>${
    list(tweaks.filter((t) => t.gpu === gpu && t.inPack).map((t) => text(t.name)))}</ul></div>`).join(""),
  TABS: [["", "All", tweaks.length], ...Object.entries(areas).map(([a, label]) => [a, label, inArea(tweaks, a).length])]
    .map(([a, label, n], i) => `<button type="button" data-area="${a}" aria-pressed="${i === 0}">${label} <span>${n}</span></button>`).join(""),
  TWEAKS: Object.entries(areas).map(([a, label]) => `<section class="group" data-area="${a}"><h3>${label}</h3><ul>${
    inArea(tweaks, a).map((t) => `<li class="tweak">${tweak(t)}</li>`).join("")}</ul></section>`).join(""),
};

export default defineConfig({
  plugins: [{
    name: "coretune-catalog",
    transformIndexHtml: {
      order: "pre",
      handler: (html) => html.replace(/%([A-Z]+)%/g, (_, key) => String(lookup(parts, key))),
    },
  }],
  build: { target: "es2022", rollupOptions: { input: ["index.html", "404.html"] } },
});
