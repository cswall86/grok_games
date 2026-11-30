// ESM on purpose. The old function used require/exports while package.json
// set "type": "module", so Node threw "require is not defined" as the file
// loaded. This file lives in netlify/functions, the folder netlify.toml names.
//
// The model and max_tokens are pinned here. A client cannot raise the token
// cap or pick a different model. The key is read from the environment only.
//
// Default model is claude-sonnet-4-6: still an active Claude API id (checked
// Nov 2026) and it does not think unless asked, so the story JSON fits in
// max_tokens. claude-sonnet-5-5 is the current Sonnet. It rejects
// thinking.type "disabled"; "between_tools" skips up-front thinking when the
// request has no tools.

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

export function mockEnabled(env) {
  const value = String(env.INKBOUND_MOCK || "").trim().toLowerCase();
  return value === "1" || value === "true" || value === "yes";
}

export async function handler(event, second, fetchImpl = globalThis.fetch) {
  // Netlify calls handler(event, context). Tests pass a plain env object.
  const env = isEnv(second) ? second : process.env;
  const headers = corsHeaders(env);
  if (mockEnabled(env)) headers["X-Inkbound-Mode"] = "mock";
  const method = (event && event.httpMethod) || "GET";
  if (method === "OPTIONS") return { statusCode: 204, headers, body: "" };
  if (method !== "POST") {
    return { statusCode: 405, headers, body: "Method not allowed" };
  }

  let incoming;
  try {
    incoming = JSON.parse(readBody(event) || "");
  } catch {
    return json(400, { error: { message: "Request body must be JSON" } }, headers);
  }

  const parsed = sanitize(incoming);
  if (parsed.error) return json(400, { error: { message: parsed.error } }, headers);

  // Local play without a key. The beats are a fixed chapter; meters and
  // endings still follow the beat numbers the game sends.
  if (mockEnabled(env)) {
    return {
      statusCode: 200,
      headers: { ...headers, "Content-Type": "application/json" },
      body: JSON.stringify(mockEnvelope(parsed)),
    };
  }

  const key = env.ANTHROPIC_API_KEY;
  if (!key) return json(500, { error: { message: "Server is missing ANTHROPIC_API_KEY" } }, headers);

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
    Object.prototype.hasOwnProperty.call(value, "INKBOUND_ALLOWED_ORIGIN") ||
    Object.prototype.hasOwnProperty.call(value, "INKBOUND_MOCK")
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

function mockEnvelope(incoming) {
  const user = incoming.messages[incoming.messages.length - 1].content;
  const found = user.match(/BEAT (\d+)\/(\d+)/);
  const n = found ? Number(found[1]) : 1;
  const max = found ? Number(found[2]) : 10;
  const final = user.includes("[FINAL BEAT") || n >= max;
  const horror = incoming.system.includes("Psychological horror");
  const beat = horror ? scripted(HORROR, n, final, HORROR_END) : scripted(FANTASY, n, final, FANTASY_END);
  return {
    id: "msg_mock",
    type: "message",
    role: "assistant",
    model: "inkbound-mock",
    mock: true,
    content: [{ type: "text", text: JSON.stringify(beat) }],
    stop_reason: "end_turn",
  };
}

function scripted(bank, n, final, ending) {
  if (final) return ending;
  const row = bank[(n - 1) % bank.length];
  const beat = {
    prose: row.prose,
    choices: row.choices,
    wildcardPrompt: row.wildcardPrompt,
    meterDelta: row.meterDelta,
    healthDelta: row.healthDelta,
    newItem: row.newItem,
    loreFragment: row.lore,
    isEnding: false,
    reputation: null,
  };
  if (n > bank.length) {
    beat.prose = row.prose + " The margin marks this as beat " + n + ".";
    beat.loreFragment = row.lore + " (" + n + ")";
    beat.wildcardPrompt = null;
    beat.newItem = null;
  }
  return beat;
}

const HORROR = [
  {
    prose: "The boarding house has one lamp, and it is already dying. Your key turns in a lock that was not locked. Something upstairs drags a chair one inch and then stops.",
    choices: ["Climb the stairs", "Call into the dark", "Leave the key"],
    wildcardPrompt: null,
    meterDelta: -4,
    healthDelta: 0,
    newItem: null,
    lore: "The house numbers itself only after midnight.",
  },
  {
    prose: "The stair carpet is damp in the shape of a footprint that is not yours. A door on the landing stands open onto a room with no window. The dragged chair faces that doorway, waiting.",
    choices: ["Enter the room", "Shut the door", "Ask who is there"],
    wildcardPrompt: null,
    meterDelta: -6,
    healthDelta: 0,
    newItem: null,
    lore: "Guests who sign the book are already listed.",
  },
  {
    prose: "Your voice comes back a half-second late and a little younger. The lamp downstairs gutters though nobody touched it. The chair creaks as if someone shifted their weight.",
    choices: ["Step inside", "Back down the stairs", "Hold up the key"],
    wildcardPrompt: "What do you whisper to the dark?",
    meterDelta: -3,
    healthDelta: 0,
    newItem: null,
    lore: "The walls answer in your own handwriting.",
  },
  {
    prose: "Inside, the bed is made for a person an inch shorter than you. A mirror faces the wall, and the wall is warmer than the room. You hear your name said once, without a mouth.",
    choices: ["Turn the mirror", "Sit on the bed", "Leave the room"],
    wildcardPrompt: null,
    meterDelta: -5,
    healthDelta: 0,
    newItem: null,
    lore: "Names spoken here lose their last letter.",
  },
  {
    prose: "The mirror shows the hallway behind you and one extra figure. It stands where the chair was. When you blink, it is closer by the length of a hand.",
    choices: ["Face the figure", "Cover the mirror", "Run for the stairs"],
    wildcardPrompt: null,
    meterDelta: -8,
    healthDelta: 0,
    newItem: null,
    lore: "Reflections arrive before the people do.",
  },
  {
    prose: "The stairs have more steps going down than they did coming up. Each one sighs in a voice you almost recognize. The lamp at the bottom is burning again, and it is not your lamp.",
    choices: ["Count the steps", "Blow the lamp out", "Call your own name"],
    wildcardPrompt: null,
    meterDelta: -2,
    healthDelta: 0,
    newItem: null,
    lore: "The staircase keeps the step you skip.",
  },
  {
    prose: "A ledger lies open on the last step. Your name is written in fresh ink, and the date is tomorrow. The pen beside it is still wet.",
    choices: ["Cross the name out", "Close the ledger", "Take the pen"],
    wildcardPrompt: null,
    meterDelta: -4,
    healthDelta: 0,
    newItem: null,
    lore: "Tomorrow's date is already dry on the page.",
  },
  {
    prose: "Crossing it out makes the letters darker. The house settles, pleased, like a throat clearing. Somewhere above, the chair drags one inch more.",
    choices: ["Climb again", "Tear the page", "Set the pen down"],
    wildcardPrompt: null,
    meterDelta: -7,
    healthDelta: 0,
    newItem: null,
    lore: "Erasure is how the house learns to spell.",
  },
  {
    prose: "The front door is where you left it, except the lock is on the outside now. Rain ticks against the wood in the rhythm of the dragged chair. The key in your hand is warm.",
    choices: ["Try the key", "Look through the crack", "Wait for the chair"],
    wildcardPrompt: null,
    meterDelta: -3,
    healthDelta: 0,
    newItem: null,
    lore: "Locks in this house open toward the rain.",
  },
];

const HORROR_END = {
  prose: "The lamp goes out on its own. The chair is back where it started, and the ledger is blank. You are still holding the key, and the lock behind you is clicking shut.",
  choices: [],
  wildcardPrompt: null,
  meterDelta: -2,
  healthDelta: 0,
  newItem: null,
  loreFragment: "A last page names you and then forgets the spelling.",
  isEnding: true,
  reputation: "Still Breathing",
};

const FANTASY = [
  {
    prose: "A black road cuts through fields of pale wheat that bow toward you. A crow on a milestone watches with a coin in its beak. The milestone has your name chiseled halfway.",
    choices: ["Take the road", "Ask the crow", "Turn back"],
    wildcardPrompt: null,
    meterDelta: 4,
    healthDelta: 0,
    newItem: null,
    lore: "Milestones here finish the names of the willing.",
  },
  {
    prose: "The crow drops a rusted key and speaks in a voice like dry leaves. It says the gate ahead remembers oaths, and it is hungry. The wheat leans closer to hear your answer.",
    choices: ["Take the key", "Refuse the crow", "Offer a promise"],
    wildcardPrompt: null,
    meterDelta: 8,
    healthDelta: -10,
    newItem: "rusted key",
    lore: "Crows trade keys for the oaths you have not sworn.",
  },
  {
    prose: "The gate is a ribcage of black iron, and it opens before you touch it. Beyond it a chapel burns with cold light. Something inside is praying in reverse.",
    choices: ["Enter the chapel", "Circle the gate", "Pocket the key"],
    wildcardPrompt: "What oath do you refuse to speak?",
    meterDelta: -6,
    healthDelta: -5,
    newItem: null,
    lore: "Prayers said backward become doors.",
  },
  {
    prose: "The chapel floor is ankle-deep in wax. A figure in a torn veil tends candles that light themselves when you look away. One candle is labeled with your road.",
    choices: ["Snuff your candle", "Kneel", "Ask the figure"],
    wildcardPrompt: null,
    meterDelta: 12,
    healthDelta: 8,
    newItem: null,
    lore: "Wax remembers every knee that bent here.",
  },
  {
    prose: "The figure offers a candle stub and will not meet your eyes. Take it, and the cold light follows your hand. Leave it, and the chapel grows a shade darker.",
    choices: ["Accept the stub", "Leave it burning", "Demand a name"],
    wildcardPrompt: null,
    meterDelta: -4,
    healthDelta: -12,
    newItem: "candle stub",
    lore: "Unnamed saints keep the brightest candles.",
  },
  {
    prose: "Outside, the wheat has turned the color of old blood. The crow is gone, and the milestone now bears your whole name. A bell rings once from a tower you cannot see.",
    choices: ["Follow the bell", "Scratch the name", "Hold the candle up"],
    wildcardPrompt: null,
    meterDelta: 10,
    healthDelta: -6,
    newItem: null,
    lore: "Bells in the wheat ring for the living.",
  },
  {
    prose: "The tower is a well stood on its end. Voices drift up instead of down, bargaining with somebody who sounds like you. The rusted key fits a door halfway up the dark.",
    choices: ["Unlock the door", "Call down the well", "Climb past it"],
    wildcardPrompt: null,
    meterDelta: -15,
    healthDelta: 4,
    newItem: null,
    lore: "Wells in this realm drink the sky.",
  },
  {
    prose: "Behind the door a throne of threshed wheat waits, empty and warm. A crown of bent nails hangs on the arm. Sitting would finish the name on the milestone.",
    choices: ["Sit", "Take the crown", "Shut the door"],
    wildcardPrompt: null,
    meterDelta: 6,
    healthDelta: -8,
    newItem: null,
    lore: "Thrones of wheat crown whoever stays standing.",
  },
  {
    prose: "The crow returns to the windowsill with your coin, older now. It tilts its head toward the road home, which has grown shorter. The bell is silent, waiting for a last word.",
    choices: ["Speak the word", "Give back the coin", "Walk the short road"],
    wildcardPrompt: null,
    meterDelta: -8,
    healthDelta: -3,
    newItem: null,
    lore: "Home is the road that shortens when watched.",
  },
];

const FANTASY_END = {
  prose: "The milestone cracks down the middle and your name falls off in two pieces. The crow takes one half. The wheat bows the other way, and the road closes behind your heels like a book.",
  choices: [],
  wildcardPrompt: null,
  meterDelta: 4,
  healthDelta: 0,
  newItem: null,
  loreFragment: "A finished name is too heavy for a stone.",
  isEnding: true,
  reputation: "Ash Warden",
};
