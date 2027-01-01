// Every page of the site. What it says is available comes from released.json, which is written when a version is
// released, so the site can't promise more than the download has. Everything newer is marked as coming.
import { readFileSync } from "node:fs";
import { pc } from "./pc.js";

const read = (name) => readFileSync(new URL(name, import.meta.url), "utf8");
const released = JSON.parse(read("released.json"));
const latest = JSON.parse(read("catalog.json"));
const nextVersion = read("../Directory.Build.props").match(/<Version>([\d.]+)</)[1];

export const site = "https://coretune.cookielauncher.org";
const repo = "https://github.com/Ninebolt-Studios/CoreTune";
const download = `${repo}/releases/download/v${released.version}/CoreTune.exe`;
const notes = `${repo}/releases/tag/v${released.version}`;
const short = (v) => v.replace(/\.0$/, "");
const older = (a, b) => a.localeCompare(b, "en", { numeric: true }) < 0;
const soonIn = short(nextVersion);
const has = (version) => !older(released.version, version);
const size = `About ${Math.round(released.size / 1e7) * 10} MB`;
const longDate = (date) => new Date(`${date}T12:00:00Z`).toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric" });
const day = longDate(released.date);
// Files that VirusTotal found nothing in, by checksum. A new release is not in the list until somebody has scanned it.
const scanned = JSON.parse(read("scans.json"))[released.sha256];
const report = `https://www.virustotal.com/gui/file/${released.sha256}`;

const areas = { Gaming: "Gaming", Graphics: "Graphics card", Network: "Network", Processes: "Processes", Privacy: "Privacy", Background: "Background", Look: "Look and feel" };
const brands = { Nvidia: "NVIDIA", Amd: "AMD", Intel: "Intel" };
const presets = { Recommended: "Recommended", Max: "Max performance" };
const costs = { Security: "Lowers security", Battery: "Uses more battery", Feature: "Turns off a feature", Small: "Small downside" };
const needs = { Explorer: "Restart Explorer to see it", SignOut: "Sign out to finish", Reboot: "Restart to finish" };
const windows = { 22000: "Windows 11", 22621: "Windows 11 22H2 or later", 22631: "Windows 11 23H2 or later", 26100: "Windows 11 24H2 or later" };

const text = (s) => String(s).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
const list = (items) => items.map((i) => `<li>${i}</li>`).join("");
const lookup = (table, key) => table[key] ?? (() => { throw new Error(`No label for ${key}`); })();
const count = (n, one) => `${n} ${one}${n === 1 ? "" : "s"}`;

// Shipped tweaks as they are in the download, but with the current kinds of downside, which older versions did not have.
const now = new Map(latest.tweaks.map((t) => [t.id, t]));
const shippedIds = new Set(released.catalog.tweaks.map((t) => t.id));
const shipped = released.catalog.tweaks.map((t) => ({ ...t, cost: now.get(t.id)?.cost ?? t.cost ?? (t.tradeoff ? "Small" : "None") }));
const coming = latest.tweaks.filter((t) => !shippedIds.has(t.id)).map((t) => ({ ...t, soon: true }));
const all = [...shipped, ...coming];
const hasPacks = shipped.some((t) => t.category === "Graphics");
const soon = (yes) => yes ? "" : ` <span class="soon">Coming in ${soonIn}</span>`;
const costTag = (t) => t.cost === "None" ? "" : `<span class="tag ${t.cost.toLowerCase()}">${lookup(costs, t.cost)}</span>`;

function tweak(t) {
  const facts = [
    t.inPack ? `In the ${lookup(brands, t.gpu)} pack` : t.preset === "Optional" ? "In no preset" : `Preset: ${lookup(presets, t.preset)}`,
    t.minBuild && lookup(windows, t.minBuild), t.needs !== "Nothing" && lookup(needs, t.needs),
  ].filter(Boolean);
  return `<li class="tweak" id="tweak-${t.id}" data-preset="${t.preset}" data-cost="${t.cost}" data-build="${t.minBuild ?? 0}"><details>
    <summary>${t.gpu ? `${lookup(brands, t.gpu)}: ` : ""}${text(t.name)} ${costTag(t)}${soon(!t.soon)}</summary>
    <p>${text(t.description)}</p>${t.tradeoff ? `<p class="cost">${text(t.tradeoff)}</p>` : ""}
    <ul>${list(t.changes.map((c) => `<code>${text(c).replace(/\\/g, "\\<wbr>")}</code>`))}</ul>
    <p>${facts.join(". ")}.</p><p><a class="share" href="#tweak-${t.id}">Copy link to this tweak</a></p></details></li>`;
}

const inPreset = (name) => shipped.filter((t) => t.preset === "Recommended" || (name === "Max" && t.preset === "Max"));
const byArea = (items) => Object.entries(areas).map(([a, label]) => [label, items.filter((t) => t.category === a).length]).filter(([, n]) => n);

function presetCard(name, who, does) {
  const items = inPreset(name);
  const bad = items.filter((t) => t.cost !== "None").sort((a, b) => Object.keys(costs).indexOf(a.cost) - Object.keys(costs).indexOf(b.cost));
  const risky = bad.filter((t) => t.cost === "Security");
  const drains = bad.filter((t) => t.cost === "Battery");
  const later = latest.tweaks.filter((t) => t.preset === "Recommended" || (name === "Max" && t.preset === "Max")).length;
  return `<div class="up ${name.toLowerCase()}">
    <h3>${lookup(presets, name)}</h3><p class="big">${count(items.length, "tweak")}</p>
    <p>${does}</p><p><strong>For:</strong> ${who}</p>
    ${risky.length ? `<p class="alert"><strong>Lowers security.</strong> This preset turns off Memory Integrity, a Windows security feature that can slow games down. Untick it if you want to keep it.</p>` : ""}
    ${drains.length ? `<p class="alert"><strong>On a laptop:</strong> ${drains.length > 3 ? `${drains.length} of these use more battery. Untick them if that matters to you.` : `untick ${drains.map((t) => text(t.name)).join(" and ")} to save battery.`}</p>` : ""}
    <details><summary>What it changes, and the downsides</summary>
      <ul>${list(byArea(items).map(([label, n]) => `${label}: ${n}`))}</ul>
      <ul class="bad">${list(bad.map((t) => `<strong>${text(t.name)}</strong> ${costTag(t)}<br>${text(t.tradeoff)}`))}</ul></details>
    ${later !== items.length ? `<p class="note">${count(later, "tweak")} in ${soonIn}.</p>` : ""}
  </div>`;
}

const logo = `<svg viewBox="0 0 32 20" aria-hidden="true"><rect width="32" height="20" rx="10"/><circle cx="22" cy="10" r="6.5"/></svg>`;
const links = [["/#presets", "Presets"], ["/#tweaks", "Tweaks"], ["/#partners", "Partners"], ["/#questions", "Questions"], [repo, "GitHub"]];
const nav = links.map(([href, label]) => `<a href="${href}">${label}</a>`).join("");
const getIt = (extra = "") => `<a class="button get" href="${download}">Download for Windows</a><button class="button copy" type="button" data-copy="${site}/">Copy link for your PC</button>${extra}`;

function page({ path, title, description, body, extra = "", robots = "" }) {
  const url = site + path;
  return `<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width">
  <title>${text(title)}</title>
  <meta name="description" content="${text(description)}">${robots}
  <meta name="theme-color" content="#ffc933">
  <meta property="og:type" content="website">
  <meta property="og:title" content="${text(title)}">
  <meta property="og:description" content="${text(description)}">
  <meta property="og:url" content="${url}">
  <meta property="og:image" content="${site}/og.png">
  <meta name="twitter:card" content="summary_large_image">
  <link rel="canonical" href="${url}">
  <link rel="icon" href="/favicon.svg">
  <link rel="stylesheet" href="/src/style.css">
  <script type="module" src="/src/main.js"></script>${extra}
</head>
<body>
  <a class="skip" href="#content">Skip to content</a>
  <header class="top">
    <a class="logo" href="/">${logo}CoreTune</a>
    <nav aria-label="Main">${nav}</nav>
    <a class="button small" href="/#download">Download</a>
    <details class="menu"><summary>Menu</summary><nav aria-label="Main">${nav}<a href="/#download">Download</a></nav></details>
  </header>
  <main id="content">
${body}
  </main>
  <footer>
    <p>CoreTune is made by the CoreTune team. Our partner <a href="https://cookielauncher.org/">Cookie Launcher</a> hosts this website on its address.</p>
    <p class="links"><a href="${repo}">Source code</a><a href="${repo}/issues">Report a problem</a><a href="/undo/">How undo works</a><a href="/nvidia-settings/">NVIDIA settings</a><a href="/reduce-windows-processes/">Fewer processes</a><a href="/privacy/">Privacy</a></p>
    <p>MIT license. Not affiliated with Microsoft. Windows is a trademark of Microsoft.</p>
  </footer>
</body>
</html>
`;
}

/** The size of a PNG is in its first bytes. */
function pngSize(file) {
  const bytes = readFileSync(new URL(`public/app/${file}.png`, import.meta.url));
  return `width="${bytes.readUInt32BE(16)}" height="${bytes.readUInt32BE(20)}"`;
}
const picture = (file, alt, title, about, out) => `<figure><img src="/app/${file}.png" ${pngSize(file)} loading="lazy" alt="${alt}"><figcaption><strong>${title}</strong>${soon(out)}<br>${about}</figcaption></figure>`;

const home = () => page({
  path: "/",
  title: "CoreTune: free Windows tweaker for games, with undo",
  description: `A free, open source tweaker for Windows 10 and 11. ${shipped.length} tweaks for games, privacy and clutter. Every tweak can be undone.`,
  extra: `
  <script type="application/ld+json">${JSON.stringify({
    "@context": "https://schema.org", "@type": "SoftwareApplication", name: "CoreTune", applicationCategory: "UtilitiesApplication",
    operatingSystem: "Windows 10, Windows 11", softwareVersion: released.version, datePublished: released.date, fileSize: `${Math.round(released.size / 1e6)} MB`,
    url: `${site}/`, downloadUrl: download, releaseNotes: notes, license: "https://opensource.org/license/mit", isAccessibleForFree: true,
    offers: { "@type": "Offer", price: "0", priceCurrency: "USD" }, publisher: { "@type": "Organization", name: "CoreTune", url: `${site}/` },
  }).replace(/</g, "\\u003c")}</script>`,
  body: `
    <section class="tour">
      <div class="pin">
        <div class="stage" aria-hidden="true"><div class="pc">${pc}</div></div>
        <div class="captions">
          <div class="cap c0">
            <h1>Tune Windows for games. Undo it any time.</h1>
            <p>A free, open source tweaker with ${shipped.length} tweaks${hasPacks ? " for games, graphics cards, Wi-Fi and background clutter" : " for games, privacy and background clutter"}. Every tweak can be undone. Removed apps and deleted files can't.</p>
            <p class="actions">${getIt(`<a class="button line" href="${repo}">View the source</a>`)}</p>
            <p class="fine"><strong>Early version ${short(released.version)}.</strong> Create a restore point first. <a href="#download">Why Windows warns you</a></p>
          </div>
          <div class="cap c1"><h2>Graphics card</h2><p>It finds your card and gives you the pack for NVIDIA, AMD or Intel, through the driver's own settings.${soon(hasPacks)}</p></div>
          <div class="cap c2"><h2>Wi-Fi and Ethernet</h2><p>No more adapters dozing off in the middle of a match. It only sets values that your own driver offers.${soon(hasPacks)}</p></div>
          <div class="cap c3"><h2>Processes</h2><p>Group Windows services together and turn off the ones you never use.${soon(hasPacks)}</p></div>
          <div class="cap c4"><h2>Undo all tweaks</h2><p>One click, and your settings are back to what they were before.</p></div>
        </div>
      </div>
    </section>

    <section class="download" id="download">
      <div>
        <h2>Download</h2>
        <p class="actions">${getIt()}</p>
        ${scanned ? `<p class="scan"><svg viewBox="0 0 20 20" aria-hidden="true"><circle cx="10" cy="10" r="10"/><path d="M5.5 10.5l3 3 6-7"/></svg><span>No detections on VirusTotal on ${longDate(scanned)}. <a href="${report}">See the report</a></span></p>` : ""}
        <dl>
          <div><dt>Version</dt><dd>${released.version}, an early version</dd></div>
          <div><dt>Released</dt><dd>${day}. <a href="${notes}">What's new</a></dd></div>
          <div><dt>Size</dt><dd>${size}. One file, nothing to install</dd></div>
          <div><dt>Needs</dt><dd>Windows 10 or 11, 64-bit</dd></div>
          <div><dt>SHA-256</dt><dd><code>${released.sha256}</code> <button class="plain" type="button" data-copy="${released.sha256}">Copy</button>${scanned ? "" : `<br><a href="${report}">Look it up on VirusTotal</a>`}</dd></div>
        </dl>
      </div>
      <ol>
        <li><strong>Create a restore point first.</strong> The button is at the bottom left of the app. If anything goes wrong, even outside CoreTune, Windows can go back to it.</li>
        <li><strong>Windows will warn you.</strong> CoreTune isn't code-signed, because certificates cost money and this is free. Check that the SHA-256 matches, then choose "More info" and "Run anyway".</li>
        <li><strong>It asks for administrator rights.</strong> Many of these settings apply to the whole PC, and Windows only lets administrators change them.</li>
      </ol>
    </section>

    <section class="app" id="app">
      <h2 class="up">What it looks like</h2>
      <div class="shots" tabindex="0" role="group" aria-label="Pictures of the app">
        ${picture("quick-tune", "The Quick tune page with a list of tweaks and checkboxes", "Quick tune", "Pick a preset, untick what you don't want, apply.", true)}
        ${picture("gpu-pack", "The Graphics card page with four AMD tweaks and a button to apply the pack", "Graphics card pack", "One click for your card. Shown with a Radeon.", hasPacks)}
        ${picture("before-and-after", "The Before and after page with process, memory and CPU numbers", "Before and after", "Measured on your own PC. The numbers here come from a busy test server without a restart, so they prove nothing.", has("0.5.0"))}
        ${picture("undo", "The message after undoing all tweaks", "Undo all tweaks", "Every setting goes back to your own earlier value.", true)}
      </div>
      ${has("0.5.0") ? "" : `<p class="note">These pictures show version ${soonIn}. Version ${short(released.version)} looks almost the same, but has no search, setups, graphics, network or process pages.</p>`}
    </section>

    <section class="partner" id="partners">
      <h2 class="up">Our partners</h2>
      <div class="card">
        <div>
          <p class="who"><img src="/partner/cookie.png" width="40" height="40" alt="">Minecraft launcher</p>
          <h3>Cookie Launcher</h3>
          <p>A free Minecraft launcher with its own crystal PvP mods, main menu and skin editor.</p>
          <p class="actions"><a class="button" href="https://cookielauncher.org/">Visit Cookie Launcher</a></p>
        </div>
        <img class="shot" src="/partner/launcher.webp" width="1280" height="800" loading="lazy" alt="The home screen of Cookie Launcher, with a Launch button and Minecraft versions">
      </div>
    </section>

    <section class="presets" id="presets">
      <h2 class="up">Two presets</h2>
      <div class="pair">
        ${presetCard("Recommended", "any PC you play on.", "Turns on Game Mode and GPU scheduling, and turns off background recording, mouse acceleration, ads and tracking.")}
        ${presetCard("Max", "desktop PCs, if you accept the downsides.", "Everything in Recommended, plus less power saving, no animations and no Store apps in the background.")}
      </div>
    </section>

    <section class="tweaks" id="tweaks">
      <h2 class="up">All ${shipped.length} tweaks${coming.length ? `, and ${coming.length} more coming in ${soonIn}` : ""}</h2>
      <p class="lead up">Open one to see what it does, what it costs you, and exactly which settings it changes.</p>
      <div class="tools">
        <div class="tabs" role="group" aria-label="Area">${[["", "All", all.length], ...Object.entries(areas).map(([a, label]) => [a, label, all.filter((t) => t.category === a).length])]
          .map(([a, label, n]) => `<button type="button" data-area="${a}" aria-pressed="${a === ""}">${label} <span>${n}</span></button>`).join("")}</div>
        <div class="filters">
          <input id="find" type="search" placeholder="Find a tweak or setting" aria-label="Find a tweak or setting" autocomplete="off">
          <select id="show" aria-label="Show"><option value="">Every tweak</option><option value="recommended">In Recommended</option><option value="max">In Max performance</option><option value="none">No downsides</option><option value="laptop">Laptop-friendly</option></select>
          <select id="windows" aria-label="Windows version"><option value="">Windows 10 and 11</option><option value="10">Works on Windows 10</option><option value="11">Windows 11 only</option></select>
        </div>
      </div>
      <p class="none" role="status" hidden>No tweak matches that.</p>
      ${Object.entries(areas).map(([a, label]) => `<section class="group" data-area="${a}"><h3>${label}</h3><ul>${all.filter((t) => t.category === a).map(tweak).join("")}</ul></section>`).join("")}
      <p class="actions after">${getIt()}</p>
    </section>

    <section class="more">
      <div>
        <h2 class="up">Also in the box</h2>
        <ul>
          <li class="up"><strong>Startup apps.</strong> Turn off programs that open when you sign in.</li>
          <li class="up"><strong>Remove apps.</strong> Uninstall any of ${released.catalog.apps.length} preinstalled apps, like Clipchamp, Solitaire and Copilot.</li>
          <li class="up"><strong>Clean up.</strong> Clear temporary files, old update downloads and crash dumps.</li>
          <li class="up"><strong>Before and after.</strong> Compare processes, memory and background CPU use on your own PC.${soon(has("0.5.0"))}</li>
          <li class="up"><strong>Setups.</strong> Save your choices to a file and load them on your other PCs.${soon(has("0.5.0"))}</li>
        </ul>
      </div>
      <div>
        <h2 class="up">What it won't do</h2>
        <ul>
          <li class="up"><strong>Turn off Windows Update or Defender.</strong> Nor the CPU's security fixes.</li>
          <li class="up"><strong>Promise you a number.</strong> The gain depends on your PC and game. A tweak that only helps some PCs says so.</li>
          <li class="up"><strong>Phone home.</strong> The app collects nothing and sends nothing.</li>
        </ul>
      </div>
    </section>

    <section class="compare" id="compare">
      <h2 class="up">Compared with others</h2>
      <p class="lead up">These are good tools too. This is what their own pages say, checked in December 2026.</p>
      <div class="scroll up"><table>
        <thead><tr><td></td><th scope="col">CoreTune</th><th scope="col">WinUtil</th><th scope="col">O&amp;O ShutUp10</th><th scope="col">Sparkle</th></tr></thead>
        <tbody>
          <tr><th scope="row">Open source</th><td>Yes, MIT</td><td>Yes, MIT</td><td>Not stated</td><td>Yes, GPL</td></tr>
          <tr><th scope="row">Price</th><td>Free</td><td>Free</td><td>Free, or a paid Premium edition</td><td>Not stated</td></tr>
          <tr><th scope="row">Undo</th><td>Every tweak, to your own earlier value</td><td>Nearly every tweak, not always your exact earlier state</td><td>Yes, also to the state of the first start</td><td>Yes, one or all</td></tr>
          <tr><th scope="row">Exact settings shown</th><td>Yes, for every tweak</td><td>Yes, in its Tweak Explorer</td><td>Not stated</td><td>In its source code</td></tr>
          <tr><th scope="row">Telemetry in the app</th><td>None</td><td>None</td><td>Not checked</td><td>Not checked</td></tr>
          <tr><th scope="row">Best at</th><td>Games, with the downside of each tweak</td><td>Setting up a fresh PC and installing programs</td><td>Privacy settings</td><td>General clean-up</td></tr>
        </tbody>
      </table></div>
      <p class="note up">Sources: <a href="https://winutil.christitus.com/">WinUtil</a>, <a href="https://www.oo-software.com/en/shutup10">O&amp;O ShutUp10</a>, <a href="https://github.com/Parcoil/Sparkle">Sparkle</a>. Something wrong? <a href="${repo}/issues">Tell us</a>.</p>
    </section>

    <section class="questions" id="questions">
      <h2 class="up">Questions</h2>
      <div>
        <details><summary>How does undo work?</summary><p>CoreTune saves the old value of each setting on your PC before it changes it, and writes it back when you undo. Removed apps and deleted files are the exception: you can reinstall apps from the Microsoft Store, but cleaned files are gone. <a href="/undo/">More about undo</a></p></details>
        <details><summary>Should I undo the tweaks before I delete CoreTune?</summary><p>Yes, if you want your old settings back. The tweaks stay when you delete the app, because they are ordinary Windows settings.</p></details>
        <details><summary>How do I remove CoreTune?</summary><p>Delete CoreTune.exe. To remove the undo history too, delete the folder %LocalAppData%\\CoreTune. There is no uninstaller, because nothing gets installed.</p></details>
        <details><summary>How do I update it?</summary><p>Download the new version and replace the old file. Your undo history stays. The app doesn't look for updates, because it never goes online.</p></details>
        <details><summary>What if Windows won't start?</summary><p>Switch the PC off while Windows is loading, three times in a row. Windows then opens its repair screen. Choose Troubleshoot, Advanced options, System Restore, and pick the restore point you made. You can also start Safe Mode from Startup Settings, open CoreTune and choose "Undo all tweaks".</p></details>
        <details><summary>Does it keep running in the background?</summary><p>No. You can close it and the tweaks stay. A big Windows update can reset some of them. Open CoreTune again, and Quick tune lists the preset tweaks that are off.</p></details>
        <details><summary>Can I use it on a work or school PC?</summary><p>Please don't, unless your IT department says so. Those PCs are managed for a reason, and these settings can clash with their rules.</p></details>
        <details><summary>Will an anti-cheat mind?</summary><p>CoreTune only changes Windows settings and never touches games. Some anti-cheats do require Memory Integrity, so leave that on if a game complains.</p></details>
      </div>
    </section>`,
});

const article = (o) => page({ ...o, body: `    <article class="text">\n${o.body}\n      <p class="actions">${getIt()}</p>\n    </article>` });

const privacy = () => page({
  path: "/privacy/", title: "Privacy | CoreTune", description: "What the CoreTune app and this website do with your data. The app sends nothing.",
  body: `    <article class="text">
      <h1>Privacy</h1>
      <h2>The app</h2>
      <p>CoreTune collects nothing and sends nothing. It has no account and no telemetry, and it never connects to the internet.</p>
      <p>It keeps these files on your PC, in the folder %LocalAppData%\\CoreTune:</p>
      <ul><li>your settings from before each tweak, so that undo works</li><li>your before and after measurements, from version 0.5</li></ul>
      <p>If you save a setup, the file holds only a list of tweak names. Delete the folder and nothing is left.</p>
      <h2>This website</h2>
      <p>Cloudflare delivers this site. Like any web host, it has to process your IP address and browser details for that.</p>
      <p>We use Cloudflare Web Analytics to count visits. It sets no cookies and doesn't follow you to other sites. We see totals, such as visits per page, country and browser. An ad blocker stops it, and the site works the same without it.</p>
      <p>The site stores nothing in your browser. There are no ads, forms or accounts.</p>
      <h2>Downloads</h2>
      <p>Downloads come from GitHub, so <a href="https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement">GitHub's privacy statement</a> applies there. If you follow the VirusTotal link, theirs applies.</p>
      <h2>Contact</h2>
      <p>CoreTune is made by the CoreTune team. Ask us anything in <a href="${repo}/issues">an issue on GitHub</a>. Issues are public, so don't put private details in them.</p>
      <p class="note">Last changed on 29 December 2026.</p>
    </article>`,
});

const undo = () => article({
  path: "/undo/", title: "How to undo CoreTune tweaks", description: "Undo one tweak or all of them, what can't be undone, and what to do if you already deleted CoreTune.",
  body: `      <h1>How to undo CoreTune</h1>
      <p>Before CoreTune changes a setting, it saves the value you had. Undo writes that value back. If the setting didn't exist before, undo removes it again.</p>
      <h2>Undo everything</h2>
      <p>Open CoreTune and choose <strong>Undo all tweaks</strong> at the bottom left. Restart your PC afterwards, because some settings are only read when Windows starts.</p>
      <h2>Undo one tweak</h2>
      <p>Open its page and turn the switch off.</p>
      <h2>What can't be undone</h2>
      <ul><li><strong>Removed apps.</strong> Install them again from the Microsoft Store.</li><li><strong>Deleted files.</strong> Clean up removes files for good. It keeps temporary files from the last 24 hours.</li></ul>
      <h2>If you already deleted CoreTune</h2>
      <p>Download it again. The undo history is in the folder %LocalAppData%\\CoreTune, and the app finds it by itself. If you deleted that folder too, turning a switch off sets the Windows default instead of your own old value.</p>
      <h2>If Windows won't start</h2>
      <p>Switch the PC off while Windows is loading, three times in a row, to get the repair screen. Then choose Troubleshoot, Advanced options, System Restore, and pick the restore point you made.</p>`,
});

const nvidia = () => article({
  path: "/nvidia-settings/", title: "NVIDIA Control Panel settings for games, explained", description: "Which global NVIDIA settings help in games, what each one costs, and how to set them by hand or with CoreTune.",
  body: `      <h1>NVIDIA settings for games</h1>
      <p>These are the settings in CoreTune's NVIDIA pack${hasPacks ? "" : `, which is coming in version ${soonIn}`}. You can also set them yourself: open the NVIDIA Control Panel and go to <strong>Manage 3D settings</strong>, <strong>Global settings</strong>.</p>
      ${latest.tweaks.filter((t) => t.gpu === "Nvidia" && t.changes.some((c) => c.startsWith("NVIDIA Control Panel"))).map((t) => `<h2>${text(t.name)}</h2>
      <p>${text(t.description)}</p>
      <ul>${list(t.changes.map((c) => `<strong>${text(c.replace("NVIDIA Control Panel, global: ", ""))}</strong>`))}</ul>
      <p><strong>Downside:</strong> ${text(t.tradeoff)}</p>`).join("\n      ")}
      <h2>What to expect</h2>
      <p>These settings make frame times steadier more often than they raise the average FPS. If your graphics card is already fully busy, "Prefer maximum performance" changes little. Try one at a time in a game you know well.</p>
      <h2>To go back</h2>
      <p>In the NVIDIA Control Panel, choose <strong>Restore</strong> on the same page. In CoreTune, turn the switch off, and your own earlier choice comes back.</p>`,
});

const processes = () => article({
  path: "/reduce-windows-processes/", title: "How to reduce Windows processes safely", description: "Why Windows shows so many processes, which ones you can safely group or turn off, and what that really gains you.",
  body: `      <h1>Reduce Windows processes safely</h1>
      <p>A fresh Windows PC runs well over a hundred processes. That looks bad, but most of them sleep and use no CPU at all. Fewer processes mostly means some memory back and fewer things that can wake up during a game. It rarely means more FPS.</p>
      <h2>Why there are so many</h2>
      <p>Since Windows 10 version 1703, PCs with more than 3.5 GB of memory run most services in a process of their own, called svchost.exe. Before that, services shared a few. <a href="https://learn.microsoft.com/windows/application-management/svchost-service-refactoring">Microsoft explains why</a>: if one service crashes, it doesn't take others with it.</p>
      <h2>Group the services again</h2>
      <p>This makes the biggest difference to the number. The value <code>SvcHostSplitThresholdInKB</code> under <code>HKLM\\SYSTEM\\<wbr>CurrentControlSet\\<wbr>Control</code> decides from how much memory Windows splits services up. Set it higher than the memory you have, and restart. The downside is the one Microsoft names: one crash can stop several services.</p>
      <h2>Turn off what you don't use</h2>
      <ul><li><strong>Startup apps</strong> are the best place to begin. Open Task Manager and look at the Startup page.</li>
        <li><strong>Services for things you don't have,</strong> such as Bluetooth, smart cards, Xbox or a printer. Each one has a price if you do use it.</li>
        <li><strong>Edge in the background.</strong> It can stay in memory after you close it.</li></ul>
      <h2>Leave these alone</h2>
      <p>Windows Update, Defender, Windows Audio, DHCP, DNS and anything whose name you don't know. Lists that promise "under 40 processes" break these sooner or later.</p>
      <h2>Do it in CoreTune</h2>
      <p>The Processes page has a switch for each of these, with its downside next to it${hasPacks ? "" : `. It is coming in version ${soonIn}`}. The before and after check shows what it gained on your PC.</p>`,
});

const lost = () => page({ path: "/404.html", title: "Page not found | CoreTune", description: "This page doesn't exist.", robots: '\n  <meta name="robots" content="noindex">',
  body: `    <article class="text"><h1>This page doesn't exist.</h1><p class="actions"><a class="button" href="/">Go to CoreTune</a></p></article>` });

export const pages = () => ({
  "index.html": home(), "privacy/index.html": privacy(), "undo/index.html": undo(),
  "nvidia-settings/index.html": nvidia(), "reduce-windows-processes/index.html": processes(), "404.html": lost(),
});
