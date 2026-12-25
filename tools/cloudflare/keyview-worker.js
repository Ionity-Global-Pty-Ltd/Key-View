// Key-View Edge Worker (Cloudflare Free Tier) — key-view.ionity.co.za & key-scan.ionity.co.za
// 1. Serves the static Key-View PWA/site from GitHub Pages with hardened security headers.
// 2. Exposes a semi-hidden MCP JSON-RPC relay at /_mcp (not advertised in public nav).
//    Supports Key-View metadata tools + Neuromathway edge hints + authorised federation to mcp.ionity.co.za.
// Governance: Policy 986 AED · License AED 900 (Ionity brand/expansions) · MIT (Key-View core).

const ORIGIN = "https://ionity-global-pty-ltd.github.io";
const BASE = "/Key-View";
const HUB_MCP = "https://mcp.ionity.co.za";

const SECURITY_HEADERS = {
  "strict-transport-security": "max-age=31536000; includeSubDomains; preload",
  "x-content-type-options": "nosniff",
  "x-frame-options": "DENY",
  "referrer-policy": "strict-origin-when-cross-origin",
  "permissions-policy": "camera=(), microphone=(), geolocation=(), interest-cohort=()",
  "content-security-policy":
    "default-src 'self'; script-src 'self' 'unsafe-inline' https://static.cloudflareinsights.com; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; img-src 'self' data: https:; connect-src 'self' https://cloudflareinsights.com; manifest-src 'self'; frame-ancestors 'none'; base-uri 'self'",
  "x-served-by": "ionity-edge",
  "x-ionity-governance": "Policy-986-AED; License-AED-900; MIT-Core",
};

const MCP_TOOLS = [
  {
    name: "keyview_info",
    description: "Return Key-View by Ionity Global product metadata, version, downloads and capabilities.",
    inputSchema: { type: "object", properties: {}, additionalProperties: false },
  },
  {
    name: "keyview_neuromathway_hint",
    description: "Return static Neuro-Symbolic Neuromathway routing hints using optional cookie/context preference.",
    inputSchema: {
      type: "object",
      properties: { context: { type: "string" } },
      additionalProperties: false,
    },
  },
  {
    name: "ionity_mcp_hub_status",
    description: "Check live connectivity to the federated Ionity MCP Hub (mcp.ionity.co.za).",
    inputSchema: { type: "object", properties: {}, additionalProperties: false },
  },
];

function jsonRpcResult(id, result) {
  return new Response(JSON.stringify({ jsonrpc: "2.0", id: id ?? null, result }), {
    status: 200,
    headers: {
      "content-type": "application/json; charset=utf-8",
      "cache-control": "no-store",
      "x-robots-tag": "noindex, nofollow",
      "x-served-by": "ionity-edge-mcp",
    },
  });
}

function jsonRpcError(id, code, message) {
  return new Response(JSON.stringify({ jsonrpc: "2.0", id: id ?? null, error: { code, message } }), {
    status: 200,
    headers: {
      "content-type": "application/json; charset=utf-8",
      "cache-control": "no-store",
      "x-robots-tag": "noindex, nofollow",
    },
  });
}

async function handleMcp(request) {
  if (request.method === "OPTIONS") {
    return new Response(null, {
      status: 204,
      headers: {
        "access-control-allow-origin": "*",
        "access-control-allow-methods": "POST, OPTIONS",
        "access-control-allow-headers": "Content-Type, Authorization",
      },
    });
  }
  if (request.method !== "POST") {
    return new Response(JSON.stringify({ service: "keyview-edge-mcp", protocol: "MCP/JSON-RPC-2.0", method: "POST" }), {
      status: 200,
      headers: { "content-type": "application/json; charset=utf-8", "x-robots-tag": "noindex, nofollow" },
    });
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonRpcError(null, -32700, "Parse error");
  }

  const id = body?.id ?? null;
  const method = body?.method;
  if (!method) return jsonRpcError(id, -32600, "Invalid Request");
  if (String(method).startsWith("notifications/")) return new Response(null, { status: 204 });

  if (method === "initialize") {
    return jsonRpcResult(id, {
      protocolVersion: body?.params?.protocolVersion || "2024-11-05",
      capabilities: { tools: { listChanged: false } },
      serverInfo: { name: "keyview-edge-relay", version: "1.3.1" },
      instructions: "Key-View edge MCP relay (metadata-only). Run local KeyView.App.exe --mcp for full workstation scans.",
    });
  }
  if (method === "ping") return jsonRpcResult(id, {});
  if (method === "tools/list") return jsonRpcResult(id, { tools: MCP_TOOLS });

  if (method === "tools/call") {
    const tool = body?.params?.name;
    if (tool === "keyview_info") {
      const info = {
        name: "Key-View by Ionity Global",
        version: "1.3.0",
        license: "MIT (Core) · Policy 986 AED · License AED 900 (Ionity Brand & Expansions)",
        site: "https://key-view.ionity.co.za",
        repo: "https://github.com/Ionity-Global-Pty-Ltd/Key-View",
        release: "https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/latest",
        company: "Ionity Global (Pty) Ltd",
        contact: "ai@ionity.today",
        capabilities: ["smart-detection", "ssh", "certificates", "env-files", "localhost", "posture-score", "shadow-ai", "activity-log", "neuromathway-gat", "popia-sft-export", "stdio-mcp"],
      };
      return jsonRpcResult(id, { content: [{ type: "text", text: JSON.stringify(info) }], isError: false });
    }
    if (tool === "keyview_neuromathway_hint") {
      const cookie = request.headers.get("cookie") || "";
      const m = cookie.match(/kv_pref=([^;]+)/);
      const pref = body?.params?.arguments?.context || (m ? decodeURIComponent(m[1]) : "overview");
      const hint = {
        architecture: "Static Neuro-Symbolic Neuromathway (Symbolic + Vector + 1-hop GAT)",
        context: pref,
        recommendedLocalCommand: "KeyView.App.exe --mcp",
        governance: "POPIA de-identified · zero secret values",
      };
      return jsonRpcResult(id, { content: [{ type: "text", text: JSON.stringify(hint) }], isError: false });
    }
    if (tool === "ionity_mcp_hub_status") {
      try {
        const res = await fetch(`${HUB_MCP}/health`, { headers: { "user-agent": "Key-View-Edge/1.3.1" } });
        const txt = await res.text();
        return jsonRpcResult(id, { content: [{ type: "text", text: JSON.stringify({ hub: HUB_MCP, status: res.status, ok: res.ok, body: txt.slice(0, 300) }) }], isError: false });
      } catch (err) {
        return jsonRpcResult(id, { content: [{ type: "text", text: JSON.stringify({ hub: HUB_MCP, ok: false, error: String(err) }) }], isError: true });
      }
    }
    return jsonRpcResult(id, { content: [{ type: "text", text: `Unknown tool: ${tool}` }], isError: true });
  }

  return jsonRpcError(id, -32601, `Method not found: ${method}`);
}

export default {
  async fetch(request) {
    const url = new URL(request.url);
    if (url.pathname === "/_mcp" || url.pathname === "/_mcp/") {
      return handleMcp(request);
    }
    if (url.pathname === "/CNAME" || url.pathname === "/.git" || url.pathname.startsWith("/.git/")) {
      return new Response("Not found", { status: 404, headers: { "content-type": "text/plain; charset=utf-8" } });
    }

    const method = request.method === "HEAD" ? "HEAD" : "GET";
    const target = ORIGIN + BASE + url.pathname + url.search;
    const upstream = await fetch(target, {
      method,
      redirect: "follow",
      headers: { "user-agent": "Key-View-Edge/1.3.1 (+https://key-view.ionity.co.za)" },
    });

    const headers = new Headers(upstream.headers);
    headers.delete("set-cookie");
    for (const [k, v] of Object.entries(SECURITY_HEADERS)) headers.set(k, v);
    if (upstream.ok) {
      headers.set("cache-control", url.pathname.endsWith(".html") || url.pathname === "/" ? "public, max-age=180" : "public, max-age=3600");
    }
    return new Response(method === "HEAD" ? null : upstream.body, {
      status: upstream.status,
      statusText: upstream.statusText,
      headers,
    });
  },
};
