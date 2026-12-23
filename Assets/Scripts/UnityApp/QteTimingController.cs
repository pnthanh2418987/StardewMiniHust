using System;
using System.Reflection;
using StardewMini.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp
{
    public sealed class QteTimingController : MonoBehaviour
    {
        [Header("Timing (Base / Fallback)")]
        [SerializeField] private float durationSeconds = 0.85f;
        [SerializeField] private float goodMin = 0.26f;
        [SerializeField] private float goodMax = 0.74f;
        [SerializeField] private float perfectMin = 0.44f;
        [SerializeField] private float perfectMax = 0.56f;
        [SerializeField] private bool enableQte = true;

        [Header("Randomize Per Attempt")]
        [SerializeField] private bool randomizeEachAttempt = true;
        [SerializeField] private Vector2 durationRangeSeconds = new Vector2(0.55f, 1.15f);
        [SerializeField] private Vector2 goodWidthRange = new Vector2(0.28f, 0.52f);
        [SerializeField] private Vector2 perfectWidthRange = new Vector2(0.07f, 0.14f);

        [Header("Post-Hit Feedback")]
        [SerializeField] private float feedbackHoldSeconds = 0.65f;

        [Header("Optional UI References (Auto-built if null)")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private RectTransform cursorRect;
        [SerializeField] private Text promptText;
        [SerializeField] private Text resultBadgeText;

        public event Action<QteRating> OnRatingEvaluated;

        private Action<QteRating> _onCompleted;
        private bool _isActive;
        private bool _isShowingFeedback;
        private float _elapsed;
        private float _feedbackTimer;
        private bool _builtRuntimeUi;
        private int _startFrame = -1;

        private float _activeDuration;
        private float _activeGoodMin;
        private float _activeGoodMax;
        private float _activePerfectMin;
        private float _activePerfectMax;

        private Image _panelBg;
        private Image _cursorImg;
        private RectTransform _goodZoneRect;
        private RectTransform _perfectZoneRect;
        private Color _defaultPanelColor = new Color(0.12f, 0.12f, 0.15f, 0.92f);
        private Color _defaultCursorColor = Color.white;

        private static bool _inputRefInit;
        private static PropertyInfo _kbCurrentProp;
        private static PropertyInfo _mouseCurrentProp;
        private static PropertyInfo _spaceKeyProp;
        private static PropertyInfo _leftButtonProp;
        private static PropertyInfo _wasPressedThisFrameProp;

        public bool IsActive => _isActive;
        public bool EnableQte
        {
            get => enableQte;
            set => enableQte = value;
        }

        private void Awake()
        {
            EnsureUi();
            HideAllImmediate();
        }

        private void Update()
        {
            if (_isShowingFeedback)
            {
                _feedbackTimer -= Time.unscaledDeltaTime;
                if (_feedbackTimer <= 0f)
                {
                    _isShowingFeedback = false;
                    ResetVisualColors();
                    SetPanelVisible(false);
                }
                return;
            }

            if (!_isActive) return;

            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.15f, _activeDuration));

            float pingPong = Mathf.PingPong(t * 2f, 1f);
            UpdateCursorVisual(pingPong);

            if (Time.frameCount > _startFrame && WasConfirmPressedThisFrame())
            {
                Finish(EvaluateRating(pingPong));
                return;
            }

            if (_elapsed >= _activeDuration)
            {
                Finish(QteRating.Miss);
            }
        }

        public void BeginQte(string toolLabel, Action<QteRating> onCompleted)
        {
            if (!enableQte)
            {
                onCompleted?.Invoke(QteRating.Good);
                return;
            }

            if (_isActive)
            {
                Finish(QteRating.Miss);
            }

            _isShowingFeedback = false;
            ResetVisualColors();

            EnsureUi();
            if (panelRoot != null && panelRoot.parent != null && !panelRoot.parent.gameObject.activeSelf)
                panelRoot.parent.gameObject.SetActive(true);

            RollAttemptParameters();
            SetPanelVisible(true);
            Canvas.ForceUpdateCanvases();
            ApplyZonesVisual();

            _onCompleted = onCompleted;
            _elapsed = 0f;
            _startFrame = Time.frameCount;
            _isActive = true;

            if (resultBadgeText != null)
            {
                resultBadgeText.text = string.Empty;
                resultBadgeText.gameObject.SetActive(false);
            }

            if (promptText != null)
            {
                promptText.text = $"QTE [{toolLabel}] {_activeDuration:0.00}s - Space / Click";
            }

            UpdateCursorVisual(0f);
        }

        private void RollAttemptParameters()
        {
            if (!randomizeEachAttempt)
            {
                _activeDuration = Mathf.Max(0.15f, durationSeconds);
                _activeGoodMin = Mathf.Clamp01(goodMin);
                _activeGoodMax = Mathf.Clamp(_activeGoodMin + 0.08f, goodMax, 1f);
                _activePerfectMin = Mathf.Clamp(perfectMin, _activeGoodMin, _activeGoodMax);
                _activePerfectMax = Mathf.Clamp(perfectMax, _activePerfectMin, _activeGoodMax);
                return;
            }

            float minDur = Mathf.Max(0.25f, Mathf.Min(durationRangeSeconds.x, durationRangeSeconds.y));
            float maxDur = Mathf.Max(minDur, Mathf.Max(durationRangeSeconds.x, durationRangeSeconds.y));
            _activeDuration = UnityEngine.Random.Range(minDur, maxDur);

            float goodWidth = UnityEngine.Random.Range(
                Mathf.Clamp(goodWidthRange.x, 0.14f, 0.85f),
                Mathf.Clamp(goodWidthRange.y, 0.18f, 0.90f));

            float goodCenter = UnityEngine.Random.Range(goodWidth * 0.5f + 0.05f, 1f - goodWidth * 0.5f - 0.05f);
            _activeGoodMin = Mathf.Clamp01(goodCenter - goodWidth * 0.5f);
            _activeGoodMax = Mathf.Clamp01(goodCenter + goodWidth * 0.5f);

            float perfWidth = UnityEngine.Random.Range(
                Mathf.Clamp(perfectWidthRange.x, 0.04f, goodWidth * 0.7f),
                Mathf.Clamp(perfectWidthRange.y, 0.06f, goodWidth * 0.85f));

            float safeSpan = Mathf.Max(0.01f, (_activeGoodMax - _activeGoodMin) - perfWidth);
            float perfCenter = _activeGoodMin + perfWidth * 0.5f + UnityEngine.Random.Range(0f, safeSpan);
            _activePerfectMin = Mathf.Clamp(perfCenter - perfWidth * 0.5f, _activeGoodMin, _activeGoodMax);
            _activePerfectMax = Mathf.Clamp(perfCenter + perfWidth * 0.5f, _activePerfectMin, _activeGoodMax);

            Debug.Log($"[QTE Roll] dur={_activeDuration:0.00}s | good=[{_activeGoodMin:0.00},{_activeGoodMax:0.00}] | perf=[{_activePerfectMin:0.00},{_activePerfectMax:0.00}]");
        }

        private void ApplyZonesVisual()
        {
            if (panelRoot == null) return;
            float barWidth = panelRoot.rect.width;
            if (barWidth <= 1f) barWidth = panelRoot.sizeDelta.x > 1f ? panelRoot.sizeDelta.x : 360f;
            float barHeight = panelRoot.rect.height;
            if (barHeight <= 1f) barHeight = panelRoot.sizeDelta.y > 1f ? panelRoot.sizeDelta.y : 28f;

            ResolveZoneRefsIfNeeded();

            if (_goodZoneRect != null)
                ApplyZoneRect(_goodZoneRect, _activeGoodMin, _activeGoodMax, barWidth, barHeight);

            if (_perfectZoneRect != null)
                ApplyZoneRect(_perfectZoneRect, _activePerfectMin, _activePerfectMax, barWidth, barHeight);
        }

        private void ResolveZoneRefsIfNeeded()
        {
            if (panelRoot == null) return;
            if (_goodZoneRect == null)
                _goodZoneRect = FindChildRectContaining(panelRoot, "good");
            if (_perfectZoneRect == null)
                _perfectZoneRect = FindChildRectContaining(panelRoot, "perfect");
        }

        private static RectTransform FindChildRectContaining(RectTransform parent, string keyword)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i) is RectTransform rt &&
                    rt.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return rt;
                }
            }
            return null;
        }

        private static void ApplyZoneRect(RectTransform rt, float minNorm, float maxNorm, float barWidth, float barHeight)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            float left = (minNorm - 0.5f) * barWidth;
            float right = (maxNorm - 0.5f) * barWidth;
            rt.anchoredPosition = new Vector2((left + right) * 0.5f, 0f);
            rt.sizeDelta = new Vector2(Mathf.Max(6f, right - left), barHeight);
        }

        public void CancelQte()
        {
            if (_isActive)
            {
                Finish(QteRating.Miss);
                return;
            }

            HideAllImmediate();
        }

        public void HideAllImmediate()
        {
            _isActive = false;
            _isShowingFeedback = false;
            _onCompleted = null;
            ResetVisualColors();
            SetPanelVisible(false);
        }

        private QteRating EvaluateRating(float pos)
        {
            if (pos >= _activePerfectMin && pos <= _activePerfectMax) return QteRating.Perfect;
            if (pos >= _activeGoodMin && pos <= _activeGoodMax) return QteRating.Good;
            return QteRating.Miss;
        }

        private void Finish(QteRating rating)
        {
            _isActive = false;

            Action<QteRating> callback = _onCompleted;
            _onCompleted = null;
            callback?.Invoke(rating);
            OnRatingEvaluated?.Invoke(rating);

            ShowRatingFeedback(rating);
        }

        private void ShowRatingFeedback(QteRating rating)
        {
            if (panelRoot == null || feedbackHoldSeconds <= 0f)
            {
                SetPanelVisible(false);
                return;
            }

            Color flashColor;
            string badge;
            Color badgeColor;

            switch (rating)
            {
                case QteRating.Perfect:
                    flashColor = new Color(0.98f, 0.78f, 0.14f, 0.96f);
                    badge = "PERFECT!  (Rank boost / -Stamina)";
                    badgeColor = new Color(1f, 0.88f, 0.25f, 1f);
                    break;
                case QteRating.Good:
                    flashColor = new Color(0.20f, 0.72f, 0.40f, 0.92f);
                    badge = "GOOD  (On-beat)";
                    badgeColor = new Color(0.55f, 1f, 0.72f, 1f);
                    break;
                default:
                    flashColor = new Color(0.82f, 0.20f, 0.22f, 0.95f);
                    badge = "MISS!  (Penalty / Lower rank)";
                    badgeColor = new Color(1f, 0.48f, 0.48f, 1f);
                    break;
            }

            if (_panelBg != null) _panelBg.color = flashColor;
            if (_cursorImg != null) _cursorImg.color = badgeColor;

            if (resultBadgeText != null)
            {
                resultBadgeText.text = badge;
                resultBadgeText.color = badgeColor;
                resultBadgeText.gameObject.SetActive(true);
            }

            _isShowingFeedback = true;
            _feedbackTimer = feedbackHoldSeconds;
            SetPanelVisible(true);
        }

        private void ResetVisualColors()
        {
            if (_panelBg != null) _panelBg.color = _defaultPanelColor;
            if (_cursorImg != null) _cursorImg.color = _defaultCursorColor;
            if (resultBadgeText != null)
            {
                resultBadgeText.text = string.Empty;
                resultBadgeText.gameObject.SetActive(false);
            }
        }

        private void UpdateCursorVisual(float normalizedPos)
        {
            if (cursorRect == null || panelRoot == null) return;

            float width = panelRoot.rect.width;
            if (width <= 1f) width = 340f;

            float x = (normalizedPos - 0.5f) * width;
            cursorRect.anchoredPosition = new Vector2(x, 0f);
        }

        private void SetPanelVisible(bool visible)
        {
            if (panelRoot != null)
                panelRoot.gameObject.SetActive(visible);
        }

        private static bool WasConfirmPressedThisFrame()
        {
            if (WasInputSystemConfirmPressed())
                return true;

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                return true;
#endif
            return false;
        }

        private static bool WasInputSystemConfirmPressed()
        {
            EnsureInputSystemReflection();
            if (_wasPressedThisFrameProp == null) return false;

            try
            {
                object kb = _kbCurrentProp?.GetValue(null);
                if (kb != null)
                {
                    object space = _spaceKeyProp?.GetValue(kb);
                    if (space != null && _wasPressedThisFrameProp.GetValue(space) is bool s && s)
                        return true;
                }

                object mouse = _mouseCurrentProp?.GetValue(null);
                if (mouse != null)
                {
                    object left = _leftButtonProp?.GetValue(mouse);
                    if (left != null && _wasPressedThisFrameProp.GetValue(left) is bool m && m)
                        return true;
                }
            }
            catch
            {
                // Bỏ qua nếu Input System không khả dụng
            }

            return false;
        }

        private static void EnsureInputSystemReflection()
        {
            if (_inputRefInit) return;
            _inputRefInit = true;

            Type kbType = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
            Type mouseType = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
            Type btnType = Type.GetType("UnityEngine.InputSystem.Controls.ButtonControl, Unity.InputSystem");
            if (kbType == null || mouseType == null || btnType == null) return;

            _kbCurrentProp = kbType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            _mouseCurrentProp = mouseType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            _spaceKeyProp = kbType.GetProperty("spaceKey", BindingFlags.Public | BindingFlags.Instance);
            _leftButtonProp = mouseType.GetProperty("leftButton", BindingFlags.Public | BindingFlags.Instance);
            _wasPressedThisFrameProp = btnType.GetProperty("wasPressedThisFrame", BindingFlags.Public | BindingFlags.Instance);
        }

        private void EnsureUi()
        {
            if (panelRoot != null && cursorRect != null)
            {
                if (_panelBg == null) _panelBg = panelRoot.GetComponent<Image>();
                if (_cursorImg == null) _cursorImg = cursorRect.GetComponent<Image>();
                ResolveZoneRefsIfNeeded();
                return;
            }
            if (_builtRuntimeUi) return;

            if (targetCanvas == null)
            {
                var canvasGo = GameObject.Find("Canvas");
                if (canvasGo != null) targetCanvas = canvasGo.GetComponent<Canvas>();
                if (targetCanvas == null) targetCanvas = FindAnyObjectByType<Canvas>();
            }
            if (targetCanvas == null) return;

            const float barWidth = 360f;
            const float barHeight = 28f;

            var rootGo = new GameObject("QteBarPanel", typeof(RectTransform));
            rootGo.transform.SetParent(targetCanvas.transform, false);
            panelRoot = rootGo.GetComponent<RectTransform>();
            panelRoot.anchorMin = new Vector2(0.5f, 0.22f);
            panelRoot.anchorMax = new Vector2(0.5f, 0.22f);
            panelRoot.pivot = new Vector2(0.5f, 0.5f);
            panelRoot.sizeDelta = new Vector2(barWidth, barHeight);

            _panelBg = rootGo.AddComponent<Image>();
            _panelBg.color = _defaultPanelColor;
            _panelBg.raycastTarget = false;

            _goodZoneRect = CreateZone(panelRoot, "GoodZone", goodMin, goodMax, new Color(0.20f, 0.62f, 0.34f, 0.75f), barWidth, barHeight);
            _perfectZoneRect = CreateZone(panelRoot, "PerfectZone", perfectMin, perfectMax, new Color(0.95f, 0.76f, 0.15f, 0.95f), barWidth, barHeight);

            var cursorGo = new GameObject("Cursor", typeof(RectTransform));
            cursorGo.transform.SetParent(panelRoot, false);
            cursorRect = cursorGo.GetComponent<RectTransform>();
            cursorRect.anchorMin = new Vector2(0.5f, 0.5f);
            cursorRect.anchorMax = new Vector2(0.5f, 0.5f);
            cursorRect.sizeDelta = new Vector2(8f, barHeight + 10f);
            _cursorImg = cursorGo.AddComponent<Image>();
            _cursorImg.color = _defaultCursorColor;
            _cursorImg.raycastTarget = false;

            var textGo = new GameObject("PromptText", typeof(RectTransform));
            textGo.transform.SetParent(panelRoot, false);
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = new Vector2(0.5f, 1f);
            textRt.anchorMax = new Vector2(0.5f, 1f);
            textRt.pivot = new Vector2(0.5f, 0f);
            textRt.anchoredPosition = new Vector2(0f, 6f);
            textRt.sizeDelta = new Vector2(520f, 28f);

            promptText = textGo.AddComponent<Text>();
            promptText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            promptText.fontSize = 16;
            promptText.alignment = TextAnchor.MiddleCenter;
            promptText.color = Color.white;
            promptText.raycastTarget = false;

            var badgeGo = new GameObject("ResultBadgeText", typeof(RectTransform));
            badgeGo.transform.SetParent(panelRoot, false);
            var badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.5f, 0f);
            badgeRt.anchorMax = new Vector2(0.5f, 0f);
            badgeRt.pivot = new Vector2(0.5f, 1f);
            badgeRt.anchoredPosition = new Vector2(0f, -8f);
            badgeRt.sizeDelta = new Vector2(520f, 30f);

            resultBadgeText = badgeGo.AddComponent<Text>();
            resultBadgeText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            resultBadgeText.fontStyle = FontStyle.Bold;
            resultBadgeText.fontSize = 17;
            resultBadgeText.alignment = TextAnchor.MiddleCenter;
            resultBadgeText.color = Color.white;
            resultBadgeText.raycastTarget = false;
            resultBadgeText.gameObject.SetActive(false);

            _builtRuntimeUi = true;
        }

        private static RectTransform CreateZone(
            RectTransform parent,
            string name,
            float minNorm,
            float maxNorm,
            Color color,
            float barWidth,
            float barHeight)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();

            ApplyZoneRect(rt, minNorm, maxNorm, barWidth, barHeight);

            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }
    }
}