import {
  StorySession,
  fantasyMood,
  gentle,
  horrorStage,
  loreDate,
  readCodex,
  sessionById,
  tryParseModelResponse,
  writeCodex,
} from "./logic.js";

const CODEX_KEY = "inkbound-codex";
const story = new StorySession();

const ui = {
  panel: "landing",
  genre: null,
  loading: false,
  error: "",
  revealed: 0,
  textDone: false,
  serial: 0,
  mock: false,
  codex: loadCodex(),
  codexOpen: false,
};

let revealTimer = 0;

const $ = (selector) => document.querySelector(selector);

function loadCodex() {
  try {
    return readCodex(localStorage.getItem(CODEX_KEY));
  } catch {
    return [];
  }
}

function saveCodex() {
  try {
    localStorage.setItem(CODEX_KEY, writeCodex(ui.codex));
  } catch {
    // The story still plays if the browser blocks storage.
  }
}

function keepLore() {
  if (!story.pendingLore) return;
  ui.codex.push({ text: story.pendingLore, date: loreDate() });
  saveCodex();
  story.pendingLore = null;
}

function stopReveal() {
  clearTimeout(revealTimer);
}

function beginReveal(skip) {
  stopReveal();
  if (skip || story.sentences.length === 0) {
    ui.revealed = story.sentences.length;
    ui.textDone = true;
    render();
    return;
  }
  ui.revealed = 0;
  ui.textDone = false;
  render();
  const step = () => {
    ui.revealed += 1;
    render();
    if (ui.revealed >= story.sentences.length) {
      revealTimer = setTimeout(() => {
        ui.textDone = true;
        render();
      }, 250);
      return;
    }
    revealTimer = setTimeout(step, 680);
  };
  revealTimer = setTimeout(step, 380);
}

async function postBeat(system, user) {
  const serial = ++ui.serial;
  ui.loading = true;
  ui.error = "";
  render();
  try {
    const res = await fetch("/.netlify/functions/chat", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ system, messages: [{ role: "user", content: user }] }),
    });
    const text = await res.text();
    if (serial !== ui.serial) return null;
    noteMock(res, text);
    const parsed = tryParseModelResponse(text);
    ui.loading = false;
    if (!parsed.ok) {
      ui.error = gentle(parsed.error || (res.ok ? "" : "HTTP " + res.status));
      render();
      return null;
    }
    return parsed.beat;
  } catch (err) {
    if (serial !== ui.serial) return null;
    ui.loading = false;
    ui.error = gentle(err && err.message ? err.message : "The request failed.");
    render();
    return null;
  }
}

function noteMock(res, text) {
  if (res.headers.get("X-Inkbound-Mode") === "mock") ui.mock = true;
  try {
    const envelope = JSON.parse(text);
    if (envelope && envelope.mock === true) ui.mock = true;
  } catch {
    // A bad body is reported by the parser. It is not a mock flag.
  }
}

async function begin(sessionId) {
  if (ui.loading || !ui.genre) return;
  story.prepare(ui.genre, sessionId);
  const beat = await postBeat(story.systemPrompt(), story.openingUserMessage());
  if (!beat) return;
  story.applyOpening(beat);
  keepLore();
  ui.panel = "playing";
  beginReveal(false);
}

async function pick(choice) {
  if (ui.loading || !ui.textDone || story.ended) return;
  const field = $("[data-wildcard]");
  if (field && !field.hidden) story.wildcardText = field.value;
  const system = story.systemPrompt();
  const user = story.choiceUserMessage(choice);
  const beat = await postBeat(system, user);
  if (!beat) return;
  story.applyChoice(choice, beat);
  keepLore();
  beginReveal(false);
}

function restore() {
  if (ui.loading) return;
  if (!story.restore()) return;
  ui.error = "";
  beginReveal(true);
}

function playAgain() {
  ui.serial += 1;
  ui.loading = false;
  ui.error = "";
  stopReveal();
  ui.panel = "session";
  render();
}

function mainMenu() {
  ui.serial += 1;
  ui.loading = false;
  ui.error = "";
  ui.genre = null;
  stopReveal();
  ui.panel = "landing";
  render();
}

function showCodex() {
  ui.codexOpen = true;
  render();
}

function hideCodex() {
  ui.codexOpen = false;
  render();
}

function render() {
  const playing = ui.panel === "playing";
  const genre = playing ? story.genre : ui.genre;
  document.body.dataset.genre = genre || "none";
  document.body.dataset.stage = playing && story.genre === "horror" ? String(horrorStage(story.sanity)) : "0";
  document.body.dataset.mood = playing && story.genre === "fantasy" ? fantasyMood(story.duality) : "neutral";

  $("[data-mock]").hidden = !ui.mock;
  $("[data-panel='landing']").hidden = ui.panel !== "landing";
  $("[data-panel='session']").hidden = ui.panel !== "session";
  $("[data-panel='playing']").hidden = !playing;
  $("[data-top]").hidden = !playing;
  $("[data-progress-wrap]").hidden = !playing;

  const landingCodex = $("[data-landing-codex]");
  landingCodex.hidden = ui.codex.length === 0;
  const noun = ui.codex.length === 1 ? "fragment" : "fragments";
  landingCodex.textContent = "◆  CODEX  ·  " + ui.codex.length + " " + noun;

  const sessionGenre = $("[data-session-genre]");
  sessionGenre.textContent = ui.genre ? ui.genre.toUpperCase() : "";
  $("[data-session-loading]").hidden = !(ui.panel === "session" && ui.loading);
  const sessionError = $("[data-session-error]");
  sessionError.hidden = !(ui.panel === "session" && ui.error);
  sessionError.textContent = ui.error;
  for (const button of document.querySelectorAll("[data-session], [data-back]")) {
    button.disabled = ui.loading;
  }

  if (playing) renderPlaying();
  renderCodex();
}

function renderPlaying() {
  const info = sessionById(story.sessionId);
  const max = info.beats;
  $("[data-beat]").textContent = story.beat + " / " + max;
  $("[data-progress]").style.width = Math.min(100, (story.beat / max) * 100) + "%";

  const horror = story.genre === "horror";
  $("[data-meter='sanity']").hidden = !horror;
  $("[data-meter='health']").hidden = horror;
  $("[data-meter='soul']").hidden = horror;
  $("[data-sanity-label]").textContent = "SANITY " + story.sanity;
  $("[data-sanity-fill]").style.width = story.sanity + "%";
  $("[data-sanity-fill]").style.background = "hsl(" + (story.sanity * 0.35) + " 65% 38%)";
  $("[data-health-label]").textContent = "HP " + story.health;
  $("[data-health-fill]").style.width = story.health + "%";
  const soulPct = (Math.abs(story.duality) / 50) * 50;
  const soulLeft = story.duality >= 0 ? 50 : 50 - soulPct;
  const soul = $("[data-soul-fill]");
  soul.style.left = soulLeft + "%";
  soul.style.width = soulPct + "%";
  soul.style.background = story.duality > 0 ? "#c49018" : "#7a1818";
  const sign = story.duality > 0 ? "+" : "";
  $("[data-soul-label]").textContent = "SOUL " + sign + story.duality;

  const shown = story.sentences.slice(0, ui.revealed);
  $("[data-prose]").textContent = shown.join(" ");

  const inventory = $("[data-inventory]");
  inventory.replaceChildren();
  const showItems = ui.textDone && !horror && story.inventory.length > 0;
  inventory.hidden = !showItems;
  if (showItems) {
    for (const item of story.inventory) {
      const chip = document.createElement("span");
      chip.textContent = "◈  " + item;
      inventory.appendChild(chip);
    }
  }

  const showChoices = ui.textDone && !ui.loading && !story.ended;
  $("[data-play-loading]").hidden = !(ui.loading && (story.sentences.length === 0 || ui.textDone) && !story.ended);

  const showWild = showChoices && story.wildcard;
  const label = $("[data-wildcard-label]");
  const field = $("[data-wildcard]");
  label.hidden = !showWild;
  field.hidden = !showWild;
  label.textContent = story.wildcard || "";
  if (document.activeElement !== field && field.value !== (story.wildcardText || "")) {
    field.value = story.wildcardText || "";
  }

  const choices = $("[data-choices]");
  choices.replaceChildren();
  if (showChoices) {
    story.choices.forEach((choice, index) => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "choice";
      button.dataset.choiceIndex = String(index);
      button.textContent = String.fromCharCode(65 + index) + ".   " + choice;
      choices.appendChild(button);
    });
    if (story.checkpoints.length > 0) {
      const rewind = document.createElement("button");
      rewind.type = "button";
      rewind.className = "rewind";
      rewind.dataset.rewind = "1";
      rewind.textContent = "↩  Return to last crossroads";
      choices.appendChild(rewind);
    }
  }

  const playError = $("[data-play-error]");
  playError.hidden = !(showChoices && ui.error);
  playError.textContent = ui.error;

  const ending = $("[data-ending]");
  const showEnd = ui.textDone && story.ended;
  ending.hidden = !showEnd;
  if (showEnd) {
    $("[data-ending-title]").textContent = story.reputationTitle || "";
    const meters = horror
      ? "Sanity remaining: " + story.sanity + "%"
      : "Soul: " + (story.duality > 0 ? "+" : "") + story.duality + "  ·  Health: " + story.health + "%";
    $("[data-ending-stats]").textContent = meters + "  ·  " + info.label;
    $("[data-ending-rewind]").hidden = story.checkpoints.length === 0;
  }
}

function renderCodex() {
  $("[data-codex]").hidden = !ui.codexOpen;
  if (!ui.codexOpen) return;
  const list = $("[data-codex-list]");
  list.replaceChildren();
  if (ui.codex.length === 0) {
    const empty = document.createElement("p");
    empty.className = "empty-lore";
    empty.textContent = "No lore uncovered yet.";
    list.appendChild(empty);
    return;
  }
  for (let i = ui.codex.length - 1; i >= 0; i--) {
    const entry = ui.codex[i];
    const block = document.createElement("p");
    block.className = "lore";
    const quote = document.createElement("q");
    quote.textContent = entry.text;
    const when = document.createElement("time");
    when.textContent = entry.date || "";
    block.append(quote, when);
    list.appendChild(block);
  }
}

document.body.addEventListener("click", (event) => {
  const genre = event.target.closest("[data-genre-pick]");
  if (genre) {
    if (ui.loading) return;
    ui.genre = genre.dataset.genrePick;
    ui.error = "";
    ui.panel = "session";
    render();
    return;
  }
  const session = event.target.closest("[data-session]");
  if (session) {
    begin(session.dataset.session);
    return;
  }
  if (event.target.closest("[data-back]")) {
    if (ui.loading) return;
    ui.genre = null;
    ui.error = "";
    ui.panel = "landing";
    render();
    return;
  }
  const choice = event.target.closest("[data-choice-index]");
  if (choice) {
    pick(story.choices[Number(choice.dataset.choiceIndex)]);
    return;
  }
  if (event.target.closest("[data-rewind], [data-ending-rewind]")) {
    restore();
    return;
  }
  if (event.target.closest("[data-play-again]")) {
    playAgain();
    return;
  }
  if (event.target.closest("[data-menu]")) {
    mainMenu();
    return;
  }
  if (event.target.closest("[data-codex-open]")) {
    showCodex();
    return;
  }
  if (event.target.closest("[data-codex-close]")) {
    hideCodex();
  }
});

const field = $("[data-wildcard]");
field.addEventListener("input", () => {
  story.wildcardText = field.value;
});
field.addEventListener("keydown", (event) => {
  if (event.key !== "Enter") return;
  if (!ui.textDone || ui.loading || story.ended || story.choices.length === 0) return;
  event.preventDefault();
  story.wildcardText = field.value;
  pick(story.choices[0]);
});

async function detectServer() {
  try {
    const res = await fetch("/.netlify/functions/chat", { method: "OPTIONS" });
    ui.mock = res.headers.get("X-Inkbound-Mode") === "mock";
    render();
  } catch {
    $("[data-offline]").hidden = false;
  }
}

render();
detectServer();
