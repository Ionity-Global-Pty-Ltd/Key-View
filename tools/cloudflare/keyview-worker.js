// Key-View edge worker — serves the Key-View site (hosted on GitHub Pages) at https://key-scan.ionity.co.za
// The source of truth stays the public GitHub repo / GitHub Pages deployment; this worker only proxies GET/HEAD.
const ORIGIN = "https://ionity-global-pty-ltd.github.io";
const BASE = "/Key-View";

export default {
  async fetch(request) {
    const url = new URL(request.url);
    if (url.pathname === "/CNAME" || url.pathname === "/.git" || url.pathname.startsWith("/.git/")) {
      return new Response("Not found", { status: 404, headers: { "content-type": "text/plain; charset=utf-8" } });
    }
    const method = request.method === "HEAD" ? "HEAD" : "GET";
    const path = url.pathname === "/" ? "/" : url.pathname;
    const target = ORIGIN + BASE + path + url.search;
    const upstream = await fetch(target, {
      method,
      redirect: "follow",
      headers: { "user-agent": "Key-View-Edge/1.1 (+https://key-scan.ionity.co.za)" },
    });
    const headers = new Headers(upstream.headers);
    headers.set("x-served-by", "ionity-edge");
    headers.delete("set-cookie");
    if (upstream.ok) headers.set("cache-control", "public, max-age=300");
    return new Response(method === "HEAD" ? null : upstream.body, {
      status: upstream.status,
      statusText: upstream.statusText,
      headers,
    });
  },
};
