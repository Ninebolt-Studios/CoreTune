// Writes released.json for a release on GitHub, so that the site describes exactly what people can download.
// Run in a checkout of that release's tag: node site/release.mjs v0.5.0 > released.json
import { readFileSync } from "node:fs";

const tag = process.argv[2];
const answer = await fetch(`https://api.github.com/repos/Ninebolt-Studios/CoreTune/releases/tags/${tag}`, {
  headers: { Accept: "application/vnd.github+json", ...(process.env.GH_TOKEN && { Authorization: `Bearer ${process.env.GH_TOKEN}` }) },
});
if (!answer.ok) throw new Error(`GitHub says ${answer.status} for ${tag}`);
const release = await answer.json();
const app = release.assets.find((a) => a.name === "CoreTune.exe");
const sha256 = app?.digest?.match(/^sha256:([0-9a-f]{64})$/)?.[1];
if (!sha256) throw new Error(`${tag} has no CoreTune.exe with a checksum yet`);

const version = tag.replace(/^v/, "");
const built = readFileSync(new URL("../Directory.Build.props", import.meta.url), "utf8").match(/<Version>([\d.]+)</)[1];
if (built !== version) throw new Error(`The tag is ${tag}, but the app calls itself ${built}`);

process.stdout.write(JSON.stringify({
  version, date: release.published_at.slice(0, 10), size: app.size, sha256,
  catalog: JSON.parse(readFileSync(new URL("catalog.json", import.meta.url), "utf8")),
}, null, 1) + "\n");
