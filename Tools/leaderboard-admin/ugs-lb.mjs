#!/usr/bin/env node
// Command-line version of the leaderboard admin tool. For the window version, run start.bat (server.mjs).
//
// Credentials: environment variables UGS_KEY_ID, UGS_SECRET_KEY, UGS_PROJECT_ID, UGS_ENV_ID,
// or the key saved in the window version (.env.enc) — then the master password is asked.
// Every change asks for confirmation (--yes to skip it), makes a backup in backups/ and is written to audit.log.

import { createInterface } from "node:readline/promises";
import { createClient, credsFromEnv, loadDotEnv, backup, audit, meta, BACKUP_DIR, stamp } from "./ugs-api.mjs";
import { hasMaster, hasVault, unlock, readVault } from "./master.mjs";
import { lines } from "./prompt.mjs";
import { join } from "node:path";
import { writeFileSync, mkdirSync } from "node:fs";

const [cmd, ...rest] = process.argv.slice(2);
const { args, flags } = parseArgs(rest);

const COMMANDS = {
  boards:  { usage: "boards", help: "list leaderboards", run: boards },
  scores:  { usage: "scores <board> [--limit 50] [--offset 0]", help: "show entries", run: scores },
  find:    { usage: "find <board> <name or playerId>", help: "find an entry by name/ID", run: find },
  export:  { usage: "export <board> [file.json]", help: "save the whole board to a file", run: exportBoard },
  delete:  { usage: "delete <board> <playerId> [--yes]", help: "delete one player's entry", run: del },
  purge:   { usage: "purge <board> --above <score> | --faster <sec> [--yes]", help: "delete all entries above a score / faster than a time", run: purge },
  set:     { usage: "set <board> <playerId> <score> [--time T] [--style S] [--yes]", help: "write a score by hand", run: setScore },
  reset:   { usage: "reset <board> [--archive] [--yes]", help: "clear the whole board", run: reset },
};

let api;

async function main() {
  if (!cmd || !COMMANDS[cmd]) {
    console.log("Usage: node ugs-lb.mjs <command>   (window: start.bat)\n");
    for (const c of Object.values(COMMANDS)) console.log(`  ${c.usage.padEnd(62)} ${c.help}`);
    process.exit(cmd ? 1 : 0);
  }
  const env = { ...loadDotEnv(), ...pickEnv(process.env) };
  let creds = credsFromEnv(env);
  if (!creds.keyId && hasMaster() && hasVault()) {
    const input = await lines();
    const key = await unlock(await input.ask("Master password: "));
    if (!key) throw new Error("wrong master password");
    creds = readVault(key);
  }
  api = createClient(creds);
  await COMMANDS[cmd].run();
}

async function boards() {
  for (const b of await api.listBoards())
    console.log(`${b.id.padEnd(40)} ${b.name ?? ""}  sort=${b.sortOrder ?? "?"}  update=${b.updateType ?? "?"}`);
}

async function scores() {
  const page = await api.getScores(need(0, "board"), Number(flags.offset ?? 0), Number(flags.limit ?? 50));
  printEntries(page.results);
  console.log(`\nshown ${page.results.length} of ${page.total ?? "?"}`);
}

async function find() {
  const board = need(0, "board");
  const q = need(1, "name or playerId").toLowerCase();
  const all = await api.getAllScores(board);
  printEntries(all.filter((e) => e.playerId.toLowerCase() === q || (e.playerName ?? "").toLowerCase().includes(q)));
}

async function exportBoard() {
  const board = need(0, "board");
  const all = await api.getAllScores(board);
  const file = args[1] ?? join(BACKUP_DIR, `${board}-${stamp()}.json`);
  if (args[1]) writeFileSync(file, JSON.stringify(all, null, 2));
  else { mkdirSync(BACKUP_DIR, { recursive: true }); writeFileSync(file, JSON.stringify(all, null, 2)); }
  console.log(`${all.length} entries → ${file}`);
}

async function del() {
  const board = need(0, "board");
  const playerId = need(1, "playerId");
  const before = await api.getPlayerScore(board, playerId);
  if (!before) throw new Error("the player has no entry on this board");
  printEntries([before]);
  await confirm(`Delete this entry from ${board}?`);
  console.log("backup:", backup(board, await api.getAllScores(board)));
  await api.deleteScore(board, playerId);
  audit(api.keyId, "delete", { board, playerId, before, via: "cli" });
  console.log("Deleted.");
}

async function purge() {
  const board = need(0, "board");
  const above = flags.above != null ? Number(flags.above) : null;
  const faster = flags.faster != null ? Number(flags.faster) : null;
  if (above == null && faster == null) throw new Error("specify --above <score> and/or --faster <sec>");
  const all = await api.getAllScores(board);
  const victims = all.filter((e) => {
    const t = meta(e).t;
    return (above != null && e.score > above) || (faster != null && typeof t === "number" && t < faster);
  });
  if (!victims.length) return console.log("Nothing to delete.");
  printEntries(victims);
  await confirm(`Delete ${victims.length} entries from ${board}?`);
  console.log("backup:", backup(board, all));
  for (const e of victims) {
    await api.deleteScore(board, e.playerId);
    audit(api.keyId, "delete", { board, playerId: e.playerId, before: e, reason: `purge above=${above} faster=${faster}`, via: "cli" });
  }
  console.log(`Deleted ${victims.length}.`);
}

async function setScore() {
  const board = need(0, "board");
  const playerId = need(1, "playerId");
  const score = Number(need(2, "score"));
  if (!Number.isFinite(score) || score < 0) throw new Error("score must be a non-negative number");
  const current = await api.getPlayerScore(board, playerId);
  if (current) printEntries([current]);
  const m = meta(current);
  const metadata = { t: flags.time != null ? Number(flags.time) : m.t ?? 0, s: flags.style ?? m.s ?? "-", v: m.v, admin: true };
  await confirm(`Write ${score} for ${playerId} on ${board}?`);
  console.log("backup:", backup(board, await api.getAllScores(board)));
  const before = await api.setScore(board, playerId, score, metadata);
  audit(api.keyId, "set", { board, playerId, score, metadata, before, via: "cli" });
  console.log("Written.");
}

async function reset() {
  const board = need(0, "board");
  await confirm(`Clear the WHOLE board ${board}${flags.archive ? " (with an archive in UGS)" : ""}?`);
  console.log("backup:", backup(board, await api.getAllScores(board)));
  await api.resetBoard(board, !!flags.archive);
  audit(api.keyId, "reset", { board, archive: !!flags.archive, via: "cli" });
  console.log("Board cleared.");
}

function printEntries(list) {
  for (const e of list) {
    const m = meta(e);
    console.log(
      `#${String((e.rank ?? 0) + 1).padStart(4)}  ${String(e.score).padStart(7)}  ` +
      `t=${m.t ?? "?"}  off=${m.p ?? "?"}  ${m.s ?? "-"}  v=${m.v ?? "?"}${m.admin ? "  [admin]" : ""}  ` +
      `${(e.playerName ?? "").padEnd(24)} ${e.playerId}`);
  }
}

async function confirm(question) {
  if (flags.yes) return;
  const rl = createInterface({ input: process.stdin, output: process.stdout });
  const answer = (await rl.question(`${question} [y/N] `)).trim().toLowerCase();
  rl.close();
  if (!["y", "yes", "д", "да"].includes(answer)) throw new Error("cancelled");
}

function parseArgs(list) {
  const args = [], flags = {};
  for (let i = 0; i < list.length; i++) {
    const a = list[i];
    if (a.startsWith("--")) {
      const next = list[i + 1];
      if (next !== undefined && !next.startsWith("--")) { flags[a.slice(2)] = next; i++; } else flags[a.slice(2)] = true;
    } else args.push(a);
  }
  return { args, flags };
}

function pickEnv(env) {
  return Object.fromEntries(["UGS_KEY_ID", "UGS_SECRET_KEY", "UGS_PROJECT_ID", "UGS_ENV_ID"].filter((k) => env[k]).map((k) => [k, env[k]]));
}

function need(i, name) {
  if (args[i] == null) throw new Error(`missing argument: ${name}. Usage: ${COMMANDS[cmd].usage}`);
  return args[i];
}

main().catch((e) => { console.error("Error:", e.message); process.exit(1); });
