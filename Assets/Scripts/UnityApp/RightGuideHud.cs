using System;
using System.Reflection;
using StardewMini.Core.Domain;
using StardewMini.Core.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp
{
    public sealed class RightGuideHud : MonoBehaviour
    {
        private const string DefaultCropId = "turnip";

        [Header("Scene References")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private GameBootstrap bootstrap;
        [SerializeField] private Sprite panelSprite;

        [Header("Layout & Toggle")]
        [SerializeField] private bool autoBuildIfMissing = true;
        [SerializeField] private bool startCollapsed = false;
        [SerializeField] private Vector2 panelSize = new Vector2(276f, 430f);
        [SerializeField] private Vector2 panelOffset = new Vector2(-12f, -72f);
        [SerializeField] private float refreshInterval = 0.25f;

        [Header("Colors (Tôn trọng Inspector nếu đã chỉnh)")]
        [SerializeField] private bool preserveInspectorColors = true;
        [SerializeField] private Color panelColor = new Color(0.14f, 0.10f, 0.07f, 0.90f);
        [SerializeField] private Color headerColor = new Color(1.00f, 0.85f, 0.36f, 1f);
        [SerializeField] private Color bodyColor = new Color(0.95f, 0.90f, 0.82f, 1f);
        [SerializeField] private Color buttonColor = new Color(0.92f, 0.72f, 0.24f, 1f);
        [SerializeField] private Color buttonTextColor = new Color(0.12f, 0.08f, 0.05f, 1f);

        [Header("UI Refs (Optional)")]
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private Text guideText;
        [SerializeField] private Button toggleButton;

        private float _timer;
        private bool _built;

        private void Awake()
        {
            EnsureBuilt();
            SetExpanded(!startCollapsed);
            RefreshGuide();
        }

        private void Update()
        {
            if (bootstrap == null) bootstrap = FindAnyObjectByType<GameBootstrap>();

            _timer += Time.unscaledDeltaTime;
            if (_timer >= refreshInterval)
            {
                _timer = 0f;
                RefreshGuide();
            }
        }

        [ContextMenu("Rebuild Right Guide HUD")]
        public void RebuildRightGuideHud()
        {
            _built = false;
            EnsureBuilt(forceCreate: true);
            RefreshGuide();
        }

        public void TogglePanel()
        {
            if (panelRoot == null) return;
            SetExpanded(!panelRoot.gameObject.activeSelf);
        }

        public void SetExpanded(bool expanded)
        {
            if (panelRoot != null)
                panelRoot.gameObject.SetActive(expanded);

            if (toggleButton != null)
            {
                var lbl = toggleButton.GetComponentInChildren<Text>(true);
                if (lbl != null)
                    lbl.text = expanded ? "Guide ×" : "Guide ?";
            }
        }

        public void RefreshGuide()
        {
            EnsureBuilt();
            if (guideText == null) return;

            var session = bootstrap?.Session;
            float mult = session?.Market?.GetMultiplier(DefaultCropId) ?? 1.0f;
            MarketTrend trend = session?.Market?.GetTrend(mult) ?? MarketTrend.Normal;

            string forecastLine = "Forecast: Locked (Unlock in Upgrades)";
            if (session?.Upgrades != null && session.Upgrades.ForecastUnlocked && session?.Market != null)
            {
                float nextMult = session.Market.GetForecastMultiplier(DefaultCropId);
                float afterMult = session.Market.GetDayAfterMultiplier(DefaultCropId);
                forecastLine = $"Forecast: x{nextMult:0.00} -> x{afterMult:0.00}";
            }

            int fertLv = ReadIntPropOrField(session?.Upgrades, "FertilizerLevel", "fertilizerLevel", 0);
            int staLv = ReadIntPropOrField(session?.Upgrades, "StaminaLevel", "staminaLevel", 0);
            int combo = session?.Rhythm?.ComboCount ?? 0;

            bool endless = session?.Rules != null && session.Rules.EndlessMode;
            int cycleLen = (session?.Rules != null && session.Rules.CycleLengthDays > 0) ? session.Rules.CycleLengthDays : 7;
            int day = Math.Max(1, session?.TimeWeather?.Day ?? 1);
            int dueDay = (((day - 1) / cycleLen) + 1) * cycleLen;

            guideText.text =
                "TURNIP RANK (QUALITY)\n" +
                "• Iridium (I): Cao nhất (QTE Perfect / bón cao)\n" +
                "• Gold (G) / Silver (S): Giá tốt, ưu tiên bán\n" +
                "• Normal (N): Mức chuẩn\n" +
                "• Poor (P): Hụt nhịp / trễ QTE (có nút bán riêng)\n\n" +
                "MARKET & FORECAST\n" +
                $"• Hiện tại: x{mult:0.00} ({trend}) | Combo: x{combo}\n" +
                $"• {forecastLine}\n" +
                "• Mẹo: Đợi Boom/x cao rồi xả hàng\n\n" +
                "QTE TIMING\n" +
                "• Bấm đúng vùng xanh/vàng để nâng rank\n" +
                "• Chạm UI sẽ chặn click vào ô đất\n\n" +
                "TIPS & QUOTA\n" +
                "• Phím 1-4: Hoe / Water / Seed / Scythe\n" +
                $"• Chu kỳ: Due D{dueDay} ({(endless ? "Endless" : "Season")})\n" +
                $"• Upgrades: STA Lv.{staLv} • Fert Lv.{fertLv}\n" +
                "• Stamina = 0 -> Ngất qua ngày (Pass Out)";
        }

        private void EnsureBuilt(bool forceCreate = false)
        {
            if (_built && !forceCreate) return;

            if (bootstrap == null) bootstrap = FindAnyObjectByType<GameBootstrap>();
            if (targetCanvas == null)
            {
                var canvasGo = GameObject.Find("Canvas");
                targetCanvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : FindAnyObjectByType<Canvas>();
            }
            if (targetCanvas == null) return;

            // Nút bật/tắt nhỏ ở góc trên-phải (không đè lên HUD chính)
            if (toggleButton == null)
            {
                Transform existingBtn = targetCanvas.transform.Find("Btn_GuideToggle");
                GameObject btnGo = existingBtn != null
                    ? existingBtn.gameObject
                    : new GameObject("Btn_GuideToggle", typeof(RectTransform), typeof(Image), typeof(Button));

                if (existingBtn == null)
                {
                    btnGo.transform.SetParent(targetCanvas.transform, false);
                    var rt = btnGo.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(1f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(-12f, -12f);
                    rt.sizeDelta = new Vector2(88f, 30f);
                }

                var img = btnGo.GetComponent<Image>() ?? btnGo.AddComponent<Image>();
                if (!preserveInspectorColors) img.color = buttonColor;

                toggleButton = btnGo.GetComponent<Button>() ?? btnGo.AddComponent<Button>();
                toggleButton.targetGraphic = img;
                toggleButton.onClick.RemoveAllListeners();
                toggleButton.onClick.AddListener(TogglePanel);

                Transform lblTr = btnGo.transform.Find("Label");
                GameObject lblGo = lblTr != null ? lblTr.gameObject : new GameObject("Label", typeof(RectTransform), typeof(Text));
                if (lblTr == null)
                {
                    lblGo.transform.SetParent(btnGo.transform, false);
                    var lrt = lblGo.GetComponent<RectTransform>();
                    lrt.anchorMin = Vector2.zero;
                    lrt.anchorMax = Vector2.one;
                    lrt.offsetMin = Vector2.zero;
                    lrt.offsetMax = Vector2.zero;
                }

                var txt = lblGo.GetComponent<Text>() ?? lblGo.AddComponent<Text>();
                if (txt.font == null)
                    txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                txt.fontSize = 13;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.raycastTarget = false;
                if (!preserveInspectorColors) txt.color = buttonTextColor;
                txt.text = "Guide ×";
            }

            if (panelRoot == null)
            {
                Transform existingPanel = targetCanvas.transform.Find("RightGuideHudPanel");
                if (existingPanel != null && !forceCreate)
                {
                    panelRoot = existingPanel as RectTransform;
                }
                else if (autoBuildIfMissing || forceCreate)
                {
                    var go = new GameObject("RightGuideHudPanel", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(targetCanvas.transform, false);
                    panelRoot = go.GetComponent<RectTransform>();
                    panelRoot.anchorMin = new Vector2(1f, 1f);
                    panelRoot.anchorMax = new Vector2(1f, 1f);
                    panelRoot.pivot = new Vector2(1f, 1f);
                    panelRoot.anchoredPosition = panelOffset;
                    panelRoot.sizeDelta = panelSize;
                }
            }

            if (panelRoot == null) return;

            var bg = panelRoot.GetComponent<Image>() ?? panelRoot.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            if (panelSprite != null)
            {
                bg.sprite = panelSprite;
                bg.type = HasValidNineSliceBorder(panelSprite) ? Image.Type.Sliced : Image.Type.Simple;
                if (!preserveInspectorColors) bg.color = Color.white;
            }
            else if (!preserveInspectorColors)
            {
                bg.color = panelColor;
            }

            if (guideText == null)
            {
                Transform existingTxt = panelRoot.Find("Txt_GuideBody");
                GameObject txtGo = existingTxt != null
                    ? existingTxt.gameObject
                    : new GameObject("Txt_GuideBody", typeof(RectTransform), typeof(Text));

                if (existingTxt == null)
                {
                    txtGo.transform.SetParent(panelRoot, false);
                    var rt = txtGo.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.offsetMin = new Vector2(12f, 12f);
                    rt.offsetMax = new Vector2(-12f, -12f);
                }

                guideText = txtGo.GetComponent<Text>() ?? txtGo.AddComponent<Text>();
                if (guideText.font == null)
                    guideText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                guideText.fontSize = 12;
                guideText.lineSpacing = 1.15f;
                guideText.alignment = TextAnchor.UpperLeft;
                guideText.horizontalOverflow = HorizontalWrapMode.Wrap;// XÓA dòng này
                guideText.verticalOverflow = VerticalWrapMode.Overflow;
                guideText.raycastTarget = false;
                if (!preserveInspectorColors) guideText.color = bodyColor;
            }

            _built = true;
        }

        private static bool HasValidNineSliceBorder(Sprite sprite)
        {
            if (sprite == null) return false;
            Vector4 b = sprite.border;
            return b != Vector4.zero && (b.x + b.z) < sprite.rect.width && (b.y + b.w) < sprite.rect.height;
        }

        private static int ReadIntPropOrField(object obj, string propName, string fieldName, int fallback)
        {
            if (obj == null) return fallback;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null && p.PropertyType == typeof(int)) return (int)p.GetValue(obj);
            FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(int)) return (int)f.GetValue(obj);
            return fallback;
        }
    }
}