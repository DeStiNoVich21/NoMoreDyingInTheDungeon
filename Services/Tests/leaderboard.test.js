// Local tests for the Cloud Code script: node Services/Tests/leaderboard.test.js
// The tests use their own board (SpeedRunBoard_Test), so changing the real LEVELS does not break them.
// The UGS SDKs are replaced with in-memory mocks; nothing goes to the network.
const assert = require("node:assert/strict");
const Module = require("node:module");
const path = require("node:path");

// ------------------------------------------------------------ mocks of @unity-services/*
const store = new Map();      // Cloud Save: key -> { value, writeLock }
const written = [];           // Leaderboards: what got written
let lockSeq = 0;
let failWrite = false;
class DataApi {
  async setProtectedItem(_p, playerId, { key, value, writeLock }) {
    const k = playerId + "/" + key;
    const cur = store.get(k);
    if (writeLock !== undefined && cur && cur.writeLock !== writeLock) throw Object.assign(new Error("409 conflict"), { response: { status: 409 } });
    store.set(k, { value: JSON.parse(JSON.stringify(value)), writeLock: String(++lockSeq) });
  }
  async getProtectedItems(_p, playerId, keys) {
    const cur = store.get(playerId + "/" + keys[0]);
    return { data: { results: cur ? [{ key: keys[0], value: JSON.parse(JSON.stringify(cur.value)), writeLock: cur.writeLock }] : [] } };
  }
}
class LeaderboardsApi {
  async addLeaderboardPlayerScore(_p, board, playerId, body) {
    if (failWrite) {
      failWrite = false;
      throw new Error("Leaderboard unavailable");
    }
    written.push({ board, playerId, ...body });
  }
}
const origLoad = Module._load;
Module._load = function (request, ...rest) {
  if (request === "@unity-services/cloud-save-1.4") return { DataApi };
  if (request === "@unity-services/leaderboards-1.1") return { LeaderboardsApi };
  return origLoad.call(this, request, ...rest);
};

const script = require(path.join(__dirname, "..", "CloudCode", "Leaderboard.js"));
const { applyEvent, newRun, RunError, LEVELS, DEFAULT_RULES } = script._test;
LEVELS.SpeedRunBoard_Test = { ...DEFAULT_RULES, minTime: 20, segments: null };

// ------------------------------------------------------------ helpers
let clock = 1_000_000;
const realNow = Date.now;
Date.now = () => clock;
const wait = (s) => { clock += s * 1000; };

const BOARD = "SpeedRunBoard_Test";
const VERSION = "0.1a";
const logger = { info() {}, warning() {}, error() {} };

async function call(playerId, action, extra = {}) {
  return script({
    params: { action, levelId: BOARD, version: VERSION, ...extra },
    context: { projectId: "p", playerId, serviceToken: "svc" },
    logger,
  });
}

async function expectReject(promise, re) {
  await assert.rejects(promise, (e) => { assert.match(e.message, re); return true; });
}

let passed = 0;
async function test(name, fn) {
  store.clear(); written.length = 0; failWrite = false;
  try { await fn(); passed++; console.log("  ok  ", name); }
  catch (e) { console.log("  FAIL", name, "\n      ", e.message); process.exitCode = 1; }
}

// Rules for tests: 3 checkpoints, segments 5/5/5/5 seconds, minTime 20.
const RULES = { parTime: 120, styleWeight: 6000, speedWeight: 5000, maxRank: 6, maxEggPoints: 0, minTime: 20,
  segments: [5, 5, 5, 5] };

// A run of events; returns the final state or throws.
// t = timer at the event, at = when the client sent it (its clock, c, defaults to at),
// the server receives it 0.2 s later (network).
function play(events, rules = RULES) {
  let run = newRun("r", BOARD, VERSION, 0);
  for (const e of events) {
    const c = e.c ?? e.at;
    run = applyEvent(run, rules, e.i ?? null, e.t, c, (e.at + 0.2) * 1000, !!e.finish);
  }
  return run;
}
const throwsRun = (fn, re) => assert.throws(fn, (e) => e instanceof RunError && re.test(e.message));

(async () => {
  console.log("run logic:");

  await test("honest run without pauses", () => {
    const r = play([{ i: 1, t: 10, at: 10.2 }, { i: 2, t: 20, at: 20.3 }, { i: 3, t: 30, at: 30.1 }, { finish: 1, t: 40, at: 40.2 }]);
    assert.equal(r.finish.t, 40);
  });

  await test("honest run with a 60 s pause: timer stops, clock goes on", () => {
    const r = play([{ i: 1, t: 10, at: 10 }, { i: 2, t: 20, at: 80 }, { i: 3, t: 30, at: 90 }, { finish: 1, t: 40, at: 100 }]);
    assert.ok(Math.abs(r.finish.c - r.finish.t - 60) < 0.01); // off-timer time is visible
  });

  await test("network lag up to the margin is fine, the request was queued (sent late)", () => {
    // The checkpoint happened at timer 10, but the request went out 8 s later (slow sign-in queue).
    play([{ i: 1, t: 10, c: 18, at: 20.3 }, { finish: 1, t: 40, c: 48, at: 50 }]);
  });

  await test("restart after defeat: checkpoints start over, the timer keeps going", () => {
    const r = play([{ i: 1, t: 10, at: 10 }, { i: 2, t: 20, at: 20 }, { i: 0, t: 25, at: 25 },
      { i: 1, t: 35, at: 35 }, { i: 2, t: 45, at: 45 }, { i: 3, t: 55, at: 55 }, { finish: 1, t: 65, at: 65 }]);
    assert.equal(r.passes, 2);
    assert.equal(r.finish.t, 65);
  });

  await test("skipping a checkpoint is allowed, the minimums add up", () => {
    play([{ i: 1, t: 10, at: 10 }, { i: 3, t: 20, at: 20 }, { finish: 1, t: 30, at: 30 }]);
    throwsRun(() => play([{ i: 1, t: 10, at: 10 }, { i: 3, t: 18, at: 18 }]), /too fast/);
  });

  await test("repeat of the same request (client retry) is not a violation", () => {
    const r = play([{ i: 1, t: 10, at: 10 }, { i: 1, t: 10, at: 11 }, { finish: 1, t: 40, at: 40 }, { finish: 1, t: 40, at: 41 }]);
    assert.equal(r.finish.t, 40);
  });

  console.log("cheats:");

  await test("client clock lies (says less real time passed than the server saw)", () => {
    throwsRun(() => play([{ i: 1, t: 10, c: 10, at: 15 }]), /does not match/);
  });

  await test("timer ahead of the real time", () => {
    throwsRun(() => play([{ i: 1, t: 12, c: 10, at: 10 }]), /ahead/);
  });

  await test("lowered time: allowed only within segment minimums, and the difference shows as off-timer", () => {
    // Played 60 s honestly by the clock, claims timer 40: passes the segment minimums (5 each)…
    const r = play([{ i: 1, t: 10, at: 15 }, { i: 2, t: 20, at: 30 }, { i: 3, t: 30, at: 45 }, { finish: 1, t: 40, at: 60 }]);
    assert.ok(r.finish.c - r.finish.t > 19); // …but 20 s of "pause" is in the entry for review
    // …and claiming faster than the minimums fails regardless of the clock:
    throwsRun(() => play([{ i: 1, t: 2, at: 10 }]), /too fast/);
  });

  await test("teleport to the finish (skipped the level)", () => {
    throwsRun(() => play([{ finish: 1, t: 3, at: 3 }]), /too fast/);
  });

  await test("checkpoints in the wrong order / backwards / unknown", () => {
    throwsRun(() => play([{ i: 2, t: 10, at: 10 }, { i: 1, t: 15, at: 15 }]), /out of order/);
    throwsRun(() => play([{ i: 1, t: 10, at: 10 }, { i: 2, t: 9, at: 20 }]), /backwards/);
    throwsRun(() => play([{ i: 9, t: 50, at: 50 }]), /Unknown checkpoint/);
  });

  await test("finish faster than minTime", () => {
    throwsRun(() => play([{ finish: 1, t: 10, at: 10 }], { ...RULES, segments: null }), /not possible/);
  });

  await test("second finish with a different time", () => {
    throwsRun(() => play([{ i: 1, t: 10, at: 10 }, { finish: 1, t: 40, at: 40 }, { finish: 1, t: 30, at: 41 }]), /already finished/);
  });

  console.log("whole script (mocked UGS):");

  // The full flow uses the test board: segments null, minTime 20.
  await test("start → checkpoints → finish → submit writes the server time, not the client's", async () => {
    const { runId } = await call("A", "start");
    wait(10); await call("A", "checkpoint", { runId, index: 1, time: 10, clock: 10 });
    wait(15); await call("A", "finish", { runId, time: 25, clock: 25 });
    wait(30); // the player types a name
    const r = await call("A", "submit", { runId, time: 1, averageRank: 6, eggPoints: 0 });
    assert.equal(r.time, 25);
    assert.equal(written.length, 1);
    assert.equal(written[0].metadata.t, 25);
    assert.equal(written[0].metadata.p, 0);
  });

  await test("slow first sign-in: the start request arrives 6 s late, the run is dated back", async () => {
    wait(6); // the timer started 6 s ago, the request only now reaches the server
    const { runId } = await call("A", "start", { clock: 6 });
    wait(19); await call("A", "finish", { runId, time: 25, clock: 25 });
  });

  await test("Failed leaderboard write can be retried with the original score", async () => {
    const { runId } = await call("A", "start");
    wait(25); await call("A", "finish", { runId, time: 25, clock: 25 });
    failWrite = true;
    await expectReject(call("A", "submit", { runId, averageRank: 3 }), /Leaderboard unavailable/);
    assert.equal(written.length, 0);
    const result = await call("A", "submit", { runId, averageRank: 6 });
    assert.equal(result.score, 7479);
    assert.equal(written.length, 1);
  });

  await test("Concurrent checkpoint retries both succeed", async () => {
    const { runId } = await call("A", "start");
    wait(5);
    const event = { runId, index: 1, time: 5, clock: 5 };
    const results = await Promise.all([call("A", "checkpoint", event), call("A", "checkpoint", event)]);
    assert.deepEqual(results, [{ ok: true }, { ok: true }]);
    assert.equal(store.get("A/leaderboard_run").value.splits.length, 1);
  });

  await test("one ticket = one entry", async () => {
    const { runId } = await call("A", "start");
    wait(25); await call("A", "finish", { runId, time: 25, clock: 25 });
    const result = await call("A", "submit", { runId, averageRank: 3 });
    assert.deepEqual(await call("A", "submit", { runId, averageRank: 6 }), result);
    assert.equal(written.length, 1);
  });

  await test("submit without a finish is rejected", async () => {
    const { runId } = await call("A", "start");
    await expectReject(call("A", "submit", { runId, averageRank: 6 }), /no finish/);
  });

  await test("a rejected run is closed: it cannot be finished afterwards", async () => {
    const { runId } = await call("A", "start");
    wait(60);
    await expectReject(call("A", "checkpoint", { runId, index: 1, time: 10, clock: 10 }), /does not match/);
    await expectReject(call("A", "finish", { runId, time: 60, clock: 60 }), /rejected/);
  });

  await test("someone else's / old runId does not work", async () => {
    const { runId } = await call("A", "start");
    await call("A", "start"); // the new start replaced the run
    wait(25);
    await expectReject(call("A", "finish", { runId, time: 25, clock: 25 }), /not registered/);
  });

  await test("old version is rejected right at start", async () => {
    await expectReject(script({ params: { action: "start", levelId: BOARD, version: "0.1" },
      context: { projectId: "p", playerId: "A", serviceToken: "s" }, logger }), /OUTDATED_VERSION/);
  });

  Date.now = realNow;
  console.log(`\n${passed} passed${process.exitCode ? ", there are failures" : ""}`);
})();
