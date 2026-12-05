using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [CreateAssetMenu(menuName = "Game/UI/Main Menu Configuration")]
    public sealed class MainMenuConfig : ScriptableObject
    {
        #region Variables & Serialized Fields
        [Header("Scene Transition")]
        [SerializeField] private string _destinationScene = "SampleScene";
        [SerializeField, Min(0.1f)] private float _flightDuration = 1.8f;
        [SerializeField, Range(0f, 0.95f)] private float _fadeStart = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _windIdleVolume = 0.16f;
        [SerializeField, Range(0f, 1f)] private float _windFlightVolume = 0.85f;
        [SerializeField, Range(0.1f, 3f)] private float _windFlightPitch = 1.3f;
        [Header("Intro and Loading")]
        [SerializeField] private string _introSkipBinding = "<Keyboard>/f";
        [SerializeField, Min(1f)] private float _introStartupTimeout = 10f;
        [SerializeField, Min(0f)] private float _minimumLoadingTime = 0.45f;
        [SerializeField, Min(0f)] private float _loadingDieDegreesPerSecond = 100f;
        [Header("Idle Camera Motion")]
        [SerializeField] private bool _idleMotionEnabled = true;
        [SerializeField, Range(0f, 0.03f)] private float _idlePositionAmplitude = 0.004f;
        [SerializeField, Range(0f, 0.5f)] private float _idleRotationAmplitude = 0.12f;
        [SerializeField, Min(0.01f)] private float _idleMotionFrequency = 1.2f;
        [Header("Localization Table — Russian")]
        [SerializeField] private string _title = "No More Dying\nin the Dungeon";
        [SerializeField] private string _start = "НАЧАТЬ";
        [SerializeField] private string _settings = "НАСТРОЙКИ";
        [SerializeField] private string _credits = "АВТОРЫ";
        [SerializeField] private string _quit = "ВЫХОД";
        [SerializeField] private string _back = "НАЗАД";
        [SerializeField] private string _master = "ОБЩАЯ ГРОМКОСТЬ";
        [SerializeField] private string _music = "МУЗЫКА";
        [SerializeField] private string _sfx = "ЭФФЕКТЫ";
        [SerializeField] private string _fullscreen = "ПОЛНЫЙ ЭКРАН";
        [SerializeField, TextArea(3, 10)] private string _creditsBody = "";
        [SerializeField] private string _loadError = "Не удалось загрузить сцену. Попробуйте снова.";
        [SerializeField] private string _introSkip = "F  ·  Пропустить";
        [SerializeField] private string _loadingText = "Loading";
        [Header("Leaderboard")]
        [SerializeField] private string _leaderboardScene = "Tutorial";
        [SerializeField] private VisualTreeAsset _leaderboardRow;
        [SerializeField] private string _boardLoading = "Загрузка результатов…";
        [SerializeField] private string _boardEmpty = "Пока нет результатов.";
        [SerializeField] private string _boardUnavailable = "Не удалось загрузить таблицу.";
        [SerializeField] private string _boardNoScore = "Ваше место: завершите Tutorial, чтобы попасть в таблицу.";
        [SerializeField] private string _boardPlaceUnavailable = "Ваше место пока недоступно.";
        [SerializeField] private string _boardPlace = "Ваше место: #{0}   ·   {1} очков   ·   {2}";
        [SerializeField] private string _boardExpand = "Показать больше";
        [SerializeField] private string _boardCollapse = "Свернуть до топ-5";
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public string DestinationScene => _destinationScene;
        public string LeaderboardScene => _leaderboardScene;
        public VisualTreeAsset LeaderboardRow => _leaderboardRow;
        public float FlightDuration => _flightDuration;
        public float FadeStart => _fadeStart;
        public float WindIdleVolume => _windIdleVolume;
        public float WindFlightVolume => _windFlightVolume;
        public float WindFlightPitch => _windFlightPitch;
        public string IntroSkipBinding => _introSkipBinding;
        public float IntroStartupTimeout => _introStartupTimeout;
        public float MinimumLoadingTime => _minimumLoadingTime;
        public float LoadingDieDegreesPerSecond => _loadingDieDegreesPerSecond;
        public bool IdleMotionEnabled => _idleMotionEnabled;
        public float IdlePositionAmplitude => _idlePositionAmplitude;
        public float IdleRotationAmplitude => _idleRotationAmplitude;
        public float IdleMotionFrequency => _idleMotionFrequency;

        public string Get(string key)
        {
            return key switch
            {
                "title" => _title,
                "start" => _start,
                "settings" => _settings,
                "credits" => _credits,
                "quit" => _quit,
                "back" => _back,
                "master" => _master,
                "music" => _music,
                "sfx" => _sfx,
                "fullscreen" => _fullscreen,
                "credits-body" => _creditsBody,
                "load-error" => _loadError,
                "intro-skip" => _introSkip,
                "loading-text" => _loadingText,
                "board-loading" => _boardLoading,
                "board-empty" => _boardEmpty,
                "board-unavailable" => _boardUnavailable,
                "board-no-score" => _boardNoScore,
                "board-place-unavailable" => _boardPlaceUnavailable,
                "board-place" => _boardPlace,
                "board-expand" => _boardExpand,
                "board-collapse" => _boardCollapse,
                _ => string.Empty
            };
        }
        #endregion

        #region Private Logic Methods
        #endregion

        #region Event Handlers
        #endregion
    }
}
