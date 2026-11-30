// Story rules ported from the tested Inkbound session logic.
// The browser and the node tests both load this file.

export const OPENING_CHOICE =
  "Open the story. Begin immediately with a vivid, immersive scene that plunges the player in.";

const HORROR_GENRE =
  "Psychological horror. Creeping dread, isolation, the inexplicable. Never fully explain the horror. Each run: completely different setting, characters, threat. meterDelta = sanity change (negative = more disturbed). Sanity starts at 100.";

const FANTASY_GENRE =
  "Dark fantasy. Power, moral choice, corruption vs. redemption. Morally complex world. Each run: completely different realm, quest, characters. meterDelta = duality shift (positive = light, negative = corruption). healthDelta for combat/healing. newItem for key objects found.";

export const SESSIONS = {
  quick: { id: "quick", label: "Quick Tale", beats: 10, description: "~10 min · One tight chapter" },
  full: { id: "full", label: "Full Story", beats: 25, description: "~25 min · A complete arc" },
  deep: { id: "deep", label: "Deep Dive", beats: 45, description: "~45 min · Epic journey" },
};

export function sessionById(id) {
  return SESSIONS[id] || SESSIONS.full;
}

export function splitSentences(text) {
  const output = [];
  if (text == null || text === "") return output;
  let buf = "";
  for (let i = 0; i < text.length; i++) {
    buf += text[i];
    const c = text[i];
    if (c !== "." && c !== "!" && c !== "?") continue;
    const atEnd = i + 1 >= text.length;
    const next = atEnd ? "\0" : text[i + 1];
    if (!atEnd && next !== " " && next !== "\n") continue;
    const piece = buf.trim();
    if (piece.length > 0) output.push(piece);
    buf = "";
    if (!atEnd && next === " ") i++;
  }
  const rest = buf.trim();
  if (rest.length > 0) output.push(rest);
  return output;
}

export function deriveReputation(genre, sanity, duality) {
  if (genre === "horror") {
    if (sanity > 80) return "The Unshaken";
    if (sanity > 60) return "The Rattled";
    if (sanity > 40) return "The Haunted";
    if (sanity > 20) return "Hollow-Eyed Wanderer";
    return "The Fractured";
  }
  if (duality > 30) return "Champion of Light";
  if (duality > 10) return "The Wavering";
  if (duality > -10) return "The Gray Wanderer";
  if (duality > -30) return "The Tainted";
  return "The Oathbreaker";
}

export function horrorStage(sanity) {
  if (sanity > 80) return 0;
  if (sanity > 60) return 1;
  if (sanity > 40) return 2;
  if (sanity > 20) return 3;
  return 4;
}

export function fantasyMood(duality) {
  if (duality > 20) return "light";
  if (duality < -20) return "dark";
  return "neutral";
}

export function buildSystem(genre, sessionId) {
  const session = sessionById(sessionId);
  const blur = genre === "horror" ? HORROR_GENRE : FANTASY_GENRE;
  return "You narrate Inkbound, an AI-powered interactive text adventure.\n"
    + "GENRE: " + blur + "\n"
    + "SESSION: " + session.label + " | " + session.beats + " beats total.\n"
    + "⚠️ RESPOND WITH VALID JSON ONLY. No markdown, no backticks, no preamble.\n"
    + "{\n"
    + "  \"prose\": \"3-5 evocative sentences. ALWAYS end on tension, a cliffhanger, or unresolved uncertainty.\",\n"
    + "  \"choices\": [\"choice 1\",\"choice 2\",\"choice 3\"],\n"
    + "  \"wildcardPrompt\": null,\n"
    + "  \"meterDelta\": 0,\n"
    + "  \"healthDelta\": 0,\n"
    + "  \"newItem\": null,\n"
    + "  \"loreFragment\": \"Cryptic 8-15 word fragment of this world's lore.\",\n"
    + "  \"isEnding\": false,\n"
    + "  \"reputation\": null\n"
    + "}\n"
    + "Rules:\n"
    + "- prose = 3-5 vivid sentences, always ending with a hook or unresolved tension\n"
    + "- choices = 2-4 short options under 8 words, meaningfully different from each other\n"
    + "- wildcardPrompt = a short question for free-text input, or null\n"
    + "- loreFragment = always include a unique cryptic lore sentence per beat\n"
    + "- Every run must feel completely new — different setting, characters, atmosphere\n"
    + "- When isEnding=true: write conclusive final prose, set choices=[], set reputation=\"2-4 word player title\"";
}

export function buildUser(genre, sessionId, beat, sanity, duality, health, inventory, history, choice) {
  const session = sessionById(sessionId);
  const max = session.beats;
  const rem = max - beat;
  const ctx = contextLines(history);
  const meters = genre === "horror"
    ? "Sanity: " + sanity + "/100"
    : fantasyMeters(duality, health, inventory);
  let hint = "";
  if (rem === 1) hint = "[FINAL BEAT — write a conclusive ending, set isEnding=true, assign reputation]";
  else if (rem <= 3) hint = "[Approaching climax — raise stakes, build toward resolution]";

  let text = "";
  if (ctx.length > 0) text += "STORY SO FAR:\n" + ctx + "\n\n";
  text += "BEAT " + (beat + 1) + "/" + max + " | " + meters + "\n";
  text += "PLAYER CHOICE: \"" + choice + "\"\n";
  text += hint + "\nContinue the story.";
  return text;
}

function fantasyMeters(duality, health, inventory) {
  let text = "Duality: " + duality + " (positive=light, negative=corrupt) | Health: " + health + "/100";
  if (inventory && inventory.length > 0) text += " | Items: [" + inventory.join(", ") + "]";
  return text;
}

function contextLines(history) {
  if (!history || history.length === 0) return "";
  const start = history.length > 5 ? history.length - 5 : 0;
  const lines = [];
  for (let i = start; i < history.length; i++) {
    const entry = history[i];
    let prose = entry.prose ?? "";
    if (prose.length > 110) prose = prose.slice(0, 110);
    lines.push("[Beat " + entry.beat + "] " + prose + "… → \"" + entry.choice + "\"");
  }
  return lines.join("\n");
}

function clamp(value, min, max) {
  if (value < min) return min;
  if (value > max) return max;
  return value;
}

function blankToNull(value) {
  if (typeof value !== "string") return null;
  const trimmed = value.trim();
  return trimmed ? trimmed : null;
}

export function normalizeBeat(input) {
  const beat = input || {};
  const prose = typeof beat.prose === "string" && beat.prose.trim() ? beat.prose.trim() : "The silence stretches on.";
  const choices = [];
  const raw = Array.isArray(beat.choices) ? beat.choices : [];
  for (const choice of raw) {
    if (typeof choice !== "string") continue;
    const trimmed = choice.trim();
    if (trimmed) choices.push(trimmed);
  }
  if (choices.length === 0) choices.push("Continue…");
  return {
    prose,
    choices,
    wildcardPrompt: blankToNull(beat.wildcardPrompt),
    meterDelta: typeof beat.meterDelta === "number" && Number.isFinite(beat.meterDelta) ? beat.meterDelta : 0,
    healthDelta: typeof beat.healthDelta === "number" && Number.isFinite(beat.healthDelta) ? beat.healthDelta : 0,
    newItem: blankToNull(beat.newItem),
    loreFragment: blankToNull(beat.loreFragment),
    isEnding: beat.isEnding === true,
    reputation: blankToNull(beat.reputation),
  };
}

export class StorySession {
  constructor() {
    this.prepare("horror", "full");
  }

  prepare(genre, sessionId) {
    this.genre = genre;
    this.sessionId = sessionId;
    this.sanity = 100;
    this.duality = 0;
    this.health = 100;
    this.inventory = [];
    this.beat = 0;
    this.history = [];
    this.sentences = [];
    this.choices = [];
    this.wildcard = null;
    this.wildcardText = "";
    this.ended = false;
    this.reputationTitle = null;
    this.checkpoints = [];
    this.pendingLore = null;
  }

  systemPrompt() {
    return buildSystem(this.genre, this.sessionId);
  }

  openingUserMessage() {
    return buildUser(this.genre, this.sessionId, 0, 100, 0, 100, this.inventory, this.history, OPENING_CHOICE);
  }

  choiceUserMessage(choice) {
    const full = this.compose(choice);
    const history = this.history.map((entry) => ({ ...entry }));
    history.push({ beat: this.beat, prose: this.sentences.join(" "), choice: full });
    return buildUser(
      this.genre,
      this.sessionId,
      this.beat,
      this.sanity,
      this.duality,
      this.health,
      this.inventory,
      history,
      full
    );
  }

  compose(choice) {
    if (this.wildcard != null && this.wildcard !== "" && String(this.wildcardText ?? "").trim() !== "") {
      return choice + " — " + String(this.wildcardText).trim();
    }
    return choice;
  }

  applyOpening(beat) {
    const next = normalizeBeat(beat || {});
    this.present(next, 0);
    this.ended = false;
    this.reputationTitle = null;
  }

  applyChoice(choice, beat) {
    const next = normalizeBeat(beat || {});
    const full = this.compose(choice);
    this.pushCheckpoint();
    this.history.push({ beat: this.beat, prose: this.sentences.join(" "), choice: full });
    if (this.genre === "horror") {
      this.sanity = clamp(this.sanity + next.meterDelta, 0, 100);
    } else {
      this.duality = clamp(this.duality + next.meterDelta, -50, 50);
      this.health = clamp(this.health + next.healthDelta, 0, 100);
      if (next.newItem) this.inventory.push(next.newItem);
    }
    const before = this.beat;
    this.present(next, before);
    const dead = (this.genre === "horror" && this.sanity === 0) || (this.genre === "fantasy" && this.health <= 0);
    const max = sessionById(this.sessionId).beats;
    if (next.isEnding || before + 1 >= max || dead) {
      this.ended = true;
      this.reputationTitle = next.reputation ? next.reputation : deriveReputation(this.genre, this.sanity, this.duality);
    }
  }

  restore() {
    if (this.checkpoints.length === 0) return false;
    const saved = this.checkpoints.pop();
    this.beat = saved.beat;
    this.sanity = saved.sanity;
    this.duality = saved.duality;
    this.health = saved.health;
    this.inventory = saved.inventory.slice();
    this.history = saved.history.map((entry) => ({ ...entry }));
    this.sentences = saved.sentences.slice();
    this.choices = saved.choices.slice();
    this.wildcard = saved.wildcard;
    this.wildcardText = saved.wildcardText ?? "";
    this.ended = false;
    this.reputationTitle = null;
    this.pendingLore = null;
    return true;
  }

  present(beat, beatBefore) {
    this.sentences = splitSentences(beat.prose);
    this.choices = beat.choices.slice();
    this.wildcard = beat.wildcardPrompt;
    this.wildcardText = "";
    this.beat = beatBefore + 1;
    this.pendingLore = beat.loreFragment;
  }

  pushCheckpoint() {
    this.checkpoints.push({
      beat: this.beat,
      sanity: this.sanity,
      duality: this.duality,
      health: this.health,
      inventory: this.inventory.slice(),
      history: this.history.map((entry) => ({ ...entry })),
      sentences: this.sentences.slice(),
      choices: this.choices.slice(),
      wildcard: this.wildcard,
      wildcardText: this.wildcardText,
    });
    if (this.checkpoints.length > 4) this.checkpoints.shift();
  }
}

export function tryParseModelResponse(body) {
  if (body == null || String(body).trim() === "") return { ok: false, error: "The reply was empty." };
  let root;
  try {
    root = JSON.parse(body);
  } catch {
    return tryParseBeat(String(body));
  }
  if (root == null || typeof root !== "object" || Array.isArray(root)) {
    return { ok: false, error: "The reply was not a JSON object." };
  }
  if (Object.prototype.hasOwnProperty.call(root, "error") && root.error != null) {
    const message = root.error && typeof root.error === "object" && typeof root.error.message === "string" && root.error.message.length > 0
      ? root.error.message
      : "The model returned an error.";
    return { ok: false, error: message };
  }
  if (Array.isArray(root.content)) {
    let text = "";
    for (const block of root.content) {
      if (!block || typeof block !== "object") continue;
      if (block.type !== "text") continue;
      if (typeof block.text === "string") text += block.text;
    }
    if (text.length === 0) return { ok: false, error: "The reply had no story text." };
    return tryParseBeat(text);
  }
  if ("prose" in root || "choices" in root || "isEnding" in root) return beatFrom(root);
  return { ok: false, error: "The reply had no story text." };
}

export function tryParseBeat(text) {
  if (text == null || String(text).trim() === "") return { ok: false, error: "The reply was empty." };
  const source = String(text).replaceAll("```json", "").replaceAll("```JSON", "").replaceAll("```", "");
  let search = 0;
  let sawOpen = false;
  while (search < source.length) {
    const start = source.indexOf("{", search);
    if (start < 0) break;
    sawOpen = true;
    const json = sliceObject(source, start);
    if (json == null) {
      search = start + 1;
      continue;
    }
    try {
      const obj = JSON.parse(json);
      if (obj && typeof obj === "object" && !Array.isArray(obj) && ("prose" in obj || "choices" in obj || "isEnding" in obj)) {
        return beatFrom(obj);
      }
    } catch {
      // Look for a later object. A cut-off brace is reported if none parse.
    }
    search = start + 1;
  }
  return { ok: false, error: sawOpen ? "The story JSON was cut off." : "The reply did not contain a story beat." };
}

function beatFrom(obj) {
  const beat = {
    prose: typeof obj.prose === "string" ? obj.prose : null,
    choices: [],
    wildcardPrompt: typeof obj.wildcardPrompt === "string" ? obj.wildcardPrompt : null,
    meterDelta: asInt(obj.meterDelta) ?? 0,
    healthDelta: asInt(obj.healthDelta) ?? 0,
    newItem: typeof obj.newItem === "string" ? obj.newItem : null,
    loreFragment: typeof obj.loreFragment === "string" ? obj.loreFragment : null,
    isEnding: obj.isEnding === true,
    reputation: typeof obj.reputation === "string" ? obj.reputation : null,
  };
  if (Array.isArray(obj.choices)) {
    for (const choice of obj.choices) {
      if (typeof choice === "string") beat.choices.push(choice);
    }
  }
  return { ok: true, beat: normalizeBeat(beat) };
}

function asInt(value) {
  if (typeof value !== "number" || !Number.isFinite(value)) return null;
  return Math.sign(value) * Math.round(Math.abs(value));
}

function sliceObject(text, start) {
  let depth = 0;
  let inString = false;
  let escape = false;
  for (let i = start; i < text.length; i++) {
    const c = text[i];
    if (inString) {
      if (escape) escape = false;
      else if (c === "\\") escape = true;
      else if (c === '"') inString = false;
      continue;
    }
    if (c === '"') inString = true;
    else if (c === "{") depth++;
    else if (c === "}") {
      depth--;
      if (depth === 0) return text.slice(start, i + 1);
    }
  }
  return null;
}

export function readCodex(json) {
  if (json == null || String(json).trim() === "") return [];
  let root;
  try {
    root = JSON.parse(json);
  } catch {
    return [];
  }
  if (!Array.isArray(root)) return [];
  const entries = [];
  for (const item of root) {
    if (!item || typeof item !== "object" || typeof item.text !== "string" || item.text.length === 0) continue;
    entries.push({ text: item.text, date: typeof item.date === "string" ? item.date : "" });
  }
  return entries;
}

export function writeCodex(entries) {
  const list = (entries || []).map((entry) => ({
    text: entry && entry.text ? entry.text : "",
    date: entry && entry.date ? entry.date : "",
  }));
  return JSON.stringify(list);
}

export function loreDate(date = new Date()) {
  return new Intl.DateTimeFormat("en-US", { month: "short", day: "numeric", year: "numeric" }).format(date);
}

export function gentle(detail) {
  const lead = "The ink smudged. The story is still here — try that again.";
  if (detail == null || detail === "") return lead;
  let text = String(detail).replaceAll("\n", " ").replaceAll("\r", " ").trim();
  if (text.length > 180) text = text.slice(0, 180) + "…";
  return lead + "\n" + text;
}
