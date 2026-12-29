import { mkdirSync, writeFileSync } from "node:fs";
import { dirname } from "node:path";
import { defineConfig } from "vite";
import { pages, site } from "./pages.mjs";

// Vite wants real HTML files, so the pages are written next to this file first. They are not in Git.
const all = pages();
for (const [file, html] of Object.entries(all)) {
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, html);
}
const urls = Object.keys(all).filter((f) => f !== "404.html").map((f) => `${site}/${f.replace(/index\.html$/, "")}`);

export default defineConfig({
  build: { target: "es2022", rollupOptions: { input: Object.keys(all) } },
  plugins: [{
    name: "coretune-files",
    generateBundle() {
      this.emitFile({ type: "asset", fileName: "sitemap.xml", source: `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${urls.map((u) => `  <url><loc>${u}</loc></url>`).join("\n")}\n</urlset>\n` });
      this.emitFile({ type: "asset", fileName: "robots.txt", source: `User-agent: *\nAllow: /\n\nSitemap: ${site}/sitemap.xml\n` });
    },
  }],
});
