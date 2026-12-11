/*
 * Cloud Code script "Leaderboard" — the ONLY way scores get into the leaderboards.
 *
 * Players can no longer write leaderboards directly (see AccessControl/*.ac).
 * The client reports the run AS IT HAPPENS, and the server checks it against its own clock:
 *
 * action = "start"      — level timer started. A new run ticket (runId) with the server time.
 * action = "checkpoint" — a SectionCheckpoint was reached. index 0 = run restart after defeat
 *                         (the timer keeps going, checkpoints start over).
 * action = "finish"     — the level timer stopped at the finish. The server stores THIS time;
 *                         the later submit cannot change it.
 * action = "submit"     — after the finish (when the player has entered a name). Uses the stored
 *                         finish time, computes the score itself and writes it to the leaderboard.
 *
 * With every event the client sends two numbers:
 *   time  — the level timer at the moment of the event (stops on pause, dice roll, prompts);
 *   clock — real seconds since the timer started, by the client's system clock, at the moment
 *           the request is SENT (so queueing and slow sign-in do not break honest runs).
 * Checks:
 *   - order: checkpoints only forward, finish once, the ticket is used once;
 *   - every segment (by the timer) is no faster than its minimum (LEVELS[...].segments);
 *   - the clocks agree: clock must match the server's own time since start (± SYNC_SLACK_S),
 *     and the timer cannot run ahead of the clock;
 *   - clock − time at the finish = all time off the timer (pauses, dice, prompts). It is saved
 *     on the entry (metadata.p) and shown in the admin tool. A cheater can lower the time only by
 *     moving it into this "off-timer" time, and even then not faster than the segment minimums.
 *
 * Run state is kept in protected Cloud Save data: players can read it but not write it.
 */
const { DataApi } = require("@unity-services/cloud-save-1.4");
const { LeaderboardsApi } = require("@unity-services/leaderboards-1.1");

// ---------------------------------------------------------------------------
// Per-level rules. Key = leaderboard ID (LeaderboardConfig: "<idPrefix>_<scene>").
//   parTime, styleWeight, speedWeight — same as ScoreRules on LevelFinish (defaults 120 / 6000 / 5000)
//   maxRank      — StyleMeter.MaxRank (6 = SSS)
//   maxEggPoints — sum of GoldenEgg.Points on the level
//   minTime      — fastest realistic full run, seconds
//   segments     — minimum seconds per segment: [start→cp1, cp1→cp2, ..., cpN→finish].
//                  Length = number of checkpoints (without the start one) + 1.
//                  Dev console command `splits` prints a ready line from your run.
//                  null = segments are not checked (order and the clocks still are).
// Levels not listed here are rejected.
// ---------------------------------------------------------------------------
const DEFAULT_RULES = { parTime: 120, styleWeight: 6000, speedWeight: 5000, maxRank: 6, maxEggPoints: 0 };

// Boards = scenes in Build Settings that are not in LeaderboardConfig._excludedScenes.
// ScoreRules on "Level Finish.prefab" are the defaults; eggs: "Golden Egg.prefab" = 500 points each.
// TODO before release: measure minTime and segments with `splits` (dev console) and replace the placeholders.
const LEVELS = {
  // 8 checkpoints, 4 golden eggs × 500
  SpeedRunBoard_Tutorial:       { ...DEFAULT_RULES, maxEggPoints: 2000, minTime: 20, segments: null },
  // 2 checkpoints, no eggs
  SpeedRunBoard_Level_SAMPLE:   { ...DEFAULT_RULES, minTime: 20, segments: null },
  // 3 checkpoints, no eggs
  SpeedRunBoard_RollbackSample: { ...DEFAULT_RULES, minTime: 20, segments: null },
};

// ---------------------------------------------------------------------------
// Game version. Only builds with Application.version >= MIN_VERSION may set records.
// On each release: raise MIN_VERSION to the new version and redeploy the script.
// Version format: numbers separated by dots, optionally followed by one letter:
// "0.1", "0.1a", "1.2.3b". The letter is an extra step: 0.1 < 0.1a < 0.1b < 0.2.
// Anything else is rejected. The comparison is case-insensitive ("0.1A" == "0.1a").
// ---------------------------------------------------------------------------
const MIN_VERSION = "0.1a"; // must match Project Settings > Player > Version of the current build
const BLOCKED_VERSIONS = []; // separate versions to block, e.g. ["1.0.3"] if a broken build got out

const RUN_KEY = "leaderboard_run";
const RUN_MAX_AGE_S = 2 * 60 * 60; // a run older than 2 hours is invalid
const SYNC_SLACK_S = 3;            // network jitter allowed between client and server clocks
const MAX_START_LEAD_S = 60;       // the start request may be sent at most this late after the timer starts
const MAX_TIME_S = 6 * 60 * 60;
const EPS = 0.001;
const NO_SEGMENTS_FINISH = 1e9;      // finish "index" when a level has no segments (JSON-safe, unlike Infinity)

const RANK_LETTERS = ["D", "C", "B", "A", "S", "SS", "SSS"];

// ============================================================================ entry point

module.exports = async ({ params, context, logger }) => {
  const { projectId, playerId } = context;
  const cloudSave = new DataApi({ accessToken: context.serviceToken });

  const levelId = String(params.levelId || "");
  const rules = LEVELS[levelId];
  if (!rules) throw new Error("Unknown leaderboard");

  const version = String(params.version || "");
  if (!isAllowedVersion(version)) {
    logger.info(`Rejected: version '${version}' < ${MIN_VERSION}`, { playerId });
    throw new Error("OUTDATED_VERSION: update the game to submit records");
  }

  const now = Date.now();

  if (params.action === "start") {
    // The start request can arrive late (first sign-in takes a few seconds): the client says how
    // long ago the timer started, and the run is dated back. This only makes the later checks stricter.
    const lead = clamp(num(params.clock), 0, MAX_START_LEAD_S);
    const run = newRun(randomId(), levelId, version, now - Math.round(lead * 1000));
    await cloudSave.setProtectedItem(projectId, playerId, { key: RUN_KEY, value: run });
    return { runId: run.runId };
  }

  // Reload the protected state after a concurrent write.
  for (let attempt = 0; attempt < 4; attempt++) {
    const res = await cloudSave.getProtectedItems(projectId, playerId, [RUN_KEY]);
    const item = res.data.results && res.data.results[0];
    const run = item && item.value;
    const isSubmit = params.action === "submit";
    const sameRun = run && run.runId === params.runId && run.levelId === levelId && run.version === version;
    if (isSubmit && sameRun && run.used && run.submission && !run.rejected) {
      return { score: run.submission.score, time: run.submission.time };
    }

    const save = (value) => cloudSave.setProtectedItem(projectId, playerId, {
      key: RUN_KEY, value, writeLock: item.writeLock,
    });

    let next;
    try {
      checkTicket(run, params.runId, levelId, version, now);
      switch (params.action) {
        case "checkpoint":
          next = applyEvent(run, rules, int(params.index), num(params.time), num(params.clock), now, false);
          break;
        case "finish":
          next = applyEvent(run, rules, null, num(params.time), num(params.clock), now, true);
          break;
        case "submit":
          next = run.submission ? run : { ...run, submission: scoreRun(run, rules, params) };
          break;
        default:
          throw new RunError("Unknown action");
      }
    } catch (e) {
      if (e instanceof RunError && sameRun && !run.used && !run.submission && e.burn) {
        try {
          await save({ ...run, used: true, rejected: e.message });
        } catch (saveError) {
          if (isWriteConflict(saveError)) continue;
          throw saveError;
        }
        logger.warning("Run rejected on " + levelId + ": " + e.message, { playerId });
      }
      throw e;
    }

    try {
      if (next !== run) {
        await save(next);
        if (isSubmit) continue; // Read back the new write lock before publishing.
      }
      if (!isSubmit) return { ok: true };
    } catch (e) {
      if (isWriteConflict(e)) continue;
      throw e;
    }

    const result = run.submission;
    const leaderboards = new LeaderboardsApi({ accessToken: context.serviceToken });
    // Retries send the same score and metadata to the same Keep Best entry.
    await leaderboards.addLeaderboardPlayerScore(projectId, levelId, playerId, {
      score: result.score,
      metadata: { t: result.time, s: result.letter, p: round2(result.offTimer), v: version },
    });
    try {
      await save({ ...run, used: true });
      return { score: result.score, time: result.time };
    } catch (e) {
      if (!isWriteConflict(e)) throw e;
    }
  }
  throw new Error("Run changed concurrently. Please retry.");
};

function isWriteConflict(error) {
  const status = error.response?.status ?? error.status;
  return status === 409 || status === 412;
}

module.exports.params = {
  action:      { type: "String", required: true },
  levelId:     { type: "String", required: true },
  version:     { type: "String", required: true },
  runId:       { type: "String", required: false },
  index:       { type: "Numeric", required: false },
  time:        { type: "Numeric", required: false },
  clock:       { type: "Numeric", required: false },
  averageRank: { type: "Numeric", required: false },
  eggPoints:   { type: "Numeric", required: false },
};

// ============================================================================ run logic (pure)

class RunError extends Error {
  constructor(message, burn = true) { super(message); this.burn = burn; }
}

function newRun(runId, levelId, version, now) {
  return {
    runId, levelId, version, startedAt: now, used: false,
    last: { i: 0, t: 0, c: 0 }, // last reached point (timer t, clock c); i 0 = start of the current pass
    passes: 1,
    splits: [],                 // [{ i, t }] of the current pass, for debugging/admin
    finish: null,               // { t, c }
  };
}

function checkTicket(run, runId, levelId, version, now) {
  if (!run || run.runId !== runId || run.levelId !== levelId || run.version !== version) {
    throw new RunError("Run is not registered", false);
  }
  if (run.used) throw new RunError(run.rejected ? `Run was rejected: ${run.rejected}` : "Run already submitted", false);
  if ((now - run.startedAt) / 1000 > RUN_MAX_AGE_S) throw new RunError("Run expired");
}

/**
 * A checkpoint (index) or the finish (isFinish). Returns the new run state or throws RunError.
 * t — level timer at the event, c — client clock at sending, now — server time in ms.
 */
function applyEvent(run, rules, index, t, c, now, isFinish) {
  const segs = Array.isArray(rules.segments) ? rules.segments : null;
  const finishIndex = segs ? segs.length : NO_SEGMENTS_FINISH;
  const i = isFinish ? finishIndex : index;
  const last = run.last;

  // A repeat of the last request (the client retried after a timeout, but the first one got through):
  // confirm it without changes instead of treating it as a cheat.
  if (Math.abs(last.t - t) < EPS && (isFinish ? !!run.finish : !run.finish && last.i === i)) return run;
  if (run.finish) throw new RunError("Run already finished", false);

  if (!(t >= 0 && t <= MAX_TIME_S && c >= 0 && c <= MAX_TIME_S)) throw new RunError("Bad time");
  if (t < last.t - EPS || c < last.c - EPS) throw new RunError("Time went backwards");
  if (t > c + EPS) throw new RunError("Timer is ahead of the real time");

  // The clocks: the client's real time since start must match the server's.
  const realS = (now - run.startedAt) / 1000;
  if (Math.abs(c - realS) > SYNC_SLACK_S) {
    throw new RunError(`Time does not match the server (client ${round2(c)}s, server ${round2(realS)}s)`);
  }

  if (!isFinish && index === 0) {
    // Run restart after defeat: the timer keeps going, checkpoints start over.
    return { ...run, last: { i: 0, t, c }, passes: run.passes + 1, splits: [] };
  }

  if (!isFinish) {
    if (!Number.isInteger(i) || i < 1) throw new RunError("Bad checkpoint");
    if (segs && i >= finishIndex) throw new RunError("Unknown checkpoint");
    if (i <= last.i) throw new RunError("Checkpoint out of order");
  }

  if (segs) {
    // Skipped checkpoints are allowed, then the minimums of all skipped segments add up.
    let min = 0;
    for (let k = last.i; k < i; k++) min += Number(segs[k]) || 0;
    if (t - last.t < min - EPS) {
      throw new RunError(`Segment too fast (${round2(t - last.t)}s < ${min}s, ${last.i}→${isFinish ? "finish" : i})`);
    }
  }

  if (isFinish) {
    if (t < rules.minTime) throw new RunError(`Time is not possible (${round2(t)}s < ${rules.minTime}s)`);
    return { ...run, last: { i, t, c }, finish: { t, c } };
  }
  return { ...run, last: { i, t, c }, splits: [...run.splits, { i, t }] };
}

/** The score from the stored finish. The client's time is not used. */
function scoreRun(run, rules, params) {
  if (!run.finish) throw new RunError("Run has no finish", false);
  const time = run.finish.t;
  const avgRank = clamp(num(params.averageRank), 0, rules.maxRank);
  const eggPoints = Math.round(clamp(num(params.eggPoints), 0, rules.maxEggPoints));

  // Same formula as LevelScoring.Compute.
  const styleFactor = rules.maxRank > 0 ? clamp(avgRank / rules.maxRank, 0, 1) : 0;
  const speedFactor = clamp(1 - Math.max(0, time) / (2 * Math.max(1, rules.parTime)), 0, 1);
  const score = Math.round(rules.styleWeight * styleFactor + rules.speedWeight * speedFactor) + eggPoints;
  const letter = RANK_LETTERS[clamp(Math.round(avgRank), 0, RANK_LETTERS.length - 1)];
  return { score, time, letter, offTimer: Math.max(0, run.finish.c - run.finish.t) };
}

// ============================================================================ helpers

function parseVersion(v) {
  const m = /^(\d+(?:\.\d+){0,3})([a-z]?)$/i.exec(String(v).trim());
  if (!m) return null;
  const parts = m[1].split(".").map(Number);
  while (parts.length < 4) parts.push(0); // "0.1" == "0.1.0.0", so the letter lands in the same slot
  parts.push(m[2] ? m[2].toLowerCase().charCodeAt(0) - 96 : 0); // a=1, b=2, ..., none=0
  return parts;
}

function compareVersions(a, b) {
  for (let i = 0; i < Math.max(a.length, b.length); i++) {
    const d = (a[i] || 0) - (b[i] || 0);
    if (d !== 0) return d;
  }
  return 0;
}

function isAllowedVersion(v) {
  const parsed = parseVersion(v);
  if (!parsed) return false;
  if (BLOCKED_VERSIONS.some((b) => compareVersions(parsed, parseVersion(b) || []) === 0)) return false;
  return compareVersions(parsed, parseVersion(MIN_VERSION)) >= 0;
}

function num(v) {
  const n = Number(v);
  return Number.isFinite(n) ? n : NaN;
}

function int(v) {
  const n = Number(v);
  return Number.isInteger(n) ? n : NaN;
}

function clamp(v, lo, hi) {
  return Number.isFinite(v) ? Math.min(hi, Math.max(lo, v)) : lo;
}

function round2(v) {
  return Math.round(v * 100) / 100;
}

function randomId() {
  // This ID distinguishes runs. Authorization comes from the authenticated playerId.
  const nonce = Math.random().toString(36).slice(2);
  return Date.now().toString(36) + "-" + nonce;
}

// For local tests (CloudCode/test.js); Cloud Code ignores it.
module.exports._test = { LEVELS, DEFAULT_RULES, newRun, checkTicket, applyEvent, scoreRun, isAllowedVersion, RunError, SYNC_SLACK_S };
