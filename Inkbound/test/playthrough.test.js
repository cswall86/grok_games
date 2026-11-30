import { describe, test } from "node:test";
import assert from "node:assert/strict";
import { handler } from "../netlify/functions/chat.js";
import { StorySession, tryParseModelResponse } from "../public/logic.js";

async function ask(system, user) {
  let called = false;
  const res = await handler(
    { httpMethod: "POST", body: JSON.stringify({ system, messages: [{ role: "user", content: user }] }) },
    { INKBOUND_MOCK: "1", INKBOUND_ALLOWED_ORIGIN: "*" },
    async () => {
      called = true;
      throw new Error("mock must not call Anthropic");
    }
  );
  assert.equal(called, false);
  assert.equal(res.statusCode, 200);
  const parsed = tryParseModelResponse(res.body);
  assert.equal(parsed.ok, true, parsed.error);
  return parsed.beat;
}

describe("mock playthrough", () => {
  test("a quick horror session runs ten beats, rewinds, and ends", async () => {
    const session = new StorySession();
    const codex = [];
    const keep = () => {
      if (!session.pendingLore) return;
      codex.push(session.pendingLore);
      session.pendingLore = null;
    };

    session.prepare("horror", "quick");
    session.applyOpening(await ask(session.systemPrompt(), session.openingUserMessage()));
    keep();
    assert.equal(session.beat, 1);
    assert.equal(session.sanity, 100);
    assert.match(session.sentences.join(" "), /boarding house/);

    const first = session.choices[0];
    session.applyChoice(first, await ask(session.systemPrompt(), session.choiceUserMessage(first)));
    keep();
    assert.equal(session.beat, 2);
    assert.ok(session.sanity < 100);

    const second = session.choices[0];
    session.applyChoice(second, await ask(session.systemPrompt(), session.choiceUserMessage(second)));
    keep();
    assert.equal(session.wildcard, "What do you whisper to the dark?");
    session.wildcardText = "  a cold name  ";
    const whispered = session.choiceUserMessage(session.choices[0]);
    assert.match(whispered, /a cold name/);
    const beforeRewind = session.beat;
    session.applyChoice(session.choices[0], await ask(session.systemPrompt(), whispered));
    keep();
    assert.equal(session.beat, beforeRewind + 1);

    const prose = session.sentences.join(" ");
    const kept = codex.length;
    assert.equal(session.restore(), true);
    assert.ok(session.beat < beforeRewind + 1);
    assert.equal(session.ended, false);
    assert.notEqual(session.sentences.join(" "), prose);
    assert.equal(codex.length, kept);

    while (!session.ended) {
      const choice = session.choices[0];
      const message = session.choiceUserMessage(choice);
      session.applyChoice(choice, await ask(session.systemPrompt(), message));
      keep();
      assert.ok(session.beat <= 10);
    }

    assert.equal(session.beat, 10);
    assert.equal(session.reputationTitle, "Still Breathing");
    assert.ok(session.sanity > 0);
    assert.ok(codex.length >= 10);
    assert.match(codex[0], /house numbers/);
  });

  test("a quick fantasy session moves soul, health, and inventory", async () => {
    const session = new StorySession();
    session.prepare("fantasy", "quick");
    session.applyOpening(await ask(session.systemPrompt(), session.openingUserMessage()));
    assert.equal(session.health, 100);
    assert.equal(session.duality, 0);

    const choice = session.choices[0];
    session.applyChoice(choice, await ask(session.systemPrompt(), session.choiceUserMessage(choice)));
    assert.ok(session.inventory.includes("rusted key"));
    assert.ok(session.health < 100);
    assert.notEqual(session.duality, 0);

    while (!session.ended) {
      const next = session.choices[0];
      session.applyChoice(next, await ask(session.systemPrompt(), session.choiceUserMessage(next)));
    }
    assert.equal(session.beat, 10);
    assert.equal(session.reputationTitle, "Ash Warden");
    assert.ok(session.health > 0);
  });

  test("a cut-off model reply does not advance the beat", () => {
    const session = new StorySession();
    session.prepare("horror", "quick");
    session.applyOpening({
      prose: "The house is quiet. Something listens.",
      choices: ["Step inside", "Leave"],
      loreFragment: "A margin note.",
    });
    const beat = session.beat;
    const sanity = session.sanity;
    const choices = session.choices.slice();
    const parsed = tryParseModelResponse(JSON.stringify({
      content: [{ type: "text", text: "Sure, here is the beat:\n{\"prose\":\"The door" }],
    }));
    assert.equal(parsed.ok, false);
    assert.match(parsed.error, /cut off/);
    if (parsed.ok) session.applyChoice(choices[0], parsed.beat);
    assert.equal(session.beat, beat);
    assert.equal(session.sanity, sanity);
    assert.deepEqual(session.choices, choices);
  });
});
