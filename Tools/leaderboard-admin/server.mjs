#!/usr/bin/env node
// Local web UI for the leaderboards. Start: start.bat (or `node server.mjs`).
//
// Security:
//  - listens only on 127.0.0.1, nothing is reachable from the network;
//  - every API call needs a random session token (from the URL the server opens itself), and Host/Origin
//    are checked: another site open in the browser cannot reach the admin panel (CSRF / DNS rebinding);
//  - nothing works until the master password is entered (only its scrypt hash is in master.json);
//    wrong attempts are slowed down, the session locks itself after IDLE_LOCK_MS without activity;
//  - the UGS key is kept encrypted with the master password (.env.enc), in the clear only in memory.

import { createServer } from "node:http";
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { randomBytes, timingSafeEqual } from "node:crypto";
import { spawn } from "node:child_process";
import {
  HERE, createClient, backup, listBackups, readBackup, audit, readAudit, meta,
} from "./ugs-api.mjs";
import { hasMaster, unlock as unlockMaster, setMaster, hasVault, readVault, writeVault, deleteVault, migratePlainEnv } from "./master.mjs";

const TOKEN = randomBytes(24).toString("hex");
const PORT = Number(process.env.PORT || 0); // 0 = any free port
const PAGE = readFileSync(join(HERE, "ui", "index.html"));

const IDLE_LOCK_MS = 30 * 60 * 1000;

let api = null;          // client after connecting
let vaultKey = null;     // key derived from the master password; null = locked
let lastActivity = 0;
let failedUnlocks = 0;
let unlockBlockedUntil = 0;
let queue = Promise.resolve(); // changes run strictly one at a time

function lock() {
  api = null;
  vaultKey = null;
}

// Routes that work without the master password.
const OPEN = new Set(["GET /api/state", "POST /api/unlock"]);

const routes = {
  "GET /api/state": async () => {
    let saved = null;
    if (vaultKey && hasVault()) {
      try {
        const c = readVault(vaultKey);
        saved = { keyId: c.keyId, projectId: c.projectId, envId: c.envId };
      } catch { saved = null; }
    }
    return {
      hasMaster: hasMaster(),
      unlocked: !!vaultKey,
      retryIn: Math.max(0, Math.ceil((unlockBlockedUntil - Date.now()) / 1000)),
      connected: !!api,
      keyId: api?.keyId ?? null,
      saved,
    };
  },

  "POST /api/unlock": async (b) => {
    if (!hasMaster()) throw new Error("No master password set: run set-master.mjs");
    const wait = unlockBlockedUntil - Date.now();
    if (wait > 0) throw new Error(`Too many attempts. Try again in ${Math.ceil(wait / 1000)} s`);
    const key = await unlockMaster(String(b.password ?? ""));
    if (!key) {
      failedUnlocks++;
      // 3 attempts free, then 5 s, 10 s, 20 s… up to 15 minutes.
      if (failedUnlocks >= 3) unlockBlockedUntil = Date.now() + Math.min(15 * 60, 5 * 2 ** (failedUnlocks - 3)) * 1000;
      audit(null, "unlock-failed", { attempt: failedUnlocks, via: "ui" });
      throw new Error("Wrong password");
    }
    failedUnlocks = 0;
    unlockBlockedUntil = 0;
    vaultKey = key;
    const migrated = migratePlainEnv(key);
    audit(null, "unlock", { via: "ui", ...(migrated ? { migratedPlainEnv: true } : {}) });
    return { migrated };
  },

  "POST /api/lock": async () => {
    lock();
    return {};
  },

  "POST /api/password": async (b) => {
    const oldKey = await unlockMaster(String(b.current ?? ""));
    if (!oldKey) throw new Error("Wrong current password");
    if (String(b.next ?? "") !== String(b.repeat ?? "")) throw new Error("The new passwords do not match");
    vaultKey = await setMaster(String(b.next ?? ""), oldKey);
    audit(api?.keyId ?? null, "password-changed", { via: "ui" });
    return {};
  },

  "POST /api/connect": async (b) => {
    let creds;
    if (b.useSaved) {
      creds = hasVault() ? readVault(vaultKey) : null;
      if (!creds) throw new Error("No saved key");
    } else {
      creds = { keyId: b.keyId, secret: b.secret, projectId: b.projectId, envId: b.envId };
    }
    const client = createClient(creds);
    const boards = await client.listBoards(); // check the key right away
    api = client;
    if (b.remember && !b.useSaved) writeVault(vaultKey, creds);
    return { boards };
  },

  "POST /api/disconnect": async (b) => {
    api = null;
    if (b.forget) deleteVault();
    return {};
  },

  "GET /api/boards": async () => ({ boards: await need().listBoards() }),

  "GET /api/scores": async (_, q) => {
    const entries = await need().getAllScores(req(q.board, "board"));
    return { entries: entries.map(flat) };
  },

  "POST /api/delete": (b) => change(async (a) => {
    const board = req(b.board, "board");
    const ids = arr(b.playerIds);
    const all = await a.getAllScores(board);
    const file = backup(board, all);
    const byId = new Map(all.map((e) => [e.playerId, e]));
    for (const id of ids) {
      await a.deleteScore(board, id);
      audit(a.keyId, "delete", { board, playerId: id, before: byId.get(id) ?? null, via: "ui" });
    }
    return { deleted: ids.length, backup: file };
  }),

  "POST /api/save": (b) => change(async (a) => {
    // b.rows = [{ playerId, score, time, style }]
    const board = req(b.board, "board");
    const rows = arr(b.rows);
    const all = await a.getAllScores(board);
    const file = backup(board, all);
    const byId = new Map(all.map((e) => [e.playerId, e]));
    for (const r of rows) {
      const playerId = req(r.playerId, "playerId");
      const score = num(r.score, "score");
      if (score < 0) throw new Error("score cannot be negative");
      const old = byId.get(playerId);
      const m = meta(old);
      const metadata = {
        t: r.time === "" || r.time == null ? m.t ?? 0 : num(r.time, "time"),
        s: r.style || m.s || "-",
        ...(m.v ? { v: m.v } : {}),
        ...(typeof m.p === "number" ? { p: m.p } : {}),
        admin: true,
      };
      const before = await a.setScore(board, playerId, score, metadata);
      audit(a.keyId, "set", { board, playerId, score, metadata, before, via: "ui" });
    }
    return { saved: rows.length, backup: file };
  }),

  "POST /api/reset": (b) => change(async (a) => {
    const board = req(b.board, "board");
    if (b.confirm !== board) throw new Error("confirmation does not match the board name");
    const file = backup(board, await a.getAllScores(board));
    await a.resetBoard(board, !!b.archive);
    audit(a.keyId, "reset", { board, archive: !!b.archive, via: "ui" });
    return { backup: file };
  }),

  "GET /api/audit": async () => ({ entries: readAudit(300) }),

  "GET /api/backups": async () => ({ files: listBackups() }),

  "GET /api/backup": async (_, q) => ({ entries: arr(readBackup(req(q.file, "file"))).map(flat) }),

  "POST /api/restore": (b) => change(async (a) => {
    // Puts entries from a backup back: all of them or only b.playerIds.
    const board = req(b.board, "board");
    let entries = arr(readBackup(req(b.file, "file")));
    if (Array.isArray(b.playerIds)) {
      const want = new Set(b.playerIds);
      entries = entries.filter((e) => want.has(e.playerId));
    }
    const file = backup(board, await a.getAllScores(board));
    for (const e of entries) {
      const metadata = meta(e);
      const before = await a.setScore(board, e.playerId, e.score, metadata);
      audit(a.keyId, "restore", { board, playerId: e.playerId, score: e.score, metadata, before, from: b.file, via: "ui" });
    }
    return { restored: entries.length, backup: file };
  }),
};

// ------------------------------------------------------------------ helpers

function need() {
  if (!api) throw Object.assign(new Error("not connected"), { status: 401 });
  return api;
}

function change(fn) {
  const a = need();
  const run = queue.then(() => fn(a));
  queue = run.catch(() => {});
  return run;
}

function flat(e) {
  const m = meta(e);
  return {
    playerId: e.playerId, name: e.playerName ?? "", rank: (e.rank ?? 0) + 1, score: e.score,
    time: typeof m.t === "number" ? m.t : null, style: m.s ?? "-", version: m.v ?? null, admin: !!m.admin,
    offTimer: typeof m.p === "number" ? m.p : null,
    updated: e.updatedTime ?? null,
  };
}

function req(v, name) {
  if (v == null || String(v).trim() === "") throw new Error(`missing ${name}`);
  return String(v);
}

function num(v, name) {
  const n = Number(String(v).replace(",", "."));
  if (!Number.isFinite(n)) throw new Error(`${name}: not a number`);
  return n;
}

function arr(v) {
  if (!Array.isArray(v)) throw new Error("expected a list");
  return v;
}

function tokenOk(t) {
  if (typeof t !== "string" || t.length !== TOKEN.length) return false;
  return timingSafeEqual(Buffer.from(t), Buffer.from(TOKEN));
}

// ------------------------------------------------------------------ HTTP

const server = createServer(async (rq, rs) => {
  const port = server.address().port;
  const allowedHosts = [`127.0.0.1:${port}`, `localhost:${port}`];
  if (!allowedHosts.includes(rq.headers.host)) return send(rs, 403, { error: "bad host" });

  const url = new URL(rq.url, `http://${rq.headers.host}`);

  if (rq.method === "GET" && (url.pathname === "/" || url.pathname === "/index.html")) {
    rs.writeHead(200, {
      "Content-Type": "text/html; charset=utf-8",
      "Cache-Control": "no-store",
      "X-Frame-Options": "DENY",
      "Referrer-Policy": "no-referrer",
      "Content-Security-Policy": "default-src 'self'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'",
    });
    return rs.end(PAGE);
  }

  const route = routes[`${rq.method} ${url.pathname}`];
  if (!route) return send(rs, 404, { error: "not found" });

  const origin = rq.headers.origin;
  if (origin && !allowedHosts.map((h) => `http://${h}`).includes(origin)) return send(rs, 403, { error: "bad origin" });
  if (!tokenOk(rq.headers["x-admin-token"])) return send(rs, 403, { error: "bad session token — reopen the page from start.bat" });

  const routeKey = `${rq.method} ${url.pathname}`;
  if (vaultKey && Date.now() - lastActivity > IDLE_LOCK_MS) lock(); // idle auto-lock
  if (!OPEN.has(routeKey)) {
    if (!vaultKey) return send(rs, 423, { error: "locked", locked: true });
    lastActivity = Date.now();
  }

  try {
    const body = rq.method === "POST" ? await readJson(rq) : {};
    const result = await route(body, Object.fromEntries(url.searchParams));
    if (routeKey === "POST /api/unlock") lastActivity = Date.now();
    send(rs, 200, result);
  } catch (e) {
    send(rs, e.status === 401 && !api ? 401 : 400, { error: e.message });
    return;
  }
});

function readJson(rq) {
  return new Promise((resolve, reject) => {
    let size = 0;
    const chunks = [];
    rq.on("data", (c) => {
      size += c.length;
      if (size > 5 * 1024 * 1024) { reject(new Error("request too large")); rq.destroy(); }
      else chunks.push(c);
    });
    rq.on("end", () => {
      try { resolve(chunks.length ? JSON.parse(Buffer.concat(chunks).toString("utf8")) : {}); }
      catch { reject(new Error("bad JSON")); }
    });
    rq.on("error", reject);
  });
}

function send(rs, status, obj) {
  rs.writeHead(status, { "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store" });
  rs.end(JSON.stringify(obj));
}

if (!hasMaster()) {
  console.log("No master password set. Set it first:\n  node set-master.mjs\n");
}

server.listen(PORT, "127.0.0.1", () => {
  const url = `http://127.0.0.1:${server.address().port}/#t=${TOKEN}`;
  console.log("Leaderboard admin is running.");
  console.log("If the browser did not open, open this link:\n  " + url);
  console.log("\nClose this window to stop it.");
  if (!process.env.NO_BROWSER) openBrowser(url);
});

function openBrowser(url) {
  try {
    if (process.platform === "win32") spawn("cmd", ["/c", "start", "", url.replace(/&/g, "^&")], { detached: true, stdio: "ignore" }).unref();
    else if (process.platform === "darwin") spawn("open", [url], { detached: true, stdio: "ignore" }).unref();
    else spawn("xdg-open", [url], { detached: true, stdio: "ignore" }).unref();
  } catch { /* the link is printed in the console */ }
}
