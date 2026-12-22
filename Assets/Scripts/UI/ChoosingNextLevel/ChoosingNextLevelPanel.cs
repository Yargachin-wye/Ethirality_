using System.Collections;
using System.Collections.Generic;
using Audio;
using Bootstrapper;
using Constants;
using Leaderboard;
using TMPro;
using UniRx;
using UniRxEvents.GamePlay;
using UI.Auth;
using UniRxEvents.Ui;
using UnityEngine;
using UnityEngine.UI;
using Utilities;

namespace UI.ChoosingNextLevel
{
    public class ChoosingNextLevelPanel : BasePanelUi
    {
        [Space]
        [SerializeField] private SceneLoader sceneLoader;
        [SerializeField] private Button randomLevelBtn;
        [SerializeField] private Button openWorldLevelBtn;
        [SerializeField] private Button backBtn;
        [SerializeField] private Button rankedStartBtn;
        [SerializeField] private Button leaderboardBtn;
        [SerializeField] private TMP_Text rankedStatusText;
        [SerializeField] private Button accountBtn;
        private bool _loading;
        private TMP_Text _trainingLabel;
        [Header("Season timer")]
        [SerializeField] private TMP_Text seasonTimerText;
        [Tooltip("Ranked button label; found automatically if empty.")]
        [SerializeField] private TMP_Text _rankedLabel;
        private string _lastRankedLabel;
        private bool _fetchingSeason;

        private const string RankedTitle = "Рейтинговый забег";

        public override void Awake()
        {
            base.Awake();
            randomLevelBtn.onClick.AddListener(StartTraining);
            openWorldLevelBtn.onClick.AddListener(StartOpenWorld);
            backBtn.onClick.AddListener(BackMenu);
            _trainingLabel = randomLevelBtn.GetComponentInChildren<TMP_Text>(true);

            // The ranked button reuses the OpenWorld button's look; it is
            // created in code so older scenes need no prefab changes.
            if (rankedStartBtn == null)
            {
                var source = openWorldLevelBtn.GetComponent<RectTransform>();
                rankedStartBtn = Instantiate(openWorldLevelBtn, openWorldLevelBtn.transform.parent);
                rankedStartBtn.name = "RankedStartBtn";
                rankedStartBtn.GetComponent<RectTransform>().anchoredPosition =
                    source.anchoredPosition - new Vector2(0, source.rect.height + 12f);
                var label = rankedStartBtn.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = RankedTitle;
            }
            if (_rankedLabel == null) _rankedLabel = rankedStartBtn.GetComponentInChildren<TMP_Text>(true);
            rankedStartBtn.onClick.RemoveAllListeners();
            rankedStartBtn.onClick.AddListener(StartRanked);

            // Leaderboard opens as a panel; same code-built fallback look.
            if (leaderboardBtn == null)
            {
                var source = rankedStartBtn.GetComponent<RectTransform>();
                leaderboardBtn = Instantiate(rankedStartBtn, rankedStartBtn.transform.parent);
                leaderboardBtn.name = "LeaderboardBtn";
                leaderboardBtn.interactable = true;
                leaderboardBtn.GetComponent<RectTransform>().anchoredPosition =
                    source.anchoredPosition - new Vector2(0, 2f * (source.rect.height + 12f));
                var label = leaderboardBtn.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "Топ";
            }
            leaderboardBtn.onClick.RemoveAllListeners();
            leaderboardBtn.onClick.AddListener(OpenLeaderboard);

            if (accountBtn == null)
            {
                var source = leaderboardBtn.GetComponent<RectTransform>();
                accountBtn = Instantiate(leaderboardBtn, leaderboardBtn.transform.parent);
                accountBtn.name = "SignOutBtn";
                accountBtn.GetComponent<RectTransform>().anchoredPosition =
                    source.anchoredPosition - new Vector2(0, source.rect.height + 12f);
                var label = accountBtn.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "Выйти из аккаунта";
            }
            accountBtn.onClick.RemoveAllListeners();
            accountBtn.onClick.AddListener(SignOut);
            if (rankedStatusText == null)
            {
                var sourceLabel = openWorldLevelBtn.GetComponentInChildren<TMP_Text>(true);
                if (sourceLabel != null)
                {
                    rankedStatusText = Instantiate(sourceLabel, rankedStartBtn.transform.parent);
                    rankedStatusText.name = "RankedStatus";
                    var statusRect = rankedStatusText.GetComponent<RectTransform>();
                    var buttonRect = rankedStartBtn.GetComponent<RectTransform>();
                    statusRect.anchoredPosition = buttonRect.anchoredPosition
                        - new Vector2(0, buttonRect.rect.height / 2f + statusRect.rect.height);
                    rankedStatusText.text = "";
                }
            }
        }


        protected override void OnPanelDisable()
        {
        }

        private void Update()
        {
            if (!IsActive || (_rankedLabel == null && seasonTimerText == null)) return;
            UpdateRankedLabel();
        }

        // Season countdown lives on the ranked button as a second line.
        private void UpdateRankedLabel()
        {
            string timer = SeasonTimer.Describe();
            if (seasonTimerText != null)
            {
                if (timer != _lastRankedLabel)
                {
                    _lastRankedLabel = timer;
                    seasonTimerText.gameObject.SetActive(timer != null);
                    if (timer != null) seasonTimerText.text = timer;
                }
            }
            else
            {
                string text = timer == null ? RankedTitle : $"{RankedTitle}\n{timer}";
                if (text != _lastRankedLabel)
                {
                    _lastRankedLabel = text;
                    _rankedLabel.text = text;
                }
            }
            var client = LeaderboardClient.Instance;
            bool configured = client != null && client.Configured;
            rankedStartBtn.interactable = configured && !_loading && !SeasonTimer.NotStarted
                && Application.internetReachability != NetworkReachability.NotReachable;
        }

        private IEnumerator FetchSeason(LeaderboardClient client)
        {
            _fetchingSeason = true;
            yield return SeasonTimer.Fetch(client);
            _fetchingSeason = false;
        }

        protected override void OnPanelEnable()
        {
            if (_trainingLabel != null) _trainingLabel.text = "Обучение\nБез рейтинга";
            RefreshRankedState();
        }

        private void RefreshRankedState()
        {
            var client = LeaderboardClient.Instance;
            bool configured = client != null && client.Configured;
            bool online = Application.internetReachability != NetworkReachability.NotReachable;
            bool signedIn = configured && client.IsSignedIn;
            rankedStartBtn.interactable = configured && online && !_loading && !SeasonTimer.NotStarted;
            if (signedIn && online && !_fetchingSeason && gameObject.activeInHierarchy)
                StartCoroutine(FetchSeason(client));
            if (rankedStatusText != null)
                rankedStatusText.text = !configured ? "Рейтинг недоступен"
                    : !online ? "Нет сети"
                    : signedIn ? client.Email : "Для рейтинга нужен вход";
            if (accountBtn != null) accountBtn.gameObject.SetActive(signedIn);
        }

        // Runs `next` once the player is signed in, asking for a login first.
        private void RequireSignIn(System.Action next)
        {
            var client = LeaderboardClient.Instance;
            if (client == null || !client.Configured) return;
            if (client.IsSignedIn) { next(); return; }
            AuthModal.Show(ok =>
            {
                RefreshRankedState();
                if (ok && this != null && IsActive) next();
            });
        }

        private void SignOut()
        {
            if (!IsActive || _loading) return;
            AudioManager.Instance.PlayUISound(AudioConst.UiClick);
            var client = LeaderboardClient.Instance;
            if (client != null) StartCoroutine(SignOutRoutine(client));
        }

        private IEnumerator SignOutRoutine(LeaderboardClient client)
        {
            accountBtn.interactable = false;
            yield return client.StartCoroutine(client.SignOut());
            accountBtn.interactable = true;
            RefreshRankedState();
        }

        private void StartTraining()
        {
            if (!IsActive || _loading) return;
            AudioManager.Instance.PlayUISound(AudioConst.UiClick);
            if (!TrySelectLevel(true, out string scene)) return;
            GameSession.Instance.Session.StartTraining();
            StartCoroutine(StartLevel(scene));
        }

        private void StartOpenWorld()
        {
            if (!IsActive || _loading) return;
            AudioManager.Instance.PlayUISound(AudioConst.UiClick);
            if (!TrySelectLevel(false, out string scene)) return;
            GameSession.Instance.Session.StartOpenWorld();
            StartCoroutine(StartLevel(scene));
        }

        // Ranked start asks the server for runId/seed first; generation uses
        // that seed via GeneratorsManager.
        private void OpenLeaderboard()
        {
            if (!IsActive || _loading) return;
            AudioManager.Instance.PlayUISound(AudioConst.UiClick);
            RequireSignIn(() => MessageBroker.Default.Publish(
                new OpenUiPanelEvent { PanelName = UiConst.Leaderboard }));
        }

        private void StartRanked()
        {
            if (!IsActive || _loading) return;
            AudioManager.Instance.PlayUISound(AudioConst.UiClick);
            RequireSignIn(() => StartCoroutine(StartRankedRoutine()));
        }

        private IEnumerator StartRankedRoutine()
        {
            _loading = true;
            rankedStartBtn.interactable = false;
            if (rankedStatusText != null) rankedStatusText.text = "Подключение к рейтингу…";
            bool ok = false;
            var client = LeaderboardClient.Instance;
            if (client != null)
                yield return client.StartCoroutine(
                    RankedRunService.StartAsync(null, null, v => ok = v));
            if (!ok)
            {
                if (rankedStatusText != null)
                    rankedStatusText.text = "Не удалось подключиться к рейтингу";
                _loading = false;
                RefreshRankedState();
                yield break;
            }
            if (!TrySelectLevel(false, out string scene))
            {
                RankedRunService.Abandon();
                _loading = false;
                RefreshRankedState();
                yield break;
            }
            GameSession.Instance.Session.StartOpenWorld();
            StartCoroutine(StartLevel(scene));
        }

        private bool TrySelectLevel(bool training, out string scene)
        {
            scene = null;
            var packs = ResManager.Instance.DifficultyLevelPacks;
            if (packs.Length == 0) return false;
            var levels = training ? packs[0].randomLevelName : packs[0].openWorldLevelName;
            if (levels == null || levels.Length == 0) return false;
            scene = levels[Random.Range(0, levels.Length)].levelName;
            if (!string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene)) return true;
            Debug.LogError($"Scene is not available in Build Settings: {scene}");
            return false;
        }

        private IEnumerator StartLevel(string nextLevelName)
        {
            _loading = true;
            LocalRunStore.ClearLastResult();
            yield return StartCoroutine(sceneLoader.Load(nextLevelName));
            MessageBroker.Default.Publish(new OpenUiPanelEvent { PanelName = UiConst.GamePlay });
            MessageBroker.Default.Publish(new StartRoundEvent());
            MessageBroker.Default.Publish(new GameStartEvent());

            yield return new WaitForSeconds(0.1f);
            if (GameSession.Instance.State.Mode == GameMode.Training
                && !GameSession.Instance.GuidesShownThisSession)
            {
                GameSession.Instance.GuidesShownThisSession = true;
                MessageBroker.Default.Publish(new OpenUiPanelEvent { PanelName = UiConst.Guides });
            }
            _loading = false;
        }

        private void BackMenu()
        {
            if (!IsActive || _loading) return;
            AudioManager.Instance.PlayUISound(AudioConst.UiClick);
            GameSession.Instance.Session.End();

            MessageBroker.Default.Publish(new OpenUiPanelEvent { PanelName = UiConst.MainMenu });
        }
    }
}