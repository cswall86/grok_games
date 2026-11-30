# Inkbound

Inkbound is a short AI-narrated text adventure. You pick Horror or Dark Fantasy, pick how long the session is, and each beat the story offers a few choices (plus an optional line of your own). Horror tracks sanity. Fantasy tracks soul, health, and the things you pick up. Lore you uncover is kept in a Codex between sessions. You can rewind the last few beats.

The Unity project plays in the editor, builds for the browser (WebGL), and can later be built for Steam from the same project. The Anthropic API key never goes in the game.

Unity **6000.6.11f1**. Built-in render pipeline and uGUI, because this is a text game and does not need a scriptable render pipeline. Input is the new Input System.

## Open it

1. Install [Unity Hub](https://unity.com/download), then install editor **6000.6.11f1** (the version in `ProjectSettings/ProjectVersion.txt`). Add the **WebGL Build Support** module if you want a browser build. Add **Windows/Mac/Linux** later for Steam.
2. In the Hub, choose **Add project from disk** and select the `Inkbound` folder (the one that contains `Assets` and `ProjectSettings`, not the repo root).
3. The first open imports packages. That includes the Input System. If Unity asks to restart because the input backend changed, let it restart. The project is already set to **Input System Package (New)** under Project Settings → Player → Active Input Handling.
4. If the Package Manager says uGUI `2.6.0` or Test Framework `1.8.0` does not match this editor, switch that one line in `Packages/manifest.json` to the version Unity offers. Those two packages ship inside the editor. The Input System (`1.20.1`) downloads normally.
5. In the Project window open `Assets/Scenes/Main.unity`. The menus are created when you press Play, so the Scene view looks almost empty. That is expected. `ShaderWarmup` is an inactive canvas that keeps the UI shaders in WebGL builds. Leave it there.

## The key stays on a server

The game sends the story prompt to a small proxy. The proxy is the only thing that knows `ANTHROPIC_API_KEY`. It only accepts POST, it pins the model and the token cap itself, and it ignores any model or token cap a client tries to send.

Default model is `claude-sonnet-4-6`. That id is still active on the Claude API (checked 30 Nov 2026) and it does not spend the reply on hidden reasoning, so the story JSON fits. The current Sonnet is `claude-sonnet-5-5`. To use it, set `ANTHROPIC_MODEL=claude-sonnet-5-5`. The proxy then sends `thinking: {type: "between_tools"}`, which is how that model turns up-front thinking off (it rejects `disabled`). It also sends API version `2026-10-21` for Sonnet 5 and 5.5. Override the header with `ANTHROPIC_VERSION` if you need to.

## Run the proxy on your machine

From `Inkbound/server`:

```bash
cp .env.example .env
```

Put your key in `.env` as `ANTHROPIC_API_KEY=...`. Do not commit `.env`.

```bash
npm start
```

That listens on `http://localhost:8787/`. In Unity, select `Assets/Settings/InkboundConfig` and set **Proxy Url** to:

```text
http://localhost:8787/
```

Press Play. Choose Horror or Fantasy, then a length. The first beat takes a few seconds. If the URL is empty, the game tells you where to paste it instead of crashing.

`npm test` in `server` checks the proxy without calling Anthropic (POST, 405, CORS, and that a client cannot pick the model).

## Put the proxy on Netlify

The function is ESM and lives at `server/netlify/functions/chat.js`, which is the folder `netlify.toml` points at.

1. Create a Netlify site whose base directory is `Inkbound/server` (not the repo root).
2. Add environment variable `ANTHROPIC_API_KEY`.
3. Optional: `ANTHROPIC_MODEL`, `ANTHROPIC_MAX_TOKENS` (default 4096, clamped to 256–8192), `INKBOUND_ALLOWED_ORIGIN`.
4. Deploy. The game URL is `https://<your-site>.netlify.app/.netlify/functions/chat`.
5. Paste that URL into `InkboundConfig`.

`INKBOUND_ALLOWED_ORIGIN` defaults to `*` so a local WebGL page on another port can call the proxy. Before you share the site, set it to the origin that hosts the build (for example `https://your-game.netlify.app`). A standalone Steam build is not a browser, so CORS does not apply to it. Anyone who knows the proxy URL can spend the key, so keep the site URL private or put a lock in front of it when you go public.

Use **https** for a released WebGL build. A page served over https will not call an http proxy. `http://localhost` is fine while both the game and the proxy are local. Release players block plain http (`insecureHttpOption` is development-only). Editor Play and Development builds can still talk to localhost.

## Build for the browser

1. File → Build Profiles → **WebGL** → Switch Platform. The first switch takes a while.
2. Build to a folder outside the project, for example `Builds/WebGL`.
3. Do not double-click `index.html`. Browsers block Unity WebGL from a `file://` page. From the build folder:

```bash
python3 -m http.server 8000
```

4. Open `http://localhost:8000/`. Compression is off in Player Settings so this simple server works. You can turn Brotli or Gzip back on later if the host sends the right `Content-Encoding`.

The build does not contain the API key. It only contains the proxy URL you saved on `InkboundConfig`.

## Codex, rewind, and endings

The Codex is `inkbound-codex.json` under `Application.persistentDataPath` (in the editor that is a folder under your home directory; in WebGL it is the browser profile). It survives a new session. Rewind keeps the last four beats, including the free-text line. A failed beat does not advance the story: the choices stay, and the line under them asks you to try again.

A run ends when the model says so, when the beat count is used up (Quick 10, Full 25, Deep 45), when horror sanity hits 0, or when fantasy health hits 0. If the model does not send a title, one is chosen from the meters.

## Tests

In the editor: **Window → General → Test Runner → EditMode → Run All**. That runs the parser tests and the meter, ending, and prompt tests.

Without the editor, from `Inkbound` (needs the .NET 8 SDK):

```bash
dotnet test LogicTests
```

Those are the same test files. The `LogicTests` project is only for that command. Unity does not import it.

## Steam later

File → Build Profiles → Windows, macOS, or Linux, then Build. Point `InkboundConfig` at the hosted proxy before you build. The key still lives only on the server. You will still want a Steam app id, a depot, and a way to stop strangers from calling the proxy. That is outside this project.

## What was wrong in the React version

Checked against the original files, not assumed:

- `chat.js` used `require` / `exports`, and `package.json` set `"type": "module"`. Node loads that file as ESM and throws `require is not defined` before any request, which is a 500 on the first beat. Reproduced with Node 22.
- `netlify.toml` set the functions directory to `netlify/functions`. The function file that was uploaded was not in that folder, so the host would not have found it. This port puts the function where the toml points.
- The client did `JSON.parse` after stripping fences, with `max_tokens` hard-coded to 1000. A preamble (`Sure, here is the beat:`) still throws, and a cut-off object throws. Both were reproduced. The proxy now allows 4096 tokens, and the game pulls the JSON object out of surrounding text. If that still fails, the beat stays put and you can choose again.
