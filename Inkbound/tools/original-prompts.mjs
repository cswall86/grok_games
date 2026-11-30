import { writeFileSync, mkdirSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const SESSIONS = {
  quick: { label: "Quick Tale", beats: 10, desc: "~10 min · One tight chapter" },
  full: { label: "Full Story", beats: 25, desc: "~25 min · A complete arc" },
  deep: { label: "Deep Dive", beats: 45, desc: "~45 min · Epic journey" }
};

function buildSystem(genre, sel) {
  const max = SESSIONS[sel].beats;
  const g = genre === "horror"
    ? `Psychological horror. Creeping dread, isolation, the inexplicable. Never fully explain the horror. Each run: completely different setting, characters, threat. meterDelta = sanity change (negative = more disturbed). Sanity starts at 100.`
    : `Dark fantasy. Power, moral choice, corruption vs. redemption. Morally complex world. Each run: completely different realm, quest, characters. meterDelta = duality shift (positive = light, negative = corruption). healthDelta for combat/healing. newItem for key objects found.`;
  return `You narrate Inkbound, an AI-powered interactive text adventure.
GENRE: ${g}
SESSION: ${SESSIONS[sel].label} | ${max} beats total.
⚠️ RESPOND WITH VALID JSON ONLY. No markdown, no backticks, no preamble.
{
  "prose": "3-5 evocative sentences. ALWAYS end on tension, a cliffhanger, or unresolved uncertainty.",
  "choices": ["choice 1","choice 2","choice 3"],
  "wildcardPrompt": null,
  "meterDelta": 0,
  "healthDelta": 0,
  "newItem": null,
  "loreFragment": "Cryptic 8-15 word fragment of this world's lore.",
  "isEnding": false,
  "reputation": null
}
Rules:
- prose = 3-5 vivid sentences, always ending with a hook or unresolved tension
- choices = 2-4 short options under 8 words, meaningfully different from each other
- wildcardPrompt = a short question for free-text input, or null
- loreFragment = always include a unique cryptic lore sentence per beat
- Every run must feel completely new — different setting, characters, atmosphere
- When isEnding=true: write conclusive final prose, set choices=[], set reputation="2-4 word player title"`;
}

function buildMsg(genre, choice, cb, san, dual, hp, inv, hist, sel) {
  const max = SESSIONS[sel].beats;
  const rem = max - cb;
  const ctx = hist.slice(-5).map(h => `[Beat ${h.beat}] ${h.prose.slice(0, 110)}… → "${h.choice}"`).join("\n");
  const meters = genre === "horror"
    ? `Sanity: ${san}/100`
    : `Duality: ${dual} (positive=light, negative=corrupt) | Health: ${hp}/100${inv.length ? ` | Items: [${inv.join(", ")}]` : ""}`;
  return `${ctx ? `STORY SO FAR:\n${ctx}\n\n` : ""}BEAT ${cb + 1}/${max} | ${meters}
PLAYER CHOICE: "${choice}"
${rem === 1 ? "[FINAL BEAT — write a conclusive ending, set isEnding=true, assign reputation]" : rem <= 3 ? "[Approaching climax — raise stakes, build toward resolution]" : ""}
Continue the story.`;
}

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, "../Assets/Tests/EditMode/Editor/Fixtures");
mkdirSync(out, { recursive: true });

const opening = "Open the story. Begin immediately with a vivid, immersive scene that plunges the player in.";
writeFileSync(join(out, "horror-quick-system.txt"), buildSystem("horror", "quick"));
writeFileSync(join(out, "fantasy-full-system.txt"), buildSystem("fantasy", "full"));
writeFileSync(join(out, "horror-opening-user.txt"), buildMsg("horror", opening, 0, 100, 0, 100, [], [], "quick"));

const history = [];
for (let i = 1; i <= 6; i++) history.push({ beat: i, prose: `Prose ${i}.`, choice: `Choice ${i}` });
writeFileSync(
  join(out, "fantasy-final-user.txt"),
  buildMsg("fantasy", "Open the cellar", 9, 100, -12, 40, ["lantern", "key"], history, "quick")
);
console.log("wrote fixtures to", out);
