using System.Threading;
using Game.Level;
using UnityEngine.UIElements;

namespace Game.UI
{
    internal sealed class RestartLeaderboard
    {
        private const int TopCount = 10;
        private readonly VisualElement _panel;
        private readonly ScrollView _rows;
        private readonly Label _status;
        private readonly Label _mine;
        private CancellationTokenSource _requests;

        public RestartLeaderboard(VisualElement panel)
        {
            _panel = panel;
            _rows = panel.Q<ScrollView>("restart-board-rows");
            _status = panel.Q<Label>("restart-board-status");
            _mine = panel.Q<Label>("restart-board-mine");
        }

        public void Show(string scene)
        {
            Close();
            _panel.RemoveFromClassList("hidden");
            _rows.Clear();
            _rows.scrollOffset = UnityEngine.Vector2.zero;

            LeaderboardConfig config = LeaderboardConfig.Instance;
            string board = config ? config.KeyFor(scene) : null;
            if (string.IsNullOrEmpty(board))
            {
                SetStatus("Leaderboard unavailable");
                _mine.text = "Your place —";
                return;
            }

            _requests = new CancellationTokenSource();
            CancellationToken token = _requests.Token;
            SetStatus("Loading leaderboard…");
            _mine.text = "Loading your place…";

            OnlineLeaderboard.FetchPage(board, 0, TopCount, (entries, error) =>
            {
                if (token.IsCancellationRequested) return;
                if (entries == null)
                {
                    SetStatus("Leaderboard unavailable");
                    return;
                }

                SetStatus(entries.Count == 0 ? "No results yet" : string.Empty);
                foreach (LeaderboardEntry entry in entries) AddRow(entry);
            }, token);

            OnlineLeaderboard.FetchMine(board, (mine, error) =>
            {
                if (token.IsCancellationRequested) return;
                _mine.text = mine is LeaderboardEntry entry
                    ? $"Your place  #{entry.Place}   ·   {entry.Score} pts   ·   {FormatTime(entry.Time)}"
                    : string.IsNullOrEmpty(error) ? "Your place — no result yet" : "Your place — unavailable";
            }, token);
        }

        public void Close()
        {
            _requests?.Cancel();
            _requests?.Dispose();
            _requests = null;
            _panel.AddToClassList("hidden");
        }

        private void SetStatus(string text)
        {
            _status.text = text;
            _status.EnableInClassList("hidden", string.IsNullOrEmpty(text));
        }

        private void AddRow(LeaderboardEntry entry)
        {
            var row = new VisualElement();
            row.AddToClassList("restart-board__row");
            row.EnableInClassList("restart-board__row--mine", entry.IsMine);
            row.Add(Column($"#{entry.Place}", "place"));
            row.Add(Column(entry.Name, "player"));
            row.Add(Column(FormatTime(entry.Time), "time"));
            row.Add(Column(entry.Score.ToString(), "score"));
            _rows.Add(row);
        }

        private static Label Column(string text, string column)
        {
            var label = new Label(text) { enableRichText = false };
            label.AddToClassList("restart-board__" + column);
            return label;
        }

        private static string FormatTime(float seconds) => seconds > 0f ? LevelProgress.FormatTime(seconds) : "—";
    }
}
