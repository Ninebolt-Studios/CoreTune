// Serves the built site in site/live from the main branch of the public repository, so a push updates the site.
// The second source is used when the first one fails.
const SOURCES = [
  "https://raw.githubusercontent.com/Ninebolt-Studios/CoreTune/main/site/live",
  "https://cdn.jsdelivr.net/gh/Ninebolt-Studios/CoreTune@main/site/live",
];
const HOME = "https://coretune.cookielauncher.org";

// Only these kinds of files are served.
const TYPES = {
  html: "text/html; charset=utf-8", css: "text/css; charset=utf-8", js: "text/javascript; charset=utf-8",
  xml: "application/xml; charset=utf-8", txt: "text/plain; charset=utf-8", json: "application/json; charset=utf-8",
  svg: "image/svg+xml", png: "image/png", webp: "image/webp", woff2: "font/woff2",
};
const HEADERS = {
  "Strict-Transport-Security": "max-age=31536000",
  "X-Content-Type-Options": "nosniff",
  "Referrer-Policy": "strict-origin-when-cross-origin",
  "X-Frame-Options": "DENY",
  // The two Cloudflare addresses are its visitor statistics, which the privacy page explains.
  "Content-Security-Policy": "default-src 'self'; script-src 'self' https://static.cloudflareinsights.com; connect-src 'self' https://cloudflareinsights.com; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'",
};
// Folders and files with plain names. No dots except before the ending, so nothing outside site/live can be reached.
const PAGE = /^\/(?:[\w-]+\/)*$/;
const FILE = /^\/(?:[\w-]+\/)*[\w-]+\.(\w+)$/;

async function load(path) {
  // The names of files in assets change with their content, so those can be kept for a year.
  const keep = path.startsWith("/assets/") ? 31536000 : 60;
  let missing = false;
  for (const source of SOURCES) {
    try {
      const file = await fetch(source + path, { cf: { cacheEverything: true, cacheTtlByStatus: { "200-299": keep, "404": 30, "300-399": 0, "400-403": 0, "405-599": 0 } } });
      if (file.ok) return { file };
      missing ||= file.status === 404;
      await file.body?.cancel();
    } catch {} // Try the next source.
  }
  return { missing };
}

function send(file, path, status, cache) {
  return new Response(file.body, { status, headers: { ...HEADERS, "Content-Type": TYPES[path.split(".").pop()], "Cache-Control": cache } });
}

async function notFound() {
  const { file } = await load("/404.html");
  return file ? send(file, "/404.html", 404, "no-store") : new Response("Not found", { status: 404, headers: HEADERS });
}

export default {
  async fetch(request) {
    if (request.method !== "GET" && request.method !== "HEAD") return new Response(null, { status: 405, headers: { ...HEADERS, Allow: "GET, HEAD" } });
    const { hostname, pathname } = new URL(request.url);
    if (hostname.endsWith(".workers.dev")) return Response.redirect(HOME + pathname, 301);
    if (pathname.endsWith("/index.html")) return Response.redirect(HOME + pathname.slice(0, -10), 301);

    const path = PAGE.test(pathname) ? pathname + "index.html" : pathname;
    if (!TYPES[path.match(FILE)?.[1]]) {
      // /privacy is /privacy/ without its last character.
      if (PAGE.test(pathname + "/") && (await load(pathname + "/index.html")).file) return Response.redirect(HOME + pathname + "/", 301);
      return notFound();
    }
    const { file, missing } = await load(path);
    if (file) return send(file, path, 200, path.startsWith("/assets/") ? "public, max-age=31536000, immutable" : path.endsWith(".html") ? "public, max-age=60" : "public, max-age=3600");
    if (missing) return notFound();
    return new Response("The site is briefly unavailable. Please try again.", { status: 502, headers: { ...HEADERS, "Cache-Control": "no-store" } });
  },
};
