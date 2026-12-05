using System.Collections.Generic;
using System.Threading;
using Game.Level;
using UnityEngine.UIElements;

namespace Game.UI
{
    internal sealed class MenuLeaderboardPanel
    {
        #region Variables & Serialized Fields
        private const int TopCount = 5;
        private const int PageSize = 20;
        private const float ScrollThreshold = 0.85f;
        private const string Hidden = "hidden";
        private const string Expanded = "menu-board--expanded";
        private const string Highlighted = "menu-board-row--mine";
        private const string MissingTime = "—";
        private readonly MainMenuConfig _config;
        private readonly VisualElement _panel;
        private readonly ListView _list;
        private readonly ScrollView _scrollView;
        private readonly Scroller _scroller;
        private readonly Button _toggle, _retry, _back;
        private readonly Label _status, _mine;
        private readonly List<LeaderboardEntry> _top = new(TopCount);
        private readonly List<LeaderboardEntry> _entries = new();
        private CancellationTokenSource _requests;
        private string _board;
        private bool _expanded, _loading, _hasMore, _failed, _mineFailed;
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public bool IsOpen => _requests != null;
        public event System.Action BackRequested;

        public MenuLeaderboardPanel(VisualElement root, MainMenuConfig config)
        {
            _config = config;
            _panel = root.Q("leaderboard-panel");
            _list = _panel.Q<ListView>("leaderboard-list");
            _scrollView = _list.Q<ScrollView>();
            _scroller = _scrollView.verticalScroller;
            _toggle = _panel.Q<Button>("leaderboard-toggle");
            _retry = _panel.Q<Button>("leaderboard-retry");
            _back = _panel.Q<Button>("leaderboard-back");
            _status = _panel.Q<Label>("leaderboard-status");
            _mine = _panel.Q<Label>("leaderboard-mine");
            _back.text = _config.Get("back");
            _list.itemTemplate = config.LeaderboardRow;
            _list.bindItem = BindRow;
            _toggle.clicked += OnToggle;
            _retry.clicked += OnRetry;
            _back.clicked += OnBack;
            _scroller.valueChanged += OnScroll;
        }

        public void Open()
        {
            if (IsOpen) return;
            _requests = new CancellationTokenSource();
            var config = LeaderboardConfig.Instance;
            _board = config != null ? config.KeyFor(_config.LeaderboardScene) : null;
            _expanded = _loading = _failed = _mineFailed = false;
            _hasMore = !string.IsNullOrEmpty(_board);
            _entries.Clear();
            _top.Clear();
            _panel.RemoveFromClassList(Hidden);
            UpdateView();
            _back.Focus();
            if (!_hasMore)
            {
                SetStatus(_config.Get("board-unavailable"));
                _mine.text = _config.Get("board-place-unavailable");
                return;
            }
            LoadPage();
            LoadMine();
        }

        public void Close()
        {
            _requests?.Cancel();
            _requests?.Dispose();
            _requests = null;
            _panel.AddToClassList(Hidden);
        }

        public void Unbind()
        {
            Close();
            _toggle.clicked -= OnToggle;
            _retry.clicked -= OnRetry;
            _back.clicked -= OnBack;
            _scroller.valueChanged -= OnScroll;
            _list.bindItem = null;
            _list.itemsSource = null;
        }
        #endregion

        #region Private Logic Methods
        private void LoadPage()
        {
            if (!IsOpen || _loading || !_hasMore) return;
            _loading = true;
            _failed = false;
            int offset = _entries.Count;
            int count = offset == 0 && !_expanded ? TopCount : PageSize;
            SetStatus(_config.Get("board-loading"));
            UpdateButtons();
            OnlineLeaderboard.FetchPage(_board, offset, count, (page, error) => OnPage(page, count), _requests.Token);
        }

        private void LoadMine()
        {
            _mineFailed = false;
            _mine.text = _config.Get("board-loading");
            UpdateButtons();
            OnlineLeaderboard.FetchMine(_board, OnMine, _requests.Token);
        }

        private void UpdateView()
        {
            _panel.EnableInClassList(Expanded, _expanded);
            _scrollView.verticalScrollerVisibility = _expanded ? ScrollerVisibility.Auto : ScrollerVisibility.Hidden;
            var rows = _expanded ? _entries : _top;
            if (_list.itemsSource != rows) _list.itemsSource = rows;
            _list.RefreshItems();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            _toggle.text = _config.Get(_expanded ? "board-collapse" : "board-expand");
            _toggle.EnableInClassList(Hidden, !_expanded && !_hasMore && _entries.Count <= TopCount);
            _toggle.SetEnabled(_expanded || _entries.Count >= TopCount);
            _retry.EnableInClassList(Hidden, !_failed && !_mineFailed);
        }

        private void BindRow(VisualElement row, int index)
        {
            if (_list.itemsSource is not List<LeaderboardEntry> rows || index < 0 || index >= rows.Count) return;
            LeaderboardEntry entry = rows[index];
            row.Q<Label>("row-place").text = entry.Place.ToString();
            row.Q<Label>("row-player").text = entry.Name;
            row.Q<Label>("row-style").text = entry.Style;
            row.Q<Label>("row-time").text = FormatTime(entry.Time);
            row.Q<Label>("row-score").text = entry.Score.ToString();
            row.EnableInClassList(Highlighted, entry.IsMine);
        }

        private void SetStatus(string text)
        {
            _status.text = text;
            _status.EnableInClassList(Hidden, string.IsNullOrEmpty(text));
        }

        private static string FormatTime(float seconds) => seconds > 0f ? LevelProgress.FormatTime(seconds) : MissingTime;
        #endregion

        #region Event Handlers
        private void OnPage(List<LeaderboardEntry> page, int requested)
        {
            if (!IsOpen) return;
            _loading = false;
            _failed = page == null;
            if (_failed)
            {
                SetStatus(_config.Get("board-unavailable"));
                UpdateButtons();
                return;
            }
            _entries.AddRange(page);
            for (int index = _top.Count; index < TopCount && index < _entries.Count; index++)
                _top.Add(_entries[index]);
            _hasMore = page.Count == requested;
            SetStatus(_entries.Count == 0 ? _config.Get("board-empty") : string.Empty);
            UpdateView();
        }

        private void OnMine(LeaderboardEntry? mine, string error)
        {
            if (!IsOpen) return;
            _mineFailed = !string.IsNullOrEmpty(error);
            _mine.text = _mineFailed ? _config.Get("board-place-unavailable") : _config.Get("board-no-score");
            if (mine is LeaderboardEntry score)
                _mine.text = string.Format(_config.Get("board-place"), score.Place, score.Score, FormatTime(score.Time));
            UpdateButtons();
        }

        private void OnToggle()
        {
            _expanded = !_expanded;
            UpdateView();
            _scroller.value = _scroller.lowValue;
            if (_expanded && _entries.Count <= TopCount && !_failed) LoadPage();
        }

        private void OnScroll(float position)
        {
            if (_expanded && !_failed && _scroller.highValue > _scroller.lowValue &&
                position >= UnityEngine.Mathf.Lerp(_scroller.lowValue, _scroller.highValue, ScrollThreshold)) LoadPage();
        }

        private void OnRetry()
        {
            if (!IsOpen) return;
            if (_failed) LoadPage();
            if (_mineFailed) LoadMine();
        }

        private void OnBack() => BackRequested?.Invoke();
        #endregion
    }
}
