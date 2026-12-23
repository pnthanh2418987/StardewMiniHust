using System;
using System.Reflection;
using StardewMini.Core.Domain;
using StardewMini.Core.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp
{
    public sealed class GameHudView : MonoBehaviour
    {
        private const string DefaultCropId = "turnip";
        private static readonly string[] ToolNames = { "Hoe", "WateringCan", "SeedPlanter", "Scythe" };
        private static readonly CropQuality[] SellOrder =
        {
            CropQuality.Iridium,
            CropQuality.Gold,
            CropQuality.Silver,
            CropQuality.Normal,
            CropQuality.Poor
        };

        [Header("Auto Integration")]
        [SerializeField] private bool autoWireOnBind = false;
        [SerializeField] private bool hideLegacyStatusWhenCompactWired = false;
        [SerializeField] private bool preserveInspectorVisuals = true;

        [Header("Core Texts & Panels")]
        [SerializeField] private Text statusText;
        [SerializeField] private bool showDetailedCropBreakdown = true;
        [SerializeField] private GameObject endGamePanel;
        [SerializeField] private Text endGameText;

        [Header("Compact Cozy HUD Slots (Optional)")]
        [SerializeField] private Text dayWeatherText;
        [SerializeField] private Text goldQuotaText;
        [SerializeField] private Text marketText;
        [SerializeField] private Text bestScoreText;
        [SerializeField] private Text quotaCompactText;
        [SerializeField] private Text equippedToolLabel;
        [SerializeField] private Image staminaFillImage;
        [SerializeField] private Image quotaFillImage;
        [SerializeField] private Image hudFrameImage;
        [SerializeField] private Sprite woodFrameSprite;

        [Header("Icons & Turnip Harvest HUD")]
        [SerializeField] private Image goldIconImage;
        [SerializeField] private Sprite goldIconSprite;
        [SerializeField] private GameObject turnipHarvestPanel;
        [SerializeField] private Image turnipIconImage;
        [SerializeField] private Sprite turnipIconSprite;
        [SerializeField] private Text turnipHarvestSummaryText;
        [SerializeField] private Text turnipQualityBreakdownText;

        [Header("Segmented Bars (Optional - ưu tiên nếu đã gán)")]
        [SerializeField] private SegmentedHudBar staminaSegmentedBar;
        [SerializeField] private SegmentedHudBar quotaSegmentedBar;

        [Header("Text Colors (Chỉ áp khi tắt Preserve Inspector Visuals)")]
        [SerializeField] private bool lockInspectorColors = true;
        [SerializeField] private bool applyDarkHudTextColors = false;
        [SerializeField] private Color hudTextColor = new Color(0.10f, 0.07f, 0.05f, 1f);
        [SerializeField] private Color toolbarLabelColor = new Color(0.10f, 0.07f, 0.05f, 1f);

        [Header("Toolbar (1-4)")]
        [SerializeField] private Image[] toolSlotImages; // 0: Hoe, 1: WateringCan, 2: SeedPlanter, 3: Scythe
        [SerializeField] private Image[] toolSlotIcons;
        [SerializeField] private Sprite[] toolIconSprites;
        [SerializeField] private bool alwaysUpdateSelectionVisuals = true;
        [SerializeField] private Sprite normalSlotSprite;
        [SerializeField] private Sprite activeSlotSprite;
        [SerializeField] private Color normalSlotColor = new Color(0.91f, 0.80f, 0.63f, 0.96f);
        [SerializeField] private Color activeSlotColor = new Color(1.00f, 0.92f, 0.72f, 1.00f);
        [SerializeField] private Color staminaFullColor = new Color(0.28f, 0.68f, 0.31f, 1f);
        [SerializeField] private Color staminaLowColor = new Color(0.86f, 0.33f, 0.24f, 1f);

        [Header("Action Buttons (Optional State Sync)")]
        [SerializeField] private int turnipSeedPrice = 10;
        [SerializeField] private Button buyTurnipButton;
        [SerializeField] private Button sellTurnipButton;
        [SerializeField] private Button sellPoorButton;
        [SerializeField] private Button sleepButton;
        [SerializeField] private Button upgradeStaminaButton;
        [SerializeField] private Button upgradeFertilizerButton;
        [SerializeField] private Button unlockForecastButton;

        private GameSession _session;
        private GameBootstrap _bootstrap;
        private EndlessHighScoreTracker _highScoreTracker;

        public void Bind(GameSession session, GameBootstrap bootstrap)
        {
            _session = session;
            _bootstrap = bootstrap;
            _highScoreTracker = FindAnyObjectByType<EndlessHighScoreTracker>();

            if (autoWireOnBind || (dayWeatherText == null && goldQuotaText == null && marketText == null))
                AutoWireCozyHudSlots();

            if (!preserveInspectorVisuals)
            {
                ApplyCozyFrameSprites();
                ApplyHudIcons();
                ApplyToolIcons();
                ApplyHudTextColors();
            }
            else
            {
                FillMissingIconsOnly();
            }

            Refresh(session);
        }

        [ContextMenu("Auto Wire Cozy HUD Slots")]
        public void AutoWireCozyHudSlots()
        {
            Transform root = GetComponentInParent<Canvas>()?.transform ?? transform;

            if (dayWeatherText == null)
                dayWeatherText = FindInChildren<Text>(root, "Txt_DayWeather");
            if (goldQuotaText == null)
                goldQuotaText = FindInChildren<Text>(root, "Txt_GoldQuota");
            if (marketText == null)
                marketText = FindInChildren<Text>(root, "Txt_Market");
            if (bestScoreText == null)
                bestScoreText = FindInChildren<Text>(root, "Txt_BestScore");
            if (quotaCompactText == null)
                quotaCompactText = FindInChildren<Text>(root, "Txt_QuotaCompact");
            if (equippedToolLabel == null)
                equippedToolLabel = FindInChildren<Text>(root, "Txt_EquippedTool");

            if (goldIconImage == null)
                goldIconImage = FindInChildren<Image>(root, "Icon_Gold");
            if (turnipHarvestPanel == null)
                turnipHarvestPanel = FindInChildren<Transform>(root, "TurnipHarvestHud")?.gameObject;
            if (turnipIconImage == null)
                turnipIconImage = FindInChildren<Image>(root, "Icon_Turnip");
            if (turnipHarvestSummaryText == null)
                turnipHarvestSummaryText = FindInChildren<Text>(root, "Txt_TurnipSummary");
            if (turnipQualityBreakdownText == null)
                turnipQualityBreakdownText = FindInChildren<Text>(root, "Txt_TurnipBreakdown");

            if (staminaSegmentedBar == null)
                staminaSegmentedBar = FindInChildren<SegmentedHudBar>(root, "StaminaBar_Segmented");
            if (quotaSegmentedBar == null)
                quotaSegmentedBar = FindInChildren<SegmentedHudBar>(root, "QuotaBar_Segmented");

            if (buyTurnipButton == null)
                buyTurnipButton = FindInChildren<Button>(root, "Btn_BuyTurnip");
            if (sellTurnipButton == null)
                sellTurnipButton = FindInChildren<Button>(root, "Btn_SellTurnip");
            if (sellPoorButton == null)
                sellPoorButton = FindInChildren<Button>(root, "Btn_SellPoor");
            if (sleepButton == null)
                sleepButton = FindInChildren<Button>(root, "Btn_Sleep");

            if (hideLegacyStatusWhenCompactWired && statusText != null && dayWeatherText != null)
            {
                statusText.gameObject.SetActive(false);
            }
        }

        private static T FindInChildren<T>(Transform root, string exactName) where T : Component
        {
            if (root == null) return null;
            T[] items = root.GetComponentsInChildren<T>(true);
            foreach (T item in items)
            {
                if (item != null && string.Equals(item.gameObject.name, exactName, StringComparison.OrdinalIgnoreCase))
                    return item;
            }
            return null;
        }

        public void Refresh(GameSession session)
        {
            if (session == null) return;
            _session = session;

            if (_highScoreTracker == null)
                _highScoreTracker = FindAnyObjectByType<EndlessHighScoreTracker>();

            TimeWeatherSystem tw = session.TimeWeather;
            Farmer farmer = session.Farmer;
            string equippedTool = farmer?.EquippedTool?.ToolName ?? "None";

            bool isEndless = session.Rules != null && session.Rules.EndlessMode;
            int cycleLen = (session.Rules != null && session.Rules.CycleLengthDays > 0)
                ? session.Rules.CycleLengthDays
                : 7;

            int dayNow = Math.Max(1, tw?.Day ?? 1);
            int deadlineDay = (((dayNow - 1) / cycleLen) + 1) * cycleLen;
            int daysLeft = Math.Max(0, deadlineDay - dayNow);

            int targetGold = ComputeTargetGold(session, tw, isEndless);

            RefreshTexts(session, tw, farmer, equippedTool, isEndless, dayNow, deadlineDay, daysLeft, targetGold);
            RefreshGauges(farmer, targetGold);
            RefreshToolLabel(equippedTool);
            RefreshToolbar(equippedTool);
            RefreshButtons(session, farmer);
            RefreshEndGamePanel(session, tw, farmer);

            if (!preserveInspectorVisuals)
            {
                ApplyHudIcons();
                ApplyHudTextColors();
            }
        }

        private void EnsureHudTextVisible(Text txt)
        {
            if (txt == null) return;
            if (!txt.gameObject.activeSelf) txt.gameObject.SetActive(true);
            if (!txt.enabled) txt.enabled = true;

            if (txt.font == null)
            {
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                    ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            Color c = txt.color;
            if (c.a <= 0.05f)
            {
                txt.color = new Color(hudTextColor.r, hudTextColor.g, hudTextColor.b, 1f);
            }
        }

        private void FillMissingIconsOnly()
        {
            if (goldIconImage != null && goldIconImage.sprite == null && goldIconSprite != null)
                goldIconImage.sprite = goldIconSprite;

            if (turnipIconImage != null && turnipIconImage.sprite == null && turnipIconSprite != null)
                turnipIconImage.sprite = turnipIconSprite;

            if (toolSlotIcons != null && toolIconSprites != null)
            {
                for (int i = 0; i < toolSlotIcons.Length && i < toolIconSprites.Length; i++)
                {
                    Image icon = toolSlotIcons[i];
                    if (icon == null) continue;
                    icon.enabled = true;
                    if (!icon.gameObject.activeSelf) icon.gameObject.SetActive(true);
                    if (icon.sprite == null && toolIconSprites[i] != null)
                        icon.sprite = toolIconSprites[i];
                    icon.preserveAspect = true;
                }
            }
        }

        private void ApplyHudIcons()
        {
            if (goldIconImage != null && goldIconSprite != null)
            {
                goldIconImage.sprite = goldIconSprite;
                goldIconImage.preserveAspect = true;
                goldIconImage.color = Color.white;
            }

            if (turnipIconImage != null && turnipIconSprite != null)
            {
                turnipIconImage.sprite = turnipIconSprite;
                turnipIconImage.preserveAspect = true;
                turnipIconImage.color = Color.white;
            }
        }

        private void ApplyHudTextColors()
        {
            if (lockInspectorColors || !applyDarkHudTextColors) return;

            Text[] hudTexts =
            {
                statusText,
                dayWeatherText,
                goldQuotaText,
                marketText,
                bestScoreText,
                quotaCompactText,
                turnipHarvestSummaryText,
                turnipQualityBreakdownText
            };

            foreach (Text txt in hudTexts)
            {
                if (txt != null)
                    txt.color = hudTextColor;
            }

            if (equippedToolLabel != null)
                equippedToolLabel.color = toolbarLabelColor;

            if (toolSlotImages != null)
            {
                foreach (Image slot in toolSlotImages)
                {
                    if (slot == null) continue;
                    Text slotLabel = slot.GetComponentInChildren<Text>(true);
                    if (slotLabel != null)
                        slotLabel.color = toolbarLabelColor;
                }
            }
        }

        private static int ComputeTargetGold(GameSession session, TimeWeatherSystem tw, bool isEndless)
        {
            if (tw == null || session.CurrentSeason == null || session.Rules == null)
                return 0;

            return isEndless
                ? session.Rules.GetCurrentQuotaGold(tw.Day, session.CurrentSeason)
                : session.CurrentSeason.GoalGold;
        }

        private void RefreshTexts(
            GameSession session,
            TimeWeatherSystem tw,
            Farmer farmer,
            string equippedTool,
            bool isEndless,
            int dayNow,
            int deadlineDay,
            int daysLeft,
            int targetGold)
        {
            if (tw == null || farmer == null || session.CurrentSeason == null) return;

            EnsureHudTextVisible(dayWeatherText);
            EnsureHudTextVisible(goldQuotaText);
            EnsureHudTextVisible(marketText);
            EnsureHudTextVisible(bestScoreText);
            EnsureHudTextVisible(quotaCompactText);

            int seeds = farmer.Inventory?.GetCount(ShopSystem.GetSeedItemId(DefaultCropId)) ?? 0;
            int legacyCrops = farmer.Inventory?.GetCount(DefaultCropId) ?? 0;
            int qPoor = farmer.Inventory?.GetCount(CropQuality.Poor.ToInventoryKey(DefaultCropId)) ?? 0;
            int qNormal = farmer.Inventory?.GetCount(CropQuality.Normal.ToInventoryKey(DefaultCropId)) ?? 0;
            int qSilver = farmer.Inventory?.GetCount(CropQuality.Silver.ToInventoryKey(DefaultCropId)) ?? 0;
            int qGold = farmer.Inventory?.GetCount(CropQuality.Gold.ToInventoryKey(DefaultCropId)) ?? 0;
            int qIridium = farmer.Inventory?.GetCount(CropQuality.Iridium.ToInventoryKey(DefaultCropId)) ?? 0;
            int totalHarvest = CountAllHarvest(farmer, DefaultCropId);

            float marketMult = session.Market?.GetMultiplier(DefaultCropId) ?? 1.0f;
            MarketTrend trend = session.Market?.GetTrend(marketMult) ?? MarketTrend.Normal;
            int combo = session.Rhythm?.ComboCount ?? 0;

            string forecastPart = string.Empty;
            if (session.Upgrades != null && session.Upgrades.ForecastUnlocked && session.Market != null)
            {
                float nextMult = session.Market.GetForecastMultiplier(DefaultCropId);
                float afterMult = session.Market.GetDayAfterMultiplier(DefaultCropId);
                forecastPart = $" | Next: x{nextMult:0.00} -> x{afterMult:0.00}";
            }

            string dayPart = isEndless
                ? $"Day {tw.Day} (Due D{deadlineDay}, {daysLeft}d left)"
                : $"Day {tw.Day}/{session.CurrentSeason.MaxDays}";

            string goldLabel = isEndless
                ? $"Gold: {farmer.Gold}/{targetGold} (M{session.MilestonesCleared})"
                : $"Gold: {farmer.Gold}/{targetGold}";

            string bestLine = string.Empty;
            int bestG = farmer.Gold;
            int bestD = dayNow;
            int bestC = combo;

            if (isEndless && _highScoreTracker != null)
            {
                var rec = _highScoreTracker.Record;
                bestG = Math.Max(rec.bestGold, bestG);
                bestD = Math.Max(rec.bestDay, bestD);
                bestC = Math.Max(rec.bestCombo, bestC);
                bestLine = $"\nBest -> Gold: {bestG} | Day: {bestD} | Combo: x{bestC}";
            }

            if (statusText != null && statusText.gameObject.activeSelf)
            {
                string line3 = showDetailedCropBreakdown
                    ? $"Tool: {equippedTool} | Seed: {seeds} | Crop(L/P/N/S/G/I): {legacyCrops}/{qPoor}/{qNormal}/{qSilver}/{qGold}/{qIridium} | Mkt: x{marketMult:0.00} ({trend}){forecastPart}"
                    : $"Tool: {equippedTool} | Seed: {seeds} | Crops: {totalHarvest} | Mkt: x{marketMult:0.00} ({trend}){forecastPart}";

                statusText.text =
                    $"{dayPart} | {tw.FormattedTime} | {tw.CurrentWeather} | Combo x{combo}\n" +
                    $"{goldLabel} | Stamina: {farmer.Stamina}/{farmer.MaxStamina} | State: {session.State}\n" +
                    line3 +
                    bestLine;
            }

            if (dayWeatherText != null)
                dayWeatherText.text = $"{dayPart} • {tw.FormattedTime} • {tw.CurrentWeather} • x{combo}";

            if (goldQuotaText != null)
            {
                string goldBody = goldIconImage != null
                    ? (isEndless ? $"{farmer.Gold}/{targetGold} (M{session.MilestonesCleared})" : $"{farmer.Gold}/{targetGold}")
                    : goldLabel;
                goldQuotaText.text = $"{goldBody} • STA {farmer.Stamina}/{farmer.MaxStamina}";
            }

            if (marketText != null)
                marketText.text = $"Seed {seeds} • Mkt x{marketMult:0.00} ({trend}){forecastPart}";

            if (bestScoreText != null)
                bestScoreText.text = isEndless ? $"Best {bestG}g / D{bestD} / x{bestC}" : string.Empty;

            if (quotaCompactText != null)
            {
                quotaCompactText.text = isEndless
                    ? $"D{tw.Day} • Due D{deadlineDay} ({daysLeft}d)\n{farmer.Gold} / {targetGold} G"
                    : $"D{tw.Day}/{session.CurrentSeason.MaxDays}\n{farmer.Gold} / {targetGold} G";
            }

            if (turnipHarvestSummaryText != null)
                turnipHarvestSummaryText.text = $"Turnip: {totalHarvest}";

            if (turnipQualityBreakdownText != null)
            {
                turnipQualityBreakdownText.text = legacyCrops > 0
                    ? $"I:{qIridium} G:{qGold} S:{qSilver} N:{qNormal} P:{qPoor} L:{legacyCrops}"
                    : $"I:{qIridium} G:{qGold} S:{qSilver} N:{qNormal} P:{qPoor}";
            }
        }

        private void ApplyCozyFrameSprites()
        {
            if (hudFrameImage != null && woodFrameSprite != null)
            {
                hudFrameImage.sprite = woodFrameSprite;
                hudFrameImage.type = HasValidNineSliceBorder(woodFrameSprite) ? Image.Type.Sliced : Image.Type.Simple;
            }
        }

        private static bool HasValidNineSliceBorder(Sprite sprite)
        {
            if (sprite == null) return false;
            Vector4 b = sprite.border;
            return (b.x + b.z) < sprite.rect.width && (b.y + b.w) < sprite.rect.height && b != Vector4.zero;
        }

        private void ApplyToolIcons()
        {
            if (toolSlotIcons == null || toolIconSprites == null) return;
            for (int i = 0; i < toolSlotIcons.Length && i < toolIconSprites.Length; i++)
            {
                Image icon = toolSlotIcons[i];
                if (icon == null) continue;
                icon.enabled = true;
                if (!icon.gameObject.activeSelf) icon.gameObject.SetActive(true);
                if (toolIconSprites[i] != null)
                {
                    icon.sprite = toolIconSprites[i];
                    icon.preserveAspect = true;
                }
            }
        }

        private void RefreshGauges(Farmer farmer, int targetGold)
        {
            if (farmer == null) return;

            int stamina = farmer.Stamina;
            int maxStamina = Mathf.Max(1, farmer.MaxStamina);

            if (staminaSegmentedBar != null)
            {
                staminaSegmentedBar.SetDiscreteValue(stamina, maxStamina);
            }
            else if (staminaFillImage != null)
            {
                float ratio = Mathf.Clamp01((float)stamina / maxStamina);
                staminaFillImage.fillAmount = ratio;
                if (!preserveInspectorVisuals)
                    staminaFillImage.color = Color.Lerp(staminaLowColor, staminaFullColor, ratio);
            }

            float quotaRatio = targetGold > 0
                ? Mathf.Clamp01((float)farmer.Gold / targetGold)
                : 1f;

            if (quotaSegmentedBar != null)
            {
                quotaSegmentedBar.SetNormalized(quotaRatio);
            }
            else if (quotaFillImage != null)
            {
                quotaFillImage.fillAmount = quotaRatio;
            }
        }

        private void RefreshToolLabel(string currentTool)
        {
            if (equippedToolLabel == null) return;

            equippedToolLabel.text = currentTool switch
            {
                "Hoe" => "IRON HOE",
                "WateringCan" => "WATERING CAN",
                "SeedPlanter" => "TURNIP SEEDS",
                "Scythe" => "SCYTHE",
                _ => currentTool.ToUpperInvariant()
            };
        }

        private void RefreshToolbar(string currentTool)
        {
            if (toolSlotIcons != null)
            {
                for (int i = 0; i < toolSlotIcons.Length; i++)
                {
                    Image icon = toolSlotIcons[i];
                    if (icon == null) continue;
                    icon.enabled = true;
                    if (!icon.gameObject.activeSelf) icon.gameObject.SetActive(true);
                    if (toolIconSprites != null && i < toolIconSprites.Length && icon.sprite == null && toolIconSprites[i] != null)
                        icon.sprite = toolIconSprites[i];
                    icon.preserveAspect = true;
                }
            }

            if (toolSlotImages == null || toolSlotImages.Length == 0) return;

            bool updateVisuals = alwaysUpdateSelectionVisuals || !preserveInspectorVisuals;
            if (!updateVisuals) return;

            for (int i = 0; i < toolSlotImages.Length && i < ToolNames.Length; i++)
            {
                Image slot = toolSlotImages[i];
                if (slot == null) continue;

                bool isSelected = string.Equals(currentTool, ToolNames[i], StringComparison.OrdinalIgnoreCase);

                Sprite targetSprite = isSelected ? activeSlotSprite : normalSlotSprite;
                if (targetSprite != null)
                {
                    slot.sprite = targetSprite;
                    slot.type = HasValidNineSliceBorder(targetSprite) ? Image.Type.Sliced : Image.Type.Simple;
                }

                Color targetColor = isSelected ? activeSlotColor : normalSlotColor;
                if (targetColor.a > 0.01f)
                    slot.color = targetColor;
            }
        }

        private void RefreshButtons(GameSession session, Farmer farmer)
        {
            bool isPlaying = session.State == GameState.Playing && farmer != null;
            int seedPrice = ResolveSeedPrice(session);

            if (buyTurnipButton != null)
                buyTurnipButton.interactable = isPlaying && farmer.Gold >= seedPrice;

            if (sellTurnipButton != null)
                sellTurnipButton.interactable = isPlaying && CountAllHarvest(farmer, DefaultCropId) > 0;

            if (sellPoorButton != null)
            {
                int poorCount = farmer?.Inventory?.GetCount(CropQuality.Poor.ToInventoryKey(DefaultCropId)) ?? 0;
                sellPoorButton.interactable = isPlaying && poorCount > 0;
            }

            if (sleepButton != null)
                sleepButton.interactable = isPlaying;

            if (upgradeStaminaButton != null)
                upgradeStaminaButton.interactable = isPlaying && session.Upgrades != null;

            if (upgradeFertilizerButton != null)
                upgradeFertilizerButton.interactable = isPlaying && session.Upgrades != null;

            if (unlockForecastButton != null)
                unlockForecastButton.interactable = isPlaying && session.Upgrades != null && !session.Upgrades.ForecastUnlocked;
        }

        private int ResolveSeedPrice(GameSession session)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;

            Type shopType = typeof(ShopSystem);
            foreach (string name in new[] { "GetSeedCost", "SeedCost", "DefaultSeedPrice", "TurnipSeedPrice" })
            {
                MethodInfo m = shopType.GetMethod(name, flags, null, new[] { typeof(string) }, null);
                if (m != null && m.IsStatic && m.Invoke(null, new object[] { DefaultCropId }) is int costFromMethod && costFromMethod > 0)
                    return costFromMethod;

                FieldInfo f = shopType.GetField(name, BindingFlags.Public | BindingFlags.Static);
                if (f != null && f.FieldType == typeof(int))
                    return Math.Max(0, (int)f.GetValue(null));

                PropertyInfo p = shopType.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
                if (p != null && p.PropertyType == typeof(int))
                    return Math.Max(0, (int)p.GetValue(null));
            }

            if (session?.Market != null)
            {
                MethodInfo m = session.Market.GetType().GetMethod("GetSeedPrice", new[] { typeof(string) });
                if (m != null && m.Invoke(session.Market, new object[] { DefaultCropId }) is int marketCost && marketCost > 0)
                    return marketCost;
            }

            return Math.Max(0, turnipSeedPrice);
        }

        private void RefreshEndGamePanel(GameSession session, TimeWeatherSystem tw, Farmer farmer)
        {
            if (endGamePanel == null) return;

            bool isEnded = session.State == GameState.Victory || session.State == GameState.GameOver;
            endGamePanel.SetActive(isEnded);

            if (!isEnded || endGameText == null) return;

            int totalHarvest = CountAllHarvest(farmer, DefaultCropId);
            int day = tw?.Day ?? 0;
            int gold = farmer?.Gold ?? 0;

            endGameText.text = session.State == GameState.Victory
                ? $"VICTORY!\nDay {day} | Gold: {gold} | Harvested: {totalHarvest}"
                : $"GAME OVER ({BuildGameOverReason(session)})\nDay {day} | Gold: {gold} | Harvested: {totalHarvest}";
        }

        private static string BuildGameOverReason(GameSession session)
        {
            if (session?.Rules == null || session.TimeWeather == null || session.Farmer == null)
                return "Ended";

            if (session.Rules.EndlessMode)
            {
                int cycleLen = Math.Max(1, session.Rules.CycleLengthDays);
                int day = session.TimeWeather.Day;
                if (day > cycleLen && (day - 1) % cycleLen == 0)
                {
                    int requiredQuota = session.Rules.GetCurrentQuotaGold(day - 1, session.CurrentSeason);
                    if (session.Farmer.Gold < requiredQuota)
                        return $"Quota {session.Farmer.Gold}/{requiredQuota}";
                }
            }

            if (session.Grid != null && session.CropFactory != null &&
                session.Rules.IsSoftBankrupt(session.Farmer, session.Grid, session.CropFactory))
            {
                return "Bankrupt";
            }

            return "Time Over";
        }

        public void OnClickSelectTool(int toolIndex)
        {
            if (_session == null || _session.State != GameState.Playing) return;
            if (toolIndex < 0 || toolIndex >= ToolNames.Length) return;

            var farmer = _session.Farmer;
            if (farmer != null)
            {
                var method = farmer.GetType().GetMethod("EquipTool", new[] { typeof(string) });
                method?.Invoke(farmer, new object[] { ToolNames[toolIndex] });
            }

            Refresh(_session);
        }

        public void OnClickBuyTurnip()
        {
            if (_session == null || _session.State != GameState.Playing) return;
            _session.BuySeed(DefaultCropId, 1);
            Refresh(_session);
        }

        public void OnClickSellTurnip()
        {
            if (_session == null || _session.State != GameState.Playing || _session.Farmer?.Inventory == null) return;

            bool sold = false;
            foreach (CropQuality q in SellOrder)
            {
                if (_session.Farmer.Inventory.GetCount(q.ToInventoryKey(DefaultCropId)) > 0)
                {
                    sold = _session.SellCropWithQuality(DefaultCropId, q, 1);
                    break;
                }
            }

            if (!sold && _session.Farmer.Inventory.GetCount(DefaultCropId) > 0)
            {
                _session.SellCrop(DefaultCropId, 1);
            }

            Refresh(_session);
        }

        public void OnClickSellPoor()
        {
            if (_session == null || _session.State != GameState.Playing || _session.Farmer?.Inventory == null) return;
            if (_session.Farmer.Inventory.GetCount(CropQuality.Poor.ToInventoryKey(DefaultCropId)) > 0)
            {
                _session.SellCropWithQuality(DefaultCropId, CropQuality.Poor, 1);
                Refresh(_session);
            }
        }

        public void OnClickUpgradeStamina()
        {
            if (_session == null || _session.State != GameState.Playing || _session.Upgrades == null) return;
            if (_session.Upgrades.TryUpgradeStamina(_session.Farmer))
                Refresh(_session);
        }

        public void OnClickUpgradeFertilizer()
        {
            if (_session == null || _session.State != GameState.Playing || _session.Upgrades == null) return;
            if (_session.Upgrades.TryUpgradeFertilizer(_session.Farmer))
                Refresh(_session);
        }

        public void OnClickUnlockForecast()
        {
            if (_session == null || _session.State != GameState.Playing || _session.Upgrades == null) return;
            if (_session.Upgrades.TryUnlockForecast(_session.Farmer))
                Refresh(_session);
        }

        public void OnClickSleep() => _bootstrap?.SleepNextDay();
        public void OnClickSave() => _bootstrap?.SaveGame();
        public void OnClickLoad() => _bootstrap?.LoadGame();
        public void OnClickRestart() => _bootstrap?.StartNewGame();

        private static int CountAllHarvest(Farmer farmer, string cropId)
        {
            if (farmer?.Inventory == null) return 0;
            int sum = farmer.Inventory.GetCount(cropId);
            foreach (CropQuality q in Enum.GetValues(typeof(CropQuality)))
            {
                sum += farmer.Inventory.GetCount(q.ToInventoryKey(cropId));
            }
            return sum;
        }
    }
}