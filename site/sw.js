// Key-View PWA Service Worker — offline shell cache, zero tracking.
const CACHE = "keyview-pwa-v1.3.1";
const SHELL = [
  "/",
  "/index.html",
  "/styles.css",
  "/app.js",
  "/privacy.html",
  "/manifest.webmanifest",
  "/favicon.svg",
  "/assets/branding/keyview-orb-64.png",
  "/assets/branding/icon-192.png",
  "/assets/official/ionity-wordmark-transparent-dark.svg"
];

self.addEventListener("install", (e) => {
  e.waitUntil(caches.open(CACHE).then((c) => c.addAll(SHELL)).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (e) => {
  e.waitUntil(
    caches.keys().then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k)))).then(() => self.clients.claim())
  );
});

self.addEventListener("fetch", (e) => {
  if (e.request.method !== "GET") return;
  const url = new URL(e.request.url);
  if (url.origin !== self.location.origin || url.pathname.startsWith("/_mcp")) return;
  e.respondWith(
    fetch(e.request).then((res) => {
      if (res && res.ok) {
        const copy = res.clone();
        caches.open(CACHE).then((c) => c.put(e.request, copy));
      }
      return res;
    }).catch(() => caches.match(e.request))
  );
});
