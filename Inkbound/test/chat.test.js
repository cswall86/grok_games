import { describe, test } from "node:test";
import assert from "node:assert/strict";
import { handler, resolveUpstream } from "../netlify/functions/chat.js";

describe("inkbound proxy", { concurrency: false }, () => {
  test("GET is 405 and still carries CORS", async () => {
    const res = await handler({ httpMethod: "GET", body: "" }, env({}));
    assert.equal(res.statusCode, 405);
    assert.equal(res.body, "Method not allowed");
    assert.equal(res.headers["Access-Control-Allow-Origin"], "*");
    assert.match(res.headers["Access-Control-Allow-Methods"], /POST/);
    assert.equal(res.headers["X-Inkbound-Mode"], undefined);
  });

  test("OPTIONS preflight answers 204", async () => {
    const res = await handler({ httpMethod: "OPTIONS" }, env({ INKBOUND_ALLOWED_ORIGIN: "http://localhost:8000" }));
    assert.equal(res.statusCode, 204);
    assert.equal(res.headers["Access-Control-Allow-Origin"], "http://localhost:8000");
    assert.equal(res.headers["Access-Control-Allow-Headers"], "Content-Type");
  });

  test("missing key never calls Anthropic", async () => {
    let called = false;
    const res = await handler(post({ system: "s", messages: [{ role: "user", content: "hi" }] }), env({}), async () => {
      called = true;
      throw new Error("should not be called");
    });
    assert.equal(called, false);
    assert.equal(res.statusCode, 500);
    assert.match(res.body, /ANTHROPIC_API_KEY/);
  });

  test("pins model and max_tokens and ignores the client copy", async () => {
    const seen = {};
    const res = await handler(
      post({
        model: "claude-opus-5-5",
        max_tokens: 100000,
        system: "Narrate.",
        messages: [{ role: "user", content: "Begin" }],
        temperature: 0,
      }),
      env({ ANTHROPIC_API_KEY: "test-key", ANTHROPIC_MODEL: "claude-sonnet-4-6", ANTHROPIC_MAX_TOKENS: "4096" }),
      async (url, opts) => {
        seen.url = url;
        seen.headers = opts.headers;
        seen.body = JSON.parse(opts.body);
        return { status: 200, text: async () => "{\"content\":[{\"type\":\"text\",\"text\":\"{}\"}]}" };
      }
    );
    assert.equal(res.statusCode, 200);
    assert.equal(seen.url, "https://api.anthropic.com/v1/messages");
    assert.equal(seen.headers["x-api-key"], "test-key");
    assert.equal(seen.headers["anthropic-version"], "2023-06-01");
    assert.equal(seen.body.model, "claude-sonnet-4-6");
    assert.equal(seen.body.max_tokens, 4096);
    assert.equal(seen.body.system, "Narrate.");
    assert.deepEqual(seen.body.messages, [{ role: "user", content: "Begin" }]);
    assert.equal(seen.body.temperature, undefined);
    assert.equal(seen.body.thinking, undefined);
    assert.equal(res.headers["Access-Control-Allow-Origin"], "*");
  });

  test("sonnet 5.5 turns off up-front thinking instead of sending disabled", () => {
    const resolved = resolveUpstream(
      { ANTHROPIC_MODEL: "claude-sonnet-5-5", ANTHROPIC_MAX_TOKENS: "3000" },
      { system: "s", messages: [{ role: "user", content: "c" }] }
    );
    assert.equal(resolved.version, "2026-10-21");
    assert.equal(resolved.body.model, "claude-sonnet-5-5");
    assert.equal(resolved.body.max_tokens, 3000);
    assert.deepEqual(resolved.body.thinking, { type: "between_tools" });
  });

  test("bad JSON and a non-array messages field are 400", async () => {
    const bad = await handler({ httpMethod: "POST", body: "{nope" }, env({ ANTHROPIC_API_KEY: "k" }));
    assert.equal(bad.statusCode, 400);
    const shape = await handler(post({ system: "s", messages: "hi" }), env({ ANTHROPIC_API_KEY: "k" }));
    assert.equal(shape.statusCode, 400);
  });

  test("decodes a base64 body and forwards upstream failures", async () => {
    const payload = Buffer.from(JSON.stringify({
      system: "s",
      messages: [{ role: "user", content: "go" }],
    })).toString("base64");
    const res = await handler(
      { httpMethod: "POST", isBase64Encoded: true, body: payload },
      env({ ANTHROPIC_API_KEY: "k" }),
      async () => ({ status: 529, text: async () => "{\"error\":{\"message\":\"overloaded\"}}" })
    );
    assert.equal(res.statusCode, 529);
    assert.match(res.body, /overloaded/);
  });

  test("a thrown fetch becomes a JSON 500", async () => {
    const res = await handler(
      post({ system: "s", messages: [{ role: "user", content: "go" }] }),
      env({ ANTHROPIC_API_KEY: "k" }),
      async () => { throw new Error("socket"); }
    );
    assert.equal(res.statusCode, 500);
    assert.match(res.body, /could not be reached/);
  });

  test("mock mode writes a beat and never calls Anthropic", async () => {
    let called = false;
    const res = await handler(
      post({
        system: "Psychological horror. A test.",
        messages: [{ role: "user", content: "BEAT 1/10 | Sanity: 100/100\nPLAYER CHOICE: \"Open\"\n\nContinue the story." }],
      }),
      env({ INKBOUND_MOCK: "1" }),
      async () => {
        called = true;
        throw new Error("should not be called");
      }
    );
    assert.equal(called, false);
    assert.equal(res.statusCode, 200);
    assert.equal(res.headers["X-Inkbound-Mode"], "mock");
    const body = JSON.parse(res.body);
    assert.equal(body.mock, true);
    assert.equal(body.content[0].type, "text");
    const beat = JSON.parse(body.content[0].text);
    assert.match(beat.prose, /boarding house/);
    assert.equal(beat.isEnding, false);
    assert.equal(beat.choices.length, 3);
  });

  test("mock mode ends the chapter on the final beat", async () => {
    const res = await handler(
      post({
        system: "Dark fantasy. A test.",
        messages: [{ role: "user", content: "BEAT 10/10 | Duality: 0\n[FINAL BEAT — write a conclusive ending, set isEnding=true, assign reputation]\nContinue the story." }],
      }),
      env({ INKBOUND_MOCK: "true" })
    );
    const beat = JSON.parse(JSON.parse(res.body).content[0].text);
    assert.equal(beat.isEnding, true);
    assert.equal(beat.reputation, "Ash Warden");
    assert.deepEqual(beat.choices, []);
  });

  test("mock mode still rejects a bad body before inventing a beat", async () => {
    const res = await handler({ httpMethod: "POST", body: "{nope" }, env({ INKBOUND_MOCK: "1" }));
    assert.equal(res.statusCode, 400);
  });
});

function env(extra) {
  return { INKBOUND_ALLOWED_ORIGIN: "*", ...extra };
}

function post(body) {
  return { httpMethod: "POST", body: JSON.stringify(body) };
}
