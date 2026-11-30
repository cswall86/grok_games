// ESM on purpose. The old function used require/exports while package.json
// set "type": "module", so the host crashed before the first beat.
//
// Default model is claude-sonnet-4-6: still an active Claude API id (checked
// Nov 2026) and it does not think unless asked, so the story JSON fits in
// max_tokens. claude-sonnet-5-5 is the current Sonnet. It rejects
// thinking.type "disabled"; "between_tools" is the switch that skips up-front
// thinking when the request has no tools.

const DEFAULT_MODEL = "claude-sonnet-4-6";
const DEFAULT_MAX_TOKENS = 4096;

export function resolveUpstream(env, incoming) {
  const model = (env.ANTHROPIC_MODEL || DEFAULT_MODEL).trim() || DEFAULT_MODEL;
  const maxTokens = clampTokens(env.ANTHROPIC_MAX_TOKENS);
  const body = {
    model,
    max_tokens: maxTokens,
    system: incoming.system,
    messages: incoming.messages,
  };
  const thinking = thinkingFor(model);
  if (thinking) body.thinking = thinking;
  return {
    version: (env.ANTHROPIC_VERSION || "").trim() || versionFor(model),
    body,
  };
}

function thinkingFor(model) {
  if (model === "claude-sonnet-5-5") return { type: "between_tools" };
  if (model === "claude-sonnet-5") return { type: "disabled" };
  return null;
}

function versionFor(model) {
  if (model === "claude-sonnet-5-5" || model === "claude-sonnet-5") return "2026-10-21";
  return "2023-06-01";
}

function clampTokens(raw) {
  const n = raw == null || raw === "" ? DEFAULT_MAX_TOKENS : Number(raw);
  if (!Number.isFinite(n)) return DEFAULT_MAX_TOKENS;
  return Math.max(256, Math.min(8192, Math.round(n)));
}

function corsHeaders(env) {
  const origin = (env.INKBOUND_ALLOWED_ORIGIN || "*").trim() || "*";
  return {
    "Access-Control-Allow-Origin": origin,
    "Access-Control-Allow-Methods": "POST, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type",
    "Access-Control-Max-Age": "86400",
    Vary: "Origin",
  };
}

function json(status, payload, headers) {
  return {
    statusCode: status,
    headers: { ...headers, "Content-Type": "application/json" },
    body: JSON.stringify(payload),
  };
}

function readBody(event) {
  if (!event || event.body == null) return "";
  if (event.isBase64Encoded) return Buffer.from(event.body, "base64").toString("utf8");
  return event.body;
}

export async function handler(event, second, fetchImpl = globalThis.fetch) {
  // Netlify calls handler(event, context). Tests pass a plain env object.
  const env = isEnv(second) ? second : process.env;
  const headers = corsHeaders(env);
  const method = (event && event.httpMethod) || "GET";
  if (method === "OPTIONS") return { statusCode: 204, headers, body: "" };
  if (method !== "POST") {
    return { statusCode: 405, headers, body: "Method not allowed" };
  }

  const key = env.ANTHROPIC_API_KEY;
  if (!key) return json(500, { error: { message: "Server is missing ANTHROPIC_API_KEY" } }, headers);

  let incoming;
  try {
    incoming = JSON.parse(readBody(event) || "");
  } catch {
    return json(400, { error: { message: "Request body must be JSON" } }, headers);
  }

  const parsed = sanitize(incoming);
  if (parsed.error) return json(400, { error: { message: parsed.error } }, headers);

  const upstream = resolveUpstream(env, parsed);
  try {
    const res = await fetchImpl("https://api.anthropic.com/v1/messages", {
      method: "POST",
      headers: {
        "content-type": "application/json",
        "x-api-key": key,
        "anthropic-version": upstream.version,
      },
      body: JSON.stringify(upstream.body),
    });
    const text = await res.text();
    return {
      statusCode: res.status,
      headers: { ...headers, "Content-Type": "application/json" },
      body: text,
    };
  } catch {
    return json(500, { error: { message: "The model service could not be reached" } }, headers);
  }
}

function isEnv(value) {
  if (!value || typeof value !== "object" || typeof value.waitUntil === "function") return false;
  return (
    Object.prototype.hasOwnProperty.call(value, "ANTHROPIC_API_KEY") ||
    Object.prototype.hasOwnProperty.call(value, "ANTHROPIC_MODEL") ||
    Object.prototype.hasOwnProperty.call(value, "INKBOUND_ALLOWED_ORIGIN")
  );
}

function sanitize(incoming) {
  if (!incoming || typeof incoming.system !== "string" || !Array.isArray(incoming.messages)) {
    return { error: "Expected system and messages" };
  }
  if (incoming.system.length === 0 || incoming.system.length > 20000) {
    return { error: "System prompt is missing or too long" };
  }
  if (incoming.messages.length < 1 || incoming.messages.length > 4) {
    return { error: "messages must contain 1 to 4 items" };
  }
  const messages = [];
  for (const message of incoming.messages) {
    if (!message || (message.role !== "user" && message.role !== "assistant") || typeof message.content !== "string") {
      return { error: "Each message needs role and string content" };
    }
    if (message.content.length > 20000) return { error: "Message content is too long" };
    messages.push({ role: message.role, content: message.content });
  }
  return { system: incoming.system, messages };
}
