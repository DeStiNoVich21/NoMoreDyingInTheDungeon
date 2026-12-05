using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using UnityEngine;
using ServiceEntry = Unity.Services.Leaderboards.Models.LeaderboardEntry;

namespace Game.Level
{
    public static class OnlineLeaderboard
    {
        private const int TimeoutMs = 15000;

        [Serializable]
        private sealed class Meta
        {
            public float t;
            public string s;
        }

        private static Task _ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _ready = null;

        public static async void Upload(string id, string name, int score, float time, string style, Action<bool, string> done)
        {
            try
            {
                await WithTimeout(Ensure());
                await WithTimeout(SyncName(name));
                var options = new AddPlayerScoreOptions { Metadata = new Meta { t = time, s = style } };
                await WithTimeout(LeaderboardsService.Instance.AddPlayerScoreAsync(id, score, options));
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
                case RequestFailedException request:
                    return request.Message;
                default:
                    return e.Message;
            }
        }
    }
}
