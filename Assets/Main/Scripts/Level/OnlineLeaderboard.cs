using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Dev;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using UnityEngine;
using Debug = UnityEngine.Debug;
using ServiceEntry = Unity.Services.Leaderboards.Models.LeaderboardEntry;

namespace Game.Level
{
    /// <summary>
    /// Online leaderboards (Unity Gaming Services).
    /// Reading goes to Leaderboards directly. Writing goes ONLY through the Cloud Code script "Leaderboard"
    /// (Services/CloudCode/Leaderboard.js): players are denied direct writes by the access policy.
    /// The client reports the run as it happens (start, checkpoints, finish), the server checks it against its
    /// own clock and computes the score itself. The client never sends a score.
    /// </summary>
    public static class OnlineLeaderboard
    {
        private const int TimeoutMs = 15000;
        private const string CloudScript = "Leaderboard";
        private const string OutdatedVersionTag = "OUTDATED_VERSION";

        [Serializable]
        private sealed class Meta
        {
            public float t;
            public string s;
        }

        [Serializable]
        private sealed class StartResponse
        {
            public string runId;
        }

        [Serializable]
        private sealed class OkResponse
        {
            public bool ok;
        }

        [Serializable]
        private sealed class SubmitResponse
        {
            public int score;
            public float time;
        }

        // The current run: everything the server needs to check it, sent strictly in order.
        private sealed class Run
        {
            public string Board;
            public Stopwatch Clock;     // real time since the timer started; keeps going when the window is minimized
            public Task<string> Ticket; // runId, or null (the reason is in Error)
            public Task Chain;          // the last queued event; the next one waits for it
            public string Error;        // the first failure: such a run cannot be submitted
            public bool Finished;
        }

        private static Task _ready;
        private static Run _run;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _ready = null;
            _run = null;
        }

        // ------------------------------------------------------------------ run reporting (LevelTimer)

        /// <summary>Sign in ahead of time (during the countdown), so the run start is not delayed.</summary>
        public static void Prewarm() => Ensure().ContinueWith(t => _ = t.Exception, TaskScheduler.Default);

        /// <summary>
        /// Call in the same frame the level timer starts. The server starts its own clock;
        /// a result without a registered run is not accepted.
        /// </summary>
        public static void BeginRun(string id)
        {
            DevCheats.ResetRun();
            if (string.IsNullOrEmpty(id))
            {
                _run = null;
                return;
            }

            var run = new Run { Board = id, Clock = Stopwatch.StartNew() };
            run.Ticket = RequestTicket(run);
            run.Chain = run.Ticket;
            _run = run;
        }

        /// <summary>A SectionCheckpoint was reached. Index 0 = run restart after defeat (the timer keeps going).</summary>
        public static void ReportCheckpoint(int index, float timer) => Enqueue("checkpoint", index, timer);

        /// <summary>The level timer stopped at the finish. This is the time that goes to the leaderboard.</summary>
        public static void ReportFinish(float timer)
        {
            Run run = _run;
            if (run == null || run.Finished) return;
            run.Finished = true;
            Enqueue("finish", null, timer);
        }

        private static void Enqueue(string action, int? index, float timer)
        {
            Run run = _run;
            if (run == null) return;
            run.Chain = SendEvent(run, run.Chain, action, index, timer);
        }

        // Does not throw: on error it writes the reason to run.Error and returns null.
        private static async Task<string> RequestTicket(Run run)
        {
            try
            {
                await WithTimeout(Ensure());
                for (int attempt = 0;; attempt++)
                {
                    double clockAtSend = run.Clock.Elapsed.TotalSeconds;
                    var response = await WithTimeout(CloudCodeService.Instance.CallEndpointAsync<StartResponse>(CloudScript,
                        new Dictionary<string, object>
                        {
                            { "action", "start" },
                            { "levelId", run.Board },
                            { "version", Application.version },
                            // how long ago the timer started (slow first sign-in): the server dates the run back
                            { "clock", Math.Round((decimal)clockAtSend, 4) },
                        }));
                    double requestSeconds = run.Clock.Elapsed.TotalSeconds - clockAtSend;
                    // The server dates the run back using the clock sampled before sending.
                    // Re-register a slow start with a fresh sample before releasing queued events.
                    if (_run == run && attempt < 2 && requestSeconds > 2.0 && run.Clock.Elapsed.TotalSeconds < 45.0
                        && !string.IsNullOrEmpty(response?.runId))
                        continue;

                    if (string.IsNullOrEmpty(response?.runId)) run.Error ??= "Run was not registered on the server";
                    return response?.runId;
                }
            }
            catch (Exception e)
            {
                run.Error ??= Report("Begin run", run.Board, e);
                return null;
            }
        }

        // Does not throw: on error it writes the reason to run.Error.
        private static async Task SendEvent(Run run, Task previous, string action, int? index, float timer)
        {
            try { await previous; }
            catch { /* the reason is already in run.Error */ }

            if (run.Error != null) return;
            string runId = await run.Ticket;
            if (runId == null) return;

            for (int attempt = 0;; attempt++)
            {
                var args = new Dictionary<string, object>
                {
                    { "action", action },
                    { "levelId", run.Board },
                    { "version", Application.version },
                    { "runId", runId },
                    { "time", timer },
                    // real time since the start at the moment of SENDING: the server compares it with its own clock
                    { "clock", Math.Round((decimal)run.Clock.Elapsed.TotalSeconds, 4) },
                };
                if (index.HasValue) args["index"] = index.Value;

                try
                {
                    await WithTimeout(CloudCodeService.Instance.CallEndpointAsync<OkResponse>(CloudScript, args));
                    return;
                }
                catch (TimeoutException) when (attempt < 2)
                {
                    // No answer: repeat. If the first request got through anyway, the server recognizes
                    // the repeat and does not count it as a violation.
                    await Task.Delay(1000 * (attempt + 1));
                }
                catch (Exception e)
                {
                    run.Error ??= Report(action == "finish" ? "Finish" : $"Checkpoint {index}", run.Board, e);
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ submit (finish screen)

        /// <summary>
        /// Submits the finished run. Time is not sent: the server takes the finish time it recorded itself
        /// and computes the score from it, the average style rank and the egg points.
        /// </summary>
        public static async void Upload(string id, string name, LevelResult result, Action<bool, string> done)
        {
            try
            {
                if (DevCheats.RunTainted)
                {
                    done?.Invoke(false, $"Dev cheats were used in this run ({DevCheats.Reason}) - not submitted");
                    return;
                }

                Run run = _run;
                if (run == null || run.Board != id)
                {
                    done?.Invoke(false, "Run was not registered on the server");
                    return;
                }

                await run.Chain; // all checkpoints and the finish have reached the server
                if (run.Error != null)
                {
                    done?.Invoke(false, run.Error);
                    return;
                }

                if (!run.Finished)
                {
                    done?.Invoke(false, "Run did not finish");
                    return;
                }

                string runId = await run.Ticket;
                await WithTimeout(Ensure());
                try
                {
                    await WithTimeout(SyncName(name));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Leaderboard name update failed: {e.Message}");
                }

                var args = new Dictionary<string, object>
                {
                    { "action", "submit" },
                    { "levelId", id },
                    { "version", Application.version },
                    { "runId", runId },
                    { "averageRank", result.AverageRank },
                    { "eggPoints", result.EggPoints },
                };
                for (int attempt = 0;; attempt++)
                {
                    try
                    {
                        await WithTimeout(CloudCodeService.Instance.CallEndpointAsync<SubmitResponse>(CloudScript, args));
                        break;
                    }
                    catch (TimeoutException) when (attempt < 2)
                    {
                        await Task.Delay(1000 * (attempt + 1));
                    }
                }

                if (_run == run) _run = null; // one run = one entry; after a network error the player can retry
                done?.Invoke(true, null);
            }
            catch (Exception e)
            {
                done?.Invoke(false, Report("Upload", id, e));
            }
        }

        public static void Fetch(string id, int take, Action<List<LeaderboardEntry>, string> done) => FetchPage(id, 0, take, done);

        public static async void FetchPage(string id, int offset, int take, Action<List<LeaderboardEntry>, string> done,
            CancellationToken cancellation = default)
        {
            try
            {
                await WithTimeout(Ensure(), cancellation);
                var options = new GetScoresOptions { Offset = offset, Limit = take, IncludeMetadata = true };
                var page = await WithTimeout(LeaderboardsService.Instance.GetScoresAsync(id, options), cancellation);
                var list = new List<LeaderboardEntry>(page.Results?.Count ?? 0);
                if (page.Results != null)
                    foreach (ServiceEntry entry in page.Results) list.Add(Convert(entry));
                done?.Invoke(list, null);
            }
            catch (Exception e)
            {
                if (!cancellation.IsCancellationRequested) done?.Invoke(null, Report("Fetch", id, e));
            }
        }

        public static async void FetchMine(string id, Action<LeaderboardEntry?, string> done, CancellationToken cancellation = default)
        {
            try
            {
                await WithTimeout(Ensure(), cancellation);
                var options = new GetPlayerScoreOptions { IncludeMetadata = true };
                ServiceEntry entry = await WithTimeout(LeaderboardsService.Instance.GetPlayerScoreAsync(id, options), cancellation);
                done?.Invoke(Convert(entry), null);
            }
            catch (LeaderboardsException e) when (e.Reason == LeaderboardsExceptionReason.EntryNotFound)
            {
                if (!cancellation.IsCancellationRequested) done?.Invoke(null, null);
            }
            catch (Exception e)
            {
                if (!cancellation.IsCancellationRequested) done?.Invoke(null, Report("Fetch", id, e));
            }
        }

        private static Task Ensure()
        {
            if (_ready == null || _ready.IsFaulted || _ready.IsCanceled) _ready = SignIn();
            return _ready;
        }

        private static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private static async Task SyncName(string name)
        {
            string wanted = ToServiceName(name);
            if (string.IsNullOrEmpty(wanted)) return;
            if (StripSuffix(AuthenticationService.Instance.PlayerName) == wanted) return;
            await AuthenticationService.Instance.UpdatePlayerNameAsync(wanted);
        }

        private static string ToServiceName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var builder = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
                builder.Append(char.IsWhiteSpace(c) || c == '#' ? '_' : c);
            return builder.ToString();
        }

        private static string StripSuffix(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            int hash = name.LastIndexOf('#');
            return hash > 0 ? name.Substring(0, hash) : name;
        }

        private static string DisplayName(string name)
        {
            string stripped = StripSuffix(name);
            return string.IsNullOrEmpty(stripped) ? "???" : stripped.Replace('_', ' ');
        }

        private static LeaderboardEntry Convert(ServiceEntry entry)
        {
            float time = 0f;
            string style = "-";
            if (!string.IsNullOrEmpty(entry.Metadata))
            {
                try
                {
                    Meta meta = JsonUtility.FromJson<Meta>(entry.Metadata);
                    if (meta != null)
                    {
                        time = meta.t;
                        if (!string.IsNullOrWhiteSpace(meta.s)) style = meta.s;
                    }
                }
                catch (ArgumentException)
                {
                }
            }

            bool mine = AuthenticationService.Instance.IsSignedIn && entry.PlayerId == AuthenticationService.Instance.PlayerId;
            return new LeaderboardEntry(entry.Rank + 1, DisplayName(entry.PlayerName), (int)Math.Round(entry.Score), time, style, mine);
        }

        private static async Task WithTimeout(Task task, CancellationToken cancellation = default)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(TimeoutMs, cancellation));
            cancellation.ThrowIfCancellationRequested();
            if (finished != task) throw new TimeoutException();
            await task;
        }

        private static async Task<T> WithTimeout<T>(Task<T> task, CancellationToken cancellation = default)
        {
            await WithTimeout((Task)task, cancellation);
            return await task;
        }

        private static string Report(string action, string id, Exception e)
        {
            string message = Describe(e);
            Debug.LogWarning($"OnlineLeaderboard: {action} '{id}' failed — {message}\n{e}");
            return message;
        }

        private static string Describe(Exception e)
        {
            switch (e)
            {
                case TimeoutException:
                    return "Server did not answer";
                case ServicesInitializationException:
                    return "Unity Services not set up (link the project in Project Settings > Services)";
                case LeaderboardsException lb when lb.Reason == LeaderboardsExceptionReason.LeaderboardNotFound:
                    return "Leaderboard ID not found in Unity Cloud";
                case LeaderboardsException lb:
                    return $"{lb.Reason}: {lb.Message}";
                case AuthenticationException auth:
                    return $"Sign-in failed: {auth.Message}";
                case CloudCodeException cloud when cloud.Message.Contains(OutdatedVersionTag):
                    return "Your game version is outdated. Update the game to submit records";
                case CloudCodeException cloud:
                    return $"Server rejected the result: {cloud.Message}";
                case RequestFailedException request:
                    return request.Message;
                default:
                    return e.Message;
            }
        }
    }
}
