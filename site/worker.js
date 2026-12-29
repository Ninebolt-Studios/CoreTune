// Serves the built site in site/live from one fixed commit of the public repository.
// A fixed commit never changes, so Cloudflare can keep the files for as long as it likes.
const COMMIT = "5f27c6c39207af8a659ef6c2631754d90e8085ba";
// The second one is used when the first one fails.
const SOURCES = [
  `https://cdn.jsdelivr.net/gh/Ninebolt-Studios/CoreTune@${COMMIT}/site/live`,
  `https://raw.githubusercontent.com/Ninebolt-Studios/CoreTune/${COMMIT}/site/live`,
];

const TYPES = {
  html: "text/html; charset=utf-8", css: "text/css; charset=utf-8", js: "text/javascript; charset=utf-8",
  svg: "image/svg+xml", png: "image/png", woff2: "font/woff2",
};
const HEADERS = {
  "X-Content-Type-Options": "nosniff",
  "Referrer-Policy": "strict-origin-when-cross-origin",
  "X-Frame-Options": "DENY",
  "Content-Security-Policy": "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'",
};
const FILE = /^\/(favicon\.svg|og\.png|assets\/[\w-]+\.(?:css|js|woff2))$/;

async function load(path) {
  for (const source of SOURCES) {
    try {
      const file = await fetch(source + path, { cf: { cacheEverything: true, cacheTtlByStatus: { "200-299": 31536000, "300-599": 0 } } });
      if (file.ok) return file;
      await file.body?.cancel();
    } catch {} // Try the next source.
  }
  return null;
}

async function serve(path, status, cache) {
  const file = await load(path);
  if (!file) return new Response("The site is briefly unavailable. Please try again.", { status: 502, headers: { ...HEADERS, "Cache-Control": "no-store" } });
  return new Response(file.body, {
    status,
    headers: { ...HEADERS, "Content-Type": TYPES[path.split(".").pop()], "Cache-Control": cache },
  });
}

export default {
  async fetch(request) {
    if (request.method !== "GET" && request.method !== "HEAD") return new Response(null, { status: 405, headers: { Allow: "GET, HEAD" } });
    const { hostname, pathname } = new URL(request.url);
    if (hostname.endsWith(".workers.dev")) return Response.redirect(`https://coretune.cookielauncher.org${pathname}`, 301);
    if (pathname === "/" || pathname === "/index.html") return serve("/index.html", 200, "public, max-age=300");
    if (!FILE.test(pathname)) return serve("/404.html", 404, "no-store");
    return serve(pathname, 200, pathname.startsWith("/assets/") ? "public, max-age=31536000, immutable" : "public, max-age=86400");
  },
};
