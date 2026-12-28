import { readFileSync } from "node:fs";
import { defineConfig } from "vite";

const catalog = new URL("../src/CoreTune.Core/Catalog.cs", import.meta.url);
const labels = { Gaming: "Gaming", Privacy: "Privacy", Background: "Background", Look: "Look and feel" };
const text = String.raw`"((?:[^"\\]|\\.)*)"`;
const escape = (s) => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

/** Reads the tweaks from the app's own source, so the site always lists what the app really has. */
function readTweaks() {
  const starts = String.raw`^        new\("([^"]+)", (Gaming|Privacy|Background|Look), `;
  const source = readFileSync(catalog, "utf8");
  const blocks = source.split(/(?=^        new\(")/m).slice(1);
  const expected = source.match(/^        new\("/gm).length;
  const tweaks = blocks.map((block) => {
    const head = block.match(new RegExp(starts + text + String.raw`,\s*` + text));
    if (!head) throw new Error(`Cannot read this tweak:\n${block}`);
    const clean = (s) => s?.replace(/\\"/g, '"');
    return {
      area: head[2],
      name: clean(head[3]),
      about: clean(head[4]),
      cost: clean(block.match(new RegExp("Tradeoff = " + text))?.[1]),
      preset: block.match(/Preset = Preset\.(\w+)/)?.[1],
    };
  });
  if (tweaks.length !== expected) throw new Error(`Read ${tweaks.length} of ${expected} tweaks`);
  return tweaks;
}

function catalogPlugin() {
  return {
    name: "coretune-catalog",
    transformIndexHtml: {
      order: "pre",
      handler(html) {
        const tweaks = readTweaks();
        const count = (area) => tweaks.filter((t) => t.area === area).length;
        const list = Object.entries(labels).map(([area, label]) => `
          <section class="group" data-area="${area}">
            <h3>${label}</h3>
            <ul>${tweaks.filter((t) => t.area === area).map((t) => `
              <li><h4>${escape(t.name)}</h4>${t.preset ? `<span class="tag">${t.preset === "Max" ? "Max performance" : "Recommended"}</span>` : ""}
                <p>${escape(t.about)}</p>${t.cost ? `<p class="cost">${escape(t.cost)}</p>` : ""}</li>`).join("")}
            </ul>
          </section>`).join("");
        const tabs = [["", "All", tweaks.length], ...Object.entries(labels).map(([a, l]) => [a, l, count(a)])]
          .map(([a, l, n], i) => `<button type="button" data-area="${a}" aria-pressed="${i === 0}">${l} <span>${n}</span></button>`).join("");
        return html.replaceAll("%COUNT%", tweaks.length).replace("<!--tabs-->", tabs).replace("<!--tweaks-->", list);
      },
    },
  };
}

export default defineConfig({
  plugins: [catalogPlugin()],
  server: { fs: { allow: [".."] } },
  build: { target: "es2022", rollupOptions: { input: ["index.html", "404.html"] } },
});
