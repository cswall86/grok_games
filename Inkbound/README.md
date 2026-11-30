# Inkbound

Inkbound is a short AI-narrated text adventure you play in the browser. Pick Horror or Dark Fantasy, pick how long the session is, and each beat offers a few choices plus an optional line of your own.

Horror tracks sanity. Dark fantasy tracks soul, health, and the things you pick up. Lore you uncover is kept in a Codex in this browser, including after you start a new session. You can rewind the last four beats.

The page never sees the API key. It only talks to a Netlify function, and that function reads the key from the environment.

## What you need installed

- Node.js 22 or newer. This was tested on Node 22.
- A terminal.

You do not need to install Netlify’s CLI ahead of time. The command below downloads it.

## Play on your machine

1. Open a terminal and go into this folder:

   ```bash
   cd Inkbound
   ```

2. Copy the sample environment file:

   ```bash
   cp .env.example .env
   ```

3. Open `.env` in a text editor.

   - To play without a key, set `INKBOUND_MOCK=1`. The function writes one fixed chapter for each genre. Meters, the codex, rewind, and the ending still work. Your choices are sent, and the fixed chapter does not branch on them. A gold banner at the top of the page says **Mock story**.
   - To play the real model, put your key in `ANTHROPIC_API_KEY` and leave `INKBOUND_MOCK` empty. If `INKBOUND_MOCK` is `1`, the key is not used.

   Do not commit `.env`.

4. Run the tests. They do not call Anthropic:

   ```bash
   npm test
   ```

   You should see every test pass, including the proxy tests and a 10-beat mock playthrough.

5. Start the local site:

   ```bash
   npx --yes netlify-cli dev --offline
   ```

   `--offline` means the CLI will not ask you to log in to Netlify. The first run downloads the CLI, which needs a network.

6. Wait until the terminal prints both of these, with no error about the function failing to load:

   ```text
   Loaded function chat
   Local dev server ready: http://localhost:8888
   ```

   The port is 8888 unless something else is already using it. Use the URL the terminal prints.

7. Open that URL in a browser.

   You should see the title **INKBOUND** and two cards, Horror and Fantasy. With mock mode on, a gold bar at the top says the model is not being called.

8. Click **Horror**, then **Quick Tale** (~10 min, 10 beats).

   The button shows **THE INK FLOWS…** for a moment. Then the first scene appears one sentence at a time, and three choices appear under it. Sanity stays at 100 on this opening beat. The header says `1 / 10`.

9. Click a choice.

   Sanity drops below 100. The header moves to `2 / 10`. Click the diamond (◆) in the header. The Codex opens with a lore fragment and today’s date. Click the dark area or × to close it.

10. Keep choosing. On one beat a line asks “What do you whisper to the dark?” Type anything, then click a choice. The typed line is sent with that choice.

11. After at least one choice, **↩ Return to last crossroads** is under the choices. Click it.

    The prose, the beat number, and sanity go back to the previous beat. Fragments already saved stay in the Codex. You can rewind up to four beats.

12. Keep choosing until the header says `10 / 10`.

    You should see **YOUR STORY ENDS HERE**, a title (in mock mode, **Still Breathing**), and your remaining sanity. **Play Again** returns to the length menu. **Main Menu** returns to Horror and Fantasy. The front page now has a Codex link, and the count is still there after a refresh.

13. Optional: start **Fantasy** the same way. The header shows **HP** and **SOUL** instead of sanity. After the first choice in mock mode you are holding a rusted key, health is below 100, and soul is no longer 0.

A bad reply from the model does not wipe the scene. The choices stay, sanity does not change, and a line says **The ink smudged. The story is still here — try that again.**

Stop the server with Ctrl+C in the terminal.

## Put it on Netlify

1. Merge this project, or push the branch, so GitHub has the `Inkbound` folder.
2. In Netlify, choose **Add new site**, then **Import an existing project**, and pick this repository.
3. Set the **base directory** to `Inkbound`. This matters. The repo root is not the game. Netlify has to build from the folder that contains `netlify.toml`.
4. Leave the build command empty. There is nothing to compile. `netlify.toml` already sets the publish folder to `public` and the functions folder to `netlify/functions`. If the form asks you to confirm those, use `public` and `netlify/functions`.
5. Open **Site configuration → Environment variables** and add:

   | Name | Required | What to put |
   | --- | --- | --- |
   | `ANTHROPIC_API_KEY` | Yes, for the real model | Your Anthropic key. This is the only place the key lives. |
   | `ANTHROPIC_MODEL` | No | Defaults to `claude-sonnet-4-6`. Set `claude-sonnet-5-5` to use the current Sonnet. The function turns that model’s up-front thinking off so the story JSON still fits. |
   | `ANTHROPIC_MAX_TOKENS` | No | Defaults to `4096`, and is clamped between 256 and 8192. A beat is several sentences of JSON, so 1000 is too small. |
   | `ANTHROPIC_VERSION` | No | Leave unset. The function picks `2023-06-01`, or `2026-10-21` for Sonnet 5 and 5.5. |
   | `INKBOUND_ALLOWED_ORIGIN` | No | Defaults to `*`. Set it to your site origin, such as `https://your-site.netlify.app`, before you share the URL. |
   | `INKBOUND_MOCK` | No | Leave this unset on the live site. Set it to `1` only if you want the fixed chapter instead of the model. |

6. Deploy the site.
7. Open the site URL Netlify gives you (`https://something.netlify.app`).

   You should see the same **INKBOUND** screen as on your machine. With a key set and `INKBOUND_MOCK` unset, there is no gold mock banner. The first beat takes a few seconds. The rest of the play matches the local steps above: genre, length, meters, codex, rewind, and an ending at beat 10, 25, or 45.

Anyone who can open the site can spend the key, because the function does not have a login. Keep the URL private, or put a lock in front of it, before you share it.

## Environment variables

The function reads these and nothing else. The browser bundle does not contain them.

- `ANTHROPIC_API_KEY` — required unless `INKBOUND_MOCK=1`
- `ANTHROPIC_MODEL` — optional, default `claude-sonnet-4-6`
- `ANTHROPIC_MAX_TOKENS` — optional, default `4096`
- `ANTHROPIC_VERSION` — optional
- `INKBOUND_ALLOWED_ORIGIN` — optional, default `*`
- `INKBOUND_MOCK` — optional, `1` plays the fixed chapter and does not call Anthropic
