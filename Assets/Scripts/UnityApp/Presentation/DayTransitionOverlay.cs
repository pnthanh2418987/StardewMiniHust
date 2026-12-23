using System;
using System.Reflection;
using StardewMini.Core.Domain;
using StardewMini.Core.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp
{
    public sealed class DayTransitionOverlay : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private GameBootstrap bootstrap;
        [SerializeField] private FarmGridView farmGridView;
        [SerializeField] private GameHudView hudView;

        [Header("Banner UI (Assign in Edit Mode or Auto-Build)")]
        [SerializeField] private bool autoBuildIfMissing = true;
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Text titleText;
        [SerializeField] private Text detailText;
        [SerializeField] private Button continueButton;
        [SerializeField] private float autoDismissSeconds = 3.0f;

        [Header("Colors")]
        [SerializeField] private Color panelColor = new Color(0.11f, 0.08f, 0.06f, 0.96f);
        [SerializeField] private Color sleepTitleColor = new Color(1.00f, 0.84f, 0.30f, 1f);
        [SerializeField] private Color passOutTitleColor = new Color(1.00f, 0.44f, 0.38f, 1f);
        [SerializeField] private Color detailTextColor = new Color(0.18f, 0.10f, 0.04f, 1f);
        [SerializeField] private Color continueButtonColor = new Color(0.95f, 0.76f, 0.28f, 1f);
        [SerializeField] private Color continueLabelColor = new Color(0.10f, 0.07f, 0.05f, 1f);

        [Header("Debug")]
        [SerializeField] private bool logTransitions = false;

        private bool _built;
        private bool _isShowing;
        private float _timer;

        private int _lastDay = -1;
        private int _lastGold;
        private int _lastStamina;
        private int _prevFrameStamina = -1;
        private GameState _lastState;
        private bool _pendingPassOut;

        private void Awake()
        {
            EnsureBuilt();
            BindContinueButton();
            ApplyColors();
            HideImmediate();
        }

        private void OnDestroy()
        {
            if (continueButton != null)
                continueButton.onClick.RemoveListener(HideImmediate);
        }

        private void LateUpdate()
        {
            EnsureBuilt();
            MonitorSessionTransitions();

            if (_isShowing)
            {
                if (panelRoot != null)
                    panelRoot.SetAsLastSibling();

                _timer -= Time.unscaledDeltaTime;
                if (_timer <= 0f)
                {
                    HideImmediate();
                }
            }
        }

        [ContextMenu("Build Banner In Editor")]
        public void BuildBannerInEditor()
        {
            _built = false;
            EnsureBuilt(forceCreate: true);
            BindContinueButton();
            ApplyColors();
            if (panelRoot != null)
                panelRoot.gameObject.SetActive(false);
        }

        /// <summary>
        /// Gọi từ GameBootstrap / hệ thống xử lý ngất trước khi reset stamina hoặc sang ngày mới.
        /// </summary>
        public void NotifyPassOut()
        {
            _pendingPassOut = true;
        }

        public void ShowSleepSummary(int prevDay, int prevGold, int prevStamina, GameSession session)
        {
            // Chốt chặn cuối: nếu đã có cờ ngất hoặc stamina trước đó <= 0 thì không được hiện NEW DAY - SLEEP
            if (_pendingPassOut || prevStamina <= 0 || session?.State == GameState.GameOver)
            {
                ShowPassOutSummary(prevDay, prevGold, prevStamina, session);
                return;
            }

            _pendingPassOut = false;
            ShowSummary("NEW DAY - SLEEP", prevDay, prevGold, prevStamina, session);
        }

        public void ShowPassOutSummary(int prevDay, int prevGold, int prevStamina, GameSession session)
        {
            _pendingPassOut = false;
            ShowSummary("PASSED OUT - EXHAUSTED", prevDay, prevGold, prevStamina, session);
        }

        public void HideImmediate()
        {
            _isShowing = false;
            _timer = 0f;
            if (panelRoot != null)
                panelRoot.gameObject.SetActive(false);
        }

        private void BindContinueButton()
        {
            if (continueButton == null) return;
            continueButton.onClick.RemoveListener(HideImmediate);
            continueButton.onClick.AddListener(HideImmediate);
        }

        private void MonitorSessionTransitions()
        {
            if (bootstrap == null) bootstrap = FindAnyObjectByType<GameBootstrap>();
            var session = bootstrap?.Session;
            if (session == null || session.TimeWeather == null || session.Farmer == null) return;

            int day = session.TimeWeather.Day;
            int gold = session.Farmer.Gold;
            int stamina = session.Farmer.Stamina;
            int maxStamina = Math.Max(1, session.Farmer.MaxStamina);
            GameState state = session.State;

            if (_lastDay < 0)
            {
                Snapshot(day, gold, stamina, state);
                return;
            }

            // Bắt khoảnh khắc cạn stamina hoặc chuyển sang GameOver trước khi qua ngày mới
            if (day == _lastDay && (stamina <= 0 || (_prevFrameStamina > 0 && stamina <= 0) || state == GameState.GameOver))
            {
                _pendingPassOut = true;
            }

            if (day > _lastDay && !_isShowing)
            {
                bool wasExhaustedBeforeSleep = _lastStamina <= 2 && stamina >= maxStamina;
                bool passedOut = _pendingPassOut || _lastStamina <= 0 || wasExhaustedBeforeSleep || state == GameState.GameOver;
                _pendingPassOut = false;

                farmGridView?.RefreshAll(session.Grid);
                hudView?.Refresh(session);

                if (passedOut)
                    ShowPassOutSummary(_lastDay, _lastGold, _lastStamina, session);
                else
                    ShowSleepSummary(_lastDay, _lastGold, _lastStamina, session);
            }
            else if (state != _lastState && state != GameState.Playing && !_isShowing && (_pendingPassOut || _lastStamina <= 0))
            {
                _pendingPassOut = false;
                ShowPassOutSummary(_lastDay, _lastGold, _lastStamina, session);
            }

            Snapshot(day, gold, stamina, state);
        }

        private void Snapshot(int day, int gold, int stamina, GameState state)
        {
            _lastDay = day;
            _lastGold = gold;
            _lastStamina = stamina;
            _prevFrameStamina = stamina;
            _lastState = state;
        }

        private void ShowSummary(string heading, int prevDay, int prevGold, int prevStamina, GameSession session)
        {
            EnsureBuilt();
            if (panelRoot == null || session == null) return;

            int curDay = session.TimeWeather?.Day ?? (prevDay + 1);
            int curGold = session.Farmer?.Gold ?? prevGold;
            int curStamina = session.Farmer?.Stamina ?? prevStamina;
            int maxStamina = session.Farmer?.MaxStamina ?? curStamina;

            if (logTransitions)
            {
                Debug.Log($"[DayTransition] heading={heading}, prevStamina={prevStamina}, curStamina={curStamina}, pending={_pendingPassOut}\n{Environment.StackTrace}");
            }

            int deltaGold = curGold - prevGold;
            string goldSign = deltaGold >= 0 ? $"+{deltaGold}" : deltaGold.ToString();
            string forecast = ReadForecast(session.Market);

            bool isPassOut = heading.StartsWith("PASSED OUT", StringComparison.OrdinalIgnoreCase);
            string statusLine = isPassOut ? "Status: Passed out from exhaustion\n" : string.Empty;

            if (titleText != null)
                titleText.text = heading;

            if (detailText != null)
            {
                detailText.text =
                    statusLine +
                    $"Day {prevDay} -> Day {curDay}\n" +
                    $"Gold: {prevGold} -> {curGold} ({goldSign}g)\n" +
                    $"Stamina: {prevStamina} -> {curStamina}/{maxStamina}\n" +
                    $"{forecast}";
            }

            ApplyColors(heading);

            panelRoot.SetAsLastSibling();
            panelRoot.gameObject.SetActive(true);
            _isShowing = true;
            _timer = Mathf.Max(1.0f, autoDismissSeconds);

            Snapshot(curDay, curGold, curStamina, session.State);
        }

        private void ApplyColors(string heading = "NEW DAY - SLEEP")
        {
            if (backgroundImage != null)
            {
                if (panelSprite != null)
                {
                    backgroundImage.sprite = panelSprite;
                    backgroundImage.type = HasValidNineSliceBorder(panelSprite) ? Image.Type.Sliced : Image.Type.Simple;
                    backgroundImage.color = Color.white;
                }
                else
                {
                    backgroundImage.color = panelColor;
                }
            }

            if (titleText != null)
                titleText.color = heading.StartsWith("PASSED OUT", StringComparison.OrdinalIgnoreCase)
                    ? passOutTitleColor
                    : sleepTitleColor;

            // Ép màu tối cho Detail nếu Inspector vẫn đang lưu màu trắng/xám nhạt cũ
            if (detailText != null)
            {
                detailText.color = detailTextColor.grayscale > 0.65f
                    ? new Color(0.18f, 0.10f, 0.04f, 1f)
                    : detailTextColor;
            }

            if (continueButton != null)
            {
                if (continueButton.targetGraphic is Image btnImg)
                    btnImg.color = continueButtonColor;

                Text btnLabel = continueButton.GetComponentInChildren<Text>(true);
                if (btnLabel != null)
                    btnLabel.color = continueLabelColor;
            }
        }

        private static string ReadForecast(object market)
        {
            if (market == null) return "Market: N/A";
            MethodInfo m = market.GetType().GetMethod(
                "GetForecastSummary",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) return "Market: Updated";

            object val = m.GetParameters().Length == 1
                ? m.Invoke(market, new object[] { "turnip" })
                : m.Invoke(market, Array.Empty<object>());
            return val != null ? val.ToString() : "Market: Updated";
        }

        private void EnsureBuilt(bool forceCreate = false)
        {
            if (_built && !forceCreate) return;

            if (bootstrap == null) bootstrap = FindAnyObjectByType<GameBootstrap>();
            if (farmGridView == null) farmGridView = FindAnyObjectByType<FarmGridView>();
            if (hudView == null) hudView = FindAnyObjectByType<GameHudView>();
            if (targetCanvas == null)
            {
                var canvasGo = GameObject.Find("Canvas");
                targetCanvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : FindAnyObjectByType<Canvas>();
            }
            if (targetCanvas == null) return;

            if (targetCanvas.GetComponent<GraphicRaycaster>() == null)
                targetCanvas.gameObject.AddComponent<GraphicRaycaster>();

            if (panelRoot == null)
            {
                Transform existing = targetCanvas.transform.Find("DayTransitionBanner");
                if (existing != null && !forceCreate)
                {
                    panelRoot = existing as RectTransform;
                }
                else if (autoBuildIfMissing || forceCreate)
                {
                    var rootGo = new GameObject("DayTransitionBanner", typeof(RectTransform), typeof(Image));
                    rootGo.transform.SetParent(targetCanvas.transform, false);
                    panelRoot = rootGo.GetComponent<RectTransform>();
                    panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
                    panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
                    panelRoot.pivot = new Vector2(0.5f, 0.5f);
                    panelRoot.sizeDelta = new Vector2(480f, 220f);
                }
            }

            if (panelRoot == null) return;

            if (backgroundImage == null)
                backgroundImage = panelRoot.GetComponent<Image>() ?? panelRoot.gameObject.AddComponent<Image>();

            backgroundImage.raycastTarget = true;

            if (titleText == null)
                titleText = FindOrCreateLabel(panelRoot, "Title", new Vector2(0f, -22f), new Vector2(440f, 34f), 22, FontStyle.Bold, TextAnchor.MiddleCenter, sleepTitleColor);

            if (detailText == null)
                detailText = FindOrCreateLabel(panelRoot, "Detail", new Vector2(0f, -64f), new Vector2(440f, 102f), 16, FontStyle.Normal, TextAnchor.MiddleCenter, detailTextColor);

            if (continueButton == null)
            {
                Transform existingBtn = panelRoot.Find("ContinueBtn");
                GameObject btnGo = existingBtn != null
                    ? existingBtn.gameObject
                    : new GameObject("ContinueBtn", typeof(RectTransform), typeof(Image), typeof(Button));

                if (existingBtn == null)
                {
                    btnGo.transform.SetParent(panelRoot, false);
                    var btnRt = btnGo.GetComponent<RectTransform>();
                    btnRt.anchorMin = new Vector2(0.5f, 0f);
                    btnRt.anchorMax = new Vector2(0.5f, 0f);
                    btnRt.pivot = new Vector2(0.5f, 0f);
                    btnRt.anchoredPosition = new Vector2(0f, 16f);
                    btnRt.sizeDelta = new Vector2(150f, 36f);
                }

                var btnImg = btnGo.GetComponent<Image>() ?? btnGo.AddComponent<Image>();
                btnImg.color = continueButtonColor;

                continueButton = btnGo.GetComponent<Button>() ?? btnGo.AddComponent<Button>();
                continueButton.targetGraphic = btnImg;

                Text btnTxt = FindOrCreateLabel(btnGo.GetComponent<RectTransform>(), "Label", Vector2.zero, new Vector2(150f, 36f), 15, FontStyle.Bold, TextAnchor.MiddleCenter, continueLabelColor);
                StretchFull(btnTxt.rectTransform);
                btnTxt.text = "Continue";
            }

            ApplyColors();
            BindContinueButton();
            _built = true;
        }

        private static bool HasValidNineSliceBorder(Sprite sprite)
        {
            if (sprite == null) return false;
            Vector4 b = sprite.border;
            return (b.x + b.z) < sprite.rect.width && (b.y + b.w) < sprite.rect.height && b != Vector4.zero;
        }

        private static void StretchFull(RectTransform t)
        {
            if (t == null) return;
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.pivot = new Vector2(0.5f, 0.5f);
            t.offsetMin = Vector2.zero;
            t.offsetMax = Vector2.zero;
        }

        private static Text FindOrCreateLabel(
            RectTransform parent,
            string name,
            Vector2 anchoredTopPos,
            Vector2 size,
            int fontSize,
            FontStyle style,
            TextAnchor align,
            Color defaultColor)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(Text));

            if (existing == null)
            {
                go.transform.SetParent(parent, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = anchoredTopPos;
                rt.sizeDelta = size;
            }

            var txt = go.GetComponent<Text>() ?? go.AddComponent<Text>();
            if (txt.font == null)
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = defaultColor;
            txt.raycastTarget = false;
            return txt;
        }
    }
}