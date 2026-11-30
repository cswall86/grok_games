import http from "node:http";
import fs from "node:fs";
import { handler } from "./netlify/functions/chat.js";

loadEnv(new URL("./.env", import.meta.url));

const port = Number(process.env.PORT || 8787);
const server = http.createServer(async (req, res) => {
  const chunks = [];
  for await (const chunk of req) chunks.push(chunk);
  const body = Buffer.concat(chunks).toString("utf8");
  try {
    const result = await handler({
      httpMethod: req.method,
      body,
      headers: req.headers,
    });
    res.writeHead(result.statusCode, result.headers || {});
    res.end(result.body || "");
  } catch (err) {
    res.writeHead(500, { "Content-Type": "application/json" });
    res.end(JSON.stringify({ error: { message: "Proxy failed" } }));
    console.error(err && err.message ? err.message : err);
  }
});

server.listen(port, () => {
  console.log("Inkbound proxy on http://localhost:" + port + "/");
  console.log("Put that URL in Assets/Settings/InkboundConfig.");
});

function loadEnv(url) {
  if (!fs.existsSync(url)) return;
  for (const line of fs.readFileSync(url, "utf8").split("\n")) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith("#")) continue;
    const eq = trimmed.indexOf("=");
    if (eq < 0) continue;
    const key = trimmed.slice(0, eq).trim();
    let value = trimmed.slice(eq + 1).trim();
    if ((value.startsWith('"') && value.endsWith('"')) || (value.startsWith("'") && value.endsWith("'"))) {
      value = value.slice(1, -1);
    }
    if (!process.env[key]) process.env[key] = value;
  }
}
