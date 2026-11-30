import { describe, test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import {
  OPENING_CHOICE,
  StorySession,
  buildSystem,
  buildUser,
  deriveReputation,
  fantasyMood,
  horrorStage,
  loreDate,
  readCodex,
  splitSentences,
  tryParseBeat,
  tryParseModelResponse,
  writeCodex,
} from "../public/logic.js";

function fixture(name) {
  return readFileSync(new URL("./fixtures/" + name, import.meta.url), "utf8");
}

function beatOf(prose, meter, health = 0, item = null) {
  return {
    prose,
    choices: ["Continue"],
    meterDelta: meter,
    healthDelta: health,
    newItem: item,
    loreFragment: "A margin note.",
  };
}

describe("story rules", () => {
  test("splits sentences the way the original did", () => {
    assert.deepEqual(splitSentences("Hello. World!"), ["Hello.", "World!"]);
    assert.deepEqual(splitSentences("A? B! C."), ["A?", "B!", "C."]);
    assert.deepEqual(splitSentences("Wait..."), ["Wait..."]);
    assert.deepEqual(splitSentences("Dr. No"), ["Dr.", "No"]);
    assert.deepEqual(splitSentences("End.\nNext."), ["End.", "Next."]);
    assert.deepEqual(splitSentences("No punctuation"), ["No punctuation"]);
    assert.equal(splitSentences("").length, 0);
    assert.equal(splitSentences(null).length, 0);
  });

  test("reputation thresholds match the original", () => {
    assert.equal(deriveReputation("horror", 100, 0), "The Unshaken");
    assert.equal(deriveReputation("horror", 81, 0), "The Unshaken");
    assert.equal(deriveReputation("horror", 80, 0), "The Rattled");
    assert.equal(deriveReputation("horror", 61, 0), "The Rattled");
    assert.equal(deriveReputation("horror", 60, 0), "The Haunted");
    assert.equal(deriveReputation("horror", 41, 0), "The Haunted");
    assert.equal(deriveReputation("horror", 40, 0), "Hollow-Eyed Wanderer");
    assert.equal(deriveReputation("horror", 21, 0), "Hollow-Eyed Wanderer");
    assert.equal(deriveReputation("horror", 20, 0), "The Fractured");
    assert.equal(deriveReputation("horror", 0, 0), "The Fractured");

    assert.equal(deriveReputation("fantasy", 0, 50), "Champion of Light");
    assert.equal(deriveReputation("fantasy", 0, 31), "Champion of Light");
    assert.equal(deriveReputation("fantasy", 0, 30), "The Wavering");
    assert.equal(deriveReputation("fantasy", 0, 11), "The Wavering");
    assert.equal(deriveReputation("fantasy", 0, 10), "The Gray Wanderer");
    assert.equal(deriveReputation("fantasy", 0, -9), "The Gray Wanderer");
    assert.equal(deriveReputation("fantasy", 0, -10), "The Tainted");
    assert.equal(deriveReputation("fantasy", 0, -29), "The Tainted");
    assert.equal(deriveReputation("fantasy", 0, -30), "The Oathbreaker");
  });

  test("horror stage and fantasy mood follow the original breaks", () => {
    assert.equal(horrorStage(81), 0);
    assert.equal(horrorStage(80), 1);
    assert.equal(horrorStage(61), 1);
    assert.equal(horrorStage(60), 2);
    assert.equal(horrorStage(41), 2);
    assert.equal(horrorStage(40), 3);
    assert.equal(horrorStage(21), 3);
    assert.equal(horrorStage(20), 4);
    assert.equal(horrorStage(0), 4);
    assert.equal(fantasyMood(21), "light");
    assert.equal(fantasyMood(20), "neutral");
    assert.equal(fantasyMood(-20), "neutral");
    assert.equal(fantasyMood(-21), "dark");
  });

  test("horror sanity clamps and ends at zero", () => {
    const session = new StorySession();
    session.prepare("horror", "full");
    session.applyOpening(beatOf("The house is quiet.", -5));
    assert.equal(session.sanity, 100);
    assert.equal(session.beat, 1);
    assert.equal(session.ended, false);

    session.applyChoice("Step inside", beatOf("The walls breathe.", -30));
    assert.equal(session.sanity, 70);
    session.sanity = 10;
    session.applyChoice("Look closer", beatOf("It looks back.", -40, -20, "shard"));
    assert.equal(session.sanity, 0);
    assert.equal(session.health, 100);
    assert.equal(session.inventory.length, 0);
    assert.equal(session.ended, true);
    assert.equal(session.reputationTitle, "The Fractured");
  });

  test("fantasy meters, inventory, and death", () => {
    const session = new StorySession();
    session.prepare("fantasy", "deep");
    session.applyOpening(beatOf("A black sun.", 0));
    session.applyChoice("Draw steel", beatOf("The blade answers.", 20, -10, "ember blade"));
    assert.equal(session.duality, 20);
    assert.equal(session.health, 90);
    assert.equal(session.inventory[0], "ember blade");

    session.duality = 40;
    session.applyChoice("Pray", beatOf("Light answers.", 30, 50));
    assert.equal(session.duality, 50);
    assert.equal(session.health, 100);

    session.duality = -40;
    session.health = 15;
    session.applyChoice("Drink", beatOf("The cup is ash.", -30, -40));
    assert.equal(session.duality, -50);
    assert.equal(session.health, 0);
    assert.equal(session.ended, true);
    assert.equal(session.reputationTitle, "The Oathbreaker");
  });

  test("model title wins and opening cannot end the run", () => {
    const session = new StorySession();
    session.prepare("horror", "quick");
    const opening = beatOf("Done already.", -100);
    opening.isEnding = true;
    opening.reputation = "Too Soon";
    session.applyOpening(opening);
    assert.equal(session.ended, false);
    assert.equal(session.sanity, 100);

    const end = beatOf("The last page.", -5);
    end.isEnding = true;
    end.reputation = "Ashen Saint";
    session.applyChoice("Close the book", end);
    assert.equal(session.ended, true);
    assert.equal(session.reputationTitle, "Ashen Saint");
    assert.equal(session.pendingLore, "A margin note.");
  });

  test("quick tale ends on the tenth beat", () => {
    const session = new StorySession();
    session.prepare("horror", "quick");
    session.applyOpening(beatOf("One.", 0));
    for (let i = 0; i < 8; i++) {
      session.applyChoice("Onward", beatOf("More.", -1));
      assert.equal(session.ended, false);
    }
    assert.equal(session.beat, 9);
    assert.match(session.choiceUserMessage("Finish"), /\[FINAL BEAT/);
    session.applyChoice("Finish", beatOf("The ink dries.", 0));
    assert.equal(session.beat, 10);
    assert.equal(session.ended, true);
    assert.equal(session.reputationTitle, "The Unshaken");
  });

  test("a failed choice does not move the story and a retry rebuilds the same ask", () => {
    const session = new StorySession();
    session.prepare("fantasy", "full");
    session.applyOpening(beatOf("A road.", 0));
    session.wildcard = "What do you whisper?";
    session.wildcardText = "  nothing kind  ";
    const first = session.choiceUserMessage("Kneel");
    assert.match(first, /Kneel — nothing kind/);
    assert.equal(session.beat, 1);
    assert.equal(session.history.length, 0);
    assert.equal(session.choiceUserMessage("Kneel"), first);
  });

  test("checkpoints keep four and restore the previous crossroads", () => {
    const session = new StorySession();
    session.prepare("horror", "deep");
    session.applyOpening(beatOf("Start.", 0));
    for (let i = 0; i < 5; i++) session.applyChoice("Go " + i, beatOf("Beat " + i + ".", -1));
    assert.equal(session.checkpoints.length, 4);
    assert.equal(session.beat, 6);
    const sanity = session.sanity;
    assert.equal(session.restore(), true);
    assert.equal(session.beat, 5);
    assert.equal(session.sanity, sanity + 1);
    assert.equal(session.checkpoints.length, 3);
    assert.equal(session.ended, false);
    assert.match(session.sentences.join(" "), /Beat 3\./);
  });

  test("climax hint and history window match the original", () => {
    const session = new StorySession();
    session.prepare("horror", "quick");
    session.applyOpening(beatOf("Opened.", 0));
    session.beat = 7;
    const approaching = session.choiceUserMessage("Push");
    assert.match(approaching, /\[Approaching climax — raise stakes, build toward resolution\]/);
    assert.doesNotMatch(approaching, /\[FINAL BEAT/);

    session.beat = 6;
    assert.doesNotMatch(session.choiceUserMessage("Wait"), /Approaching climax/);

    session.history = [];
    for (let i = 1; i <= 6; i++) {
      session.history.push({ beat: i, prose: "x".repeat(130) + " beat" + i, choice: "c" + i });
    }
    session.beat = 6;
    const message = session.choiceUserMessage("Now");
    assert.equal(message.includes("[Beat 1]"), false);
    assert.equal(message.includes("[Beat 2]"), false);
    assert.equal(message.includes("[Beat 3]"), true);
    assert.equal(message.includes("[Beat 6]"), true);
    assert.equal(message.includes("… → \"c6\""), true);
    assert.equal(message.startsWith("STORY SO FAR:\n"), true);
  });

  test("system and user prompts match the original wording", () => {
    assert.equal(buildSystem("horror", "quick"), fixture("horror-quick-system.txt"));
    assert.equal(buildSystem("fantasy", "full"), fixture("fantasy-full-system.txt"));
    assert.equal(
      buildUser("horror", "quick", 0, 100, 0, 100, [], [], OPENING_CHOICE),
      fixture("horror-opening-user.txt")
    );
    const history = [];
    for (let i = 1; i <= 6; i++) history.push({ beat: i, prose: "Prose " + i + ".", choice: "Choice " + i });
    const finalUser = buildUser("fantasy", "quick", 9, 100, -12, 40, ["lantern", "key"], history, "Open the cellar");
    assert.equal(finalUser, fixture("fantasy-final-user.txt"));
  });
});

describe("response parser", () => {
  test("extracts JSON wrapped in prose and fences", () => {
    const raw = "Sure, here is the beat:\n```json\n{\"prose\":\"The door sighs. Something knocks.\",\"choices\":[\"Open it\",\"Back away\"],\"meterDelta\":-4,\"isEnding\":false}\n```\nHope that helps.";
    const parsed = tryParseBeat(raw);
    assert.equal(parsed.ok, true, parsed.error);
    assert.equal(parsed.beat.prose, "The door sighs. Something knocks.");
    assert.equal(parsed.beat.choices.length, 2);
    assert.equal(parsed.beat.meterDelta, -4);
    assert.equal(parsed.beat.isEnding, false);
  });

  test("keeps braces that sit inside strings", () => {
    const parsed = tryParseBeat("{\"prose\":\"The note says {run}. Then it burns.\",\"choices\":[\"Read on\"]}");
    assert.equal(parsed.ok, true, parsed.error);
    assert.equal(parsed.beat.prose, "The note says {run}. Then it burns.");
  });

  test("rejects truncated JSON without throwing", () => {
    const parsed = tryParseBeat("{\"prose\":\"The door");
    assert.equal(parsed.ok, false);
    assert.match(parsed.error, /cut off/);
    assert.doesNotThrow(() => tryParseModelResponse("Sure, here is the beat: {"));
  });

  test("ignores non-numeric deltas and fills defaults", () => {
    const parsed = tryParseBeat("{\"prose\":\"  \",\"choices\":[],\"meterDelta\":\"lots\",\"healthDelta\":null,\"wildcardPrompt\":\"\",\"newItem\":\"\"}");
    assert.equal(parsed.ok, true, parsed.error);
    assert.equal(parsed.beat.prose, "The silence stretches on.");
    assert.equal(parsed.beat.choices.length, 1);
    assert.equal(parsed.beat.choices[0], "Continue…");
    assert.equal(parsed.beat.meterDelta, 0);
    assert.equal(parsed.beat.healthDelta, 0);
    assert.equal(parsed.beat.wildcardPrompt, null);
    assert.equal(parsed.beat.newItem, null);
  });

  test("rounds fractional deltas and decodes escapes", () => {
    const parsed = tryParseBeat("{\"prose\":\"Line\\nwith a \\u2014 dash.\",\"meterDelta\":-2.5,\"healthDelta\":1.2}");
    assert.equal(parsed.ok, true, parsed.error);
    assert.equal(parsed.beat.prose, "Line\nwith a — dash.");
    assert.equal(parsed.beat.meterDelta, -3);
    assert.equal(parsed.beat.healthDelta, 1);
  });

  test("reads Anthropic text and skips thinking", () => {
    const body = "{\"content\":[{\"type\":\"thinking\",\"thinking\":\"secret\"},{\"type\":\"text\",\"text\":\"```json\\n{\\\"prose\\\":\\\"A\\\",\\\"choices\\\":[\\\"B\\\"]}\\n```\"},{\"type\":\"text\",\"text\":\"\"}],\"stop_reason\":\"end_turn\"}";
    const parsed = tryParseModelResponse(body);
    assert.equal(parsed.ok, true, parsed.error);
    assert.equal(parsed.beat.prose, "A");
    assert.equal(parsed.beat.choices[0], "B");
  });

  test("surfaces an Anthropic error message", () => {
    const parsed = tryParseModelResponse("{\"error\":{\"message\":\"rate limited\"}}");
    assert.equal(parsed.ok, false);
    assert.equal(parsed.error, "rate limited");
    assert.equal(parsed.beat, undefined);
  });

  test("accepts a bare beat when the envelope is missing", () => {
    const parsed = tryParseModelResponse("{\"prose\":\"Alone.\",\"isEnding\":true,\"reputation\":\"The Quiet\"}");
    assert.equal(parsed.ok, true, parsed.error);
    assert.equal(parsed.beat.isEnding, true);
    assert.equal(parsed.beat.reputation, "The Quiet");
  });

  test("only boolean true ends the beat", () => {
    const parsed = tryParseBeat("{\"prose\":\"Still going.\",\"isEnding\":\"true\"}");
    assert.equal(parsed.ok, true, parsed.error);
    assert.equal(parsed.beat.isEnding, false);
  });
});

describe("codex", () => {
  test("round-trips entries and survives a corrupt file", () => {
    const saved = writeCodex([{ text: "The bell \"remembers\".", date: "Nov 30, 2026" }]);
    const loaded = readCodex(saved);
    assert.equal(loaded.length, 1);
    assert.equal(loaded[0].text, "The bell \"remembers\".");
    assert.equal(loaded[0].date, "Nov 30, 2026");
    assert.equal(readCodex("{not json").length, 0);
    assert.equal(readCodex("").length, 0);
    assert.equal(loreDate(new Date(2026, 10, 30)), "Nov 30, 2026");
  });
});
