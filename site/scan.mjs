// Scans the released CoreTune.exe on VirusTotal and records a clean result in scans.json, which the site shows.
// Needs a free VirusTotal key in VIRUSTOTAL_API_KEY. Fails when something is found, so that GitHub sends an email.
import { createHash } from "node:crypto";
import { appendFileSync, readFileSync, writeFileSync } from "node:fs";

const key = process.env.VIRUSTOTAL_API_KEY;
const api = process.env.VIRUSTOTAL_API ?? "https://www.virustotal.com/api/v3";
const pause = Number(process.env.SCAN_PAUSE_MS ?? 20000); // A free key allows four requests a minute.
const list = new URL("scans.json", import.meta.url);
const { version, sha256 } = JSON.parse(readFileSync(new URL("released.json", import.meta.url), "utf8"));
const page = `https://www.virustotal.com/gui/file/${sha256}`;

const wait = () => new Promise((done) => setTimeout(done, pause));
function say(text) {
  console.log(text);
  if (process.env.GITHUB_STEP_SUMMARY) appendFileSync(process.env.GITHUB_STEP_SUMMARY, text + "\n\n");
}

async function ask(path, options = {}, missingIsFine = false) {
  for (let attempt = 1; ; attempt++) {
    const answer = await fetch(path.startsWith("http") ? path : api + path, { ...options, headers: { "x-apikey": key, accept: "application/json" } });
    if (answer.ok) return (await answer.json()).data;
    if (answer.status === 404 && missingIsFine) return null;
    if (answer.status === 401) throw new Error("VirusTotal does not accept the key. Check the secret VIRUSTOTAL_API_KEY.");
    if (attempt === 5 || (answer.status !== 429 && answer.status < 500)) throw new Error(`VirusTotal says ${answer.status} for ${new URL(answer.url).pathname}`);
    await wait(); // Busy, or too many requests.
  }
}

/** Sends the file, or asks for a fresh scan if VirusTotal has it already. Returns the number of the scan. */
async function start() {
  if (await ask(`/files/${sha256}`, {}, true)) return (await ask(`/files/${sha256}/analyse`, { method: "POST" })).id;

  const download = await fetch(process.env.APP_URL ?? `https://github.com/Ninebolt-Studios/CoreTune/releases/download/v${version}/CoreTune.exe`);
  if (!download.ok) throw new Error(`Could not download version ${version} (${download.status})`);
  const bytes = Buffer.from(await download.arrayBuffer());
  const actual = createHash("sha256").update(bytes).digest("hex");
  if (actual !== sha256) throw new Error(`The download is not the file on the site. Expected ${sha256}, got ${actual}`);

  const form = new FormData();
  form.append("file", new Blob([bytes]), "CoreTune.exe");
  // Files over 32 MB need an address of their own.
  return (await ask(await ask("/files/upload_url"), { method: "POST", body: form })).id;
}

async function result(id) {
  for (let i = 0; i < 60; i++) {
    await wait();
    const scan = (await ask(`/analyses/${id}`)).attributes;
    if (scan.status === "completed") return scan;
  }
  throw new Error("VirusTotal took too long. Run this again later.");
}

async function main() {
  if (!key) return say("No VirusTotal key yet, so nothing was scanned. Add the secret VIRUSTOTAL_API_KEY to turn this on.");

  const { stats, results, date } = await result(await start());
  const found = Object.entries(results ?? {}).filter(([, r]) => r.category === "malicious" || r.category === "suspicious");
  const count = Math.max(stats.malicious + stats.suspicious, found.length);
  const looked = stats.undetected + stats.harmless + count;

  const scans = JSON.parse(readFileSync(list, "utf8"));
  // Too few answers say nothing, so they don't count as clean either.
  const clean = count === 0 && looked >= 30;
  if (clean) scans[sha256] = new Date(date * 1000).toISOString().slice(0, 10);
  else delete scans[sha256];
  writeFileSync(list, JSON.stringify(scans, null, 2) + "\n");

  if (clean) return say(`CoreTune ${version}: no detections by ${looked} scanners. ${page}`);
  process.exitCode = 1;
  if (count === 0) return say(`CoreTune ${version}: only ${looked} scanners answered, so the site shows no result. Run this again later. ${page}`);
  say(`CoreTune ${version}: flagged by ${count} of ${looked} scanners, so the site shows no result. ${page}`);
  for (const [name, r] of found) say(`- ${name}: ${r.result ?? r.category}`);
}

await main();
