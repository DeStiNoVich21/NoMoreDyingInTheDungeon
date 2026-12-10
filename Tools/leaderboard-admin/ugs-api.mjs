// Shared UGS Leaderboards admin code for the CLI (ugs-lb.mjs) and the web UI (server.mjs).
// Node 18+, no dependencies.

import { readFileSync, writeFileSync, appendFileSync, mkdirSync, existsSync, readdirSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { userInfo } from "node:os";

export const HERE = dirname(fileURLToPath(import.meta.url));
export const ENV_FILE = join(HERE, ".env");
export const BACKUP_DIR = join(HERE, "backups");
export const AUDIT_FILE = join(HERE, "audit.log");

const ADMIN = "https://services.api.unity.com";
const GAME = "https://leaderboards.services.api.unity.com";

export const CRED_KEYS = ["UGS_KEY_ID", "UGS_SECRET_KEY", "UGS_PROJECT_ID", "UGS_ENV_ID"];

/**
 * creds = { keyId, secret, projectId, envId }
 * Admin API (list/delete/reset): Basic with the service account key.
 * Game API (read/write scores): the key is exchanged for a token, as in Cloud Code.
 */
export function createClient(creds) {
  for (const k of ["keyId", "secret", "projectId", "envId"]) {
    if (!creds[k] || !String(creds[k]).trim()) throw new Error(`not filled in: ${k}`);
  }
  const { keyId, secret, projectId, envId } = Object.fromEntries(
    Object.entries(creds).map(([k, v]) => [k, String(v).trim()]));
  const basic = "Basic " + Buffer.from(`${keyId}:${secret}`).toString("base64");
  let token = null;
  let tokenUntil = 0;

  async function admin(method, path, body) {
    return request(method, `${ADMIN}/leaderboards/v1/projects/${enc(projectId)}/environments/${enc(envId)}${path}`, basic, body);
  }

  async function game(method, path, body) {
    if (!token || Date.now() > tokenUntil) {
      const res = await request("POST",
        `${ADMIN}/auth/v1/token-exchange?projectId=${enc(projectId)}&environmentId=${enc(envId)}`, basic, {});
      token = "Bearer " + res.accessToken;
      tokenUntil = Date.now() + 45 * 60 * 1000; // tokens last ~1 hour; renew early
    }
    return request(method, `${GAME}/v1/projects/${enc(projectId)}${path}`, token, body);
  }

  const client = {
    keyId,

    async listBoards() {
      const res = await admin("GET", "/leaderboards");
      return res.results ?? res;
    },

    async getScores(board, offset = 0, limit = 50) {
      return game("GET", `/leaderboards/${enc(board)}/scores?offset=${offset}&limit=${limit}&includeMetadata=true`);
    },

    async getAllScores(board) {
      const all = [];
      for (let offset = 0; ; offset += 1000) {
        const page = await client.getScores(board, offset, 1000);
        all.push(...page.results);
        if (page.results.length < 1000) return all;
      }
    },

    async getPlayerScore(board, playerId) {
      try {
        return await game("GET", `/leaderboards/${enc(board)}/scores/players/${enc(playerId)}?includeMetadata=true`);
      } catch (e) {
        if (e.status === 404) return null;
        throw e;
      }
    },

    async deleteScore(board, playerId) {
      await admin("DELETE", `/leaderboards/${enc(board)}/scores/players/${enc(playerId)}`);
    },

    /**
     * Writes exactly `score`. A board that keeps the best result would ignore a lower score,
     * so an existing entry is deleted first.
     */
    async setScore(board, playerId, score, metadata) {
      const before = await client.getPlayerScore(board, playerId);
      if (before) await client.deleteScore(board, playerId);
      await game("POST", `/leaderboards/${enc(board)}/scores/players/${enc(playerId)}`, { score, metadata });
      return before;
    },

    async resetBoard(board, archive) {
      await admin("POST", `/leaderboards/${enc(board)}/reset${archive ? "?archive=true" : ""}`);
    },
  };
  return client;
}

async function request(method, url, auth, body) {
  const res = await fetch(url, {
    method,
    headers: { Authorization: auth, ...(body !== undefined ? { "Content-Type": "application/json" } : {}) },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  });
  const text = await res.text();
  if (!res.ok) {
    const hint = res.status === 401 ? " (wrong key or secret)"
      : res.status === 403 ? " (the service account lacks permissions: give it the Leaderboards Admin role)"
      : res.status === 404 ? " (not found: check Project ID / Environment ID / board ID)" : "";
    const err = new Error(`${method} ${url.replace(/\?.*/, "")} → ${res.status}${hint}: ${text.slice(0, 300)}`);
    err.status = res.status;
    throw err;
  }
  return text ? JSON.parse(text) : null;
}

// ------------------------------------------------------------------ entries

export function meta(e) {
  if (!e || !e.metadata) return {};
  if (typeof e.metadata === "object") return e.metadata;
  try { return JSON.parse(e.metadata); } catch { return {}; }
}

// ------------------------------------------------------------------ safety

export function backup(board, entries) {
  const file = join(BACKUP_DIR, `${safe(board)}-${stamp()}.json`);
  mkdirSync(BACKUP_DIR, { recursive: true });
  writeFileSync(file, JSON.stringify(entries, null, 2));
  return file;
}

export function listBackups() {
  if (!existsSync(BACKUP_DIR)) return [];
  return readdirSync(BACKUP_DIR).filter((f) => f.endsWith(".json")).sort().reverse();
}

export function readBackup(name) {
  if (!/^[\w.-]+\.json$/.test(name)) throw new Error("bad file name");
  return JSON.parse(readFileSync(join(BACKUP_DIR, name), "utf8"));
}

export function audit(keyId, action, data) {
  const line = JSON.stringify({ at: new Date().toISOString(), by: userInfo().username, keyId, action, ...data });
  appendFileSync(AUDIT_FILE, line + "\n");
}

export function readAudit(limit = 200) {
  if (!existsSync(AUDIT_FILE)) return [];
  const lines = readFileSync(AUDIT_FILE, "utf8").trim().split(/\r?\n/).filter(Boolean);
  return lines.slice(-limit).reverse().map((l) => { try { return JSON.parse(l); } catch { return { raw: l }; } });
}

// ------------------------------------------------------------------ .env

export function loadDotEnv(file = ENV_FILE) {
  const out = {};
  if (!existsSync(file)) return out;
  for (const line of readFileSync(file, "utf8").split(/\r?\n/)) {
    const m = /^\s*([A-Z0-9_]+)\s*=\s*(.*?)\s*$/.exec(line);
    if (m) out[m[1]] = m[2].replace(/^["']|["']$/g, "");
  }
  return out;
}

export function saveDotEnv(values, file = ENV_FILE) {
  const body = [
    "# Leaderboard admin key. NEVER commit this file (it is in .gitignore).",
    ...CRED_KEYS.map((k) => `${k}=${values[k] ?? ""}`),
    "",
  ].join("\n");
  writeFileSync(file, body, { mode: 0o600 });
}

export function credsFromEnv(env) {
  return { keyId: env.UGS_KEY_ID, secret: env.UGS_SECRET_KEY, projectId: env.UGS_PROJECT_ID, envId: env.UGS_ENV_ID };
}

// ------------------------------------------------------------------ misc

export function enc(s) { return encodeURIComponent(s); }
export function stamp() { return new Date().toISOString().replace(/[:.]/g, "-"); }
function safe(s) { return String(s).replace(/[^\w-]/g, "_"); }
