// Builds the site and copies it to live/, which the Worker serves from the main branch.
import { execSync } from "node:child_process";
import { cpSync, existsSync, readFileSync, readdirSync, rmSync } from "node:fs";

const files = (html) => new Set(readFileSync(html, "utf8").match(/assets\/[\w.-]+/g));
// Visitors can still have the previous page open, so its files stay for one more round.
const previous = existsSync("live/index.html") ? files("live/index.html") : new Set();

execSync("npm run build", { stdio: "inherit" });
cpSync("dist", "live", { recursive: true });
const current = new Set(readdirSync("dist/assets").map((f) => `assets/${f}`));
for (const f of readdirSync("live/assets")) {
  if (!current.has(`assets/${f}`) && !previous.has(`assets/${f}`)) rmSync(`live/assets/${f}`);
}
