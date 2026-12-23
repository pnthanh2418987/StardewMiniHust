using System;
using System.Reflection;
using StardewMini.Core.Domain;
using StardewMini.Core.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp
{
    public sealed class StardewHudUpgradeBinder : MonoBehaviour
    {
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private GameBootstrap bootstrap;
        [SerializeField] private GameHudView hudView;

        private RectTransform _topBackdrop;
        private RectTransform _upgradeBar;
        private Text _upgradeStatusText;
        private bool _built;

        private void Awake()
        {
            EnsureBuilt();
        }

        private void LateUpdate()
        {
            EnsureBuilt();
            SyncLayoutAndState();
        }

        private void EnsureBuilt()
        {
            if (_built) return;

            if (bootstrap == null) bootstrap = FindAnyObjectByType<GameBootstrap>();
            if (hudView == null) hudView = FindAnyObjectByType<GameHudView>();
            if (targetCanvas == null)
            {
                var canvasGo = GameObject.Find("Canvas");
                targetCanvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : FindAnyObjectByType<Canvas>();
            }
            if (targetCanvas == null) return;

            // 1. Nền mờ sau cụm HUD trên cùng
            var bgGo = new GameObject("HudTopBackdrop", typeof(RectTransform));
            bgGo.transform.SetParent(targetCanvas.transform, false);
            _topBackdrop = bgGo.GetComponent<RectTransform>();
            _topBackdrop.anchorMin = new Vector2(0f, 1f);
            _topBackdrop.anchorMax = new Vector2(1f, 1f);
            _topBackdrop.pivot = new Vector2(0.5f, 1f);
            _topBackdrop.anchoredPosition = Vector2.zero;
            _topBackdrop.sizeDelta = new Vector2(0f, 118f);

            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.05f, 0.07f, 0.10f, 0.78f);
            bgImg.raycastTarget = false;

            // Đẩy backdrop xuống dưới các Text/Button hiện có của HUD
            int statusIndex = FindSiblingIndexByName(targetCanvas.transform, "StatusText");
            _topBackdrop.SetSiblingIndex(statusIndex >= 0 ? statusIndex : 0);

            // 2. Thanh 4 nút kinh tế & nâng cấp ở góc phải trên
            var barGo = new GameObject("UpgradeQuickBar", typeof(RectTransform));
            barGo.transform.SetParent(targetCanvas.transform, false);
            _upgradeBar = barGo.GetComponent<RectTransform>();
            _upgradeBar.anchorMin = new Vector2(1f, 1f);
            _upgradeBar.anchorMax = new Vector2(1f, 1f);
            _upgradeBar.pivot = new Vector2(1f, 1f);
            _upgradeBar.anchoredPosition = new Vector2(-14f, -12f);
            _upgradeBar.sizeDelta = new Vector2(456f, 92f);

            var barBg = barGo.AddComponent<Image>();
            barBg.color = new Color(0.09f, 0.11f, 0.15f, 0.88f);
            barBg.raycastTarget = true;

            CreateButton(_upgradeBar, "SellPoorBtn", "Sell Poor", new Vector2(-344f, -24f), new Vector2(104f, 32f), OnClickSellPoor);
            CreateButton(_upgradeBar, "UpStaminaBtn", "+Max Stam", new Vector2(-232f, -24f), new Vector2(104f, 32f), OnClickUpgradeStamina);
            CreateButton(_upgradeBar, "UpFertBtn", "+Fertilizer", new Vector2(-120f, -24f), new Vector2(104f, 32f), OnClickUpgradeFertilizer);
            CreateButton(_upgradeBar, "ForecastBtn", "Forecast", new Vector2(-8f, -24f), new Vector2(104f, 32f), OnClickUnlockForecast);

            var infoGo = new GameObject("UpgradeInfoText", typeof(RectTransform));
            infoGo.transform.SetParent(_upgradeBar, false);
            var infoRt = infoGo.GetComponent<RectTransform>();
            infoRt.anchorMin = new Vector2(0f, 0f);
            infoRt.anchorMax = new Vector2(1f, 0f);
            infoRt.pivot = new Vector2(0.5f, 0f);
            infoRt.anchoredPosition = new Vector2(0f, 6f);
            infoRt.sizeDelta = new Vector2(-16f, 26f);

            _upgradeStatusText = infoGo.AddComponent<Text>();
            _upgradeStatusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _upgradeStatusText.fontSize = 13;
            _upgradeStatusText.alignment = TextAnchor.MiddleLeft;
            _upgradeStatusText.color = new Color(0.95f, 0.96f, 0.82f, 1f);
            _upgradeStatusText.raycastTarget = false;

            _built = true;
        }

        private void SyncLayoutAndState()
        {
            if (targetCanvas == null) return;

            var session = bootstrap?.Session;
            bool isPlaying = session == null || session.State == GameState.Playing;

            for (int i = 1; i <= 4; i++)
            {
                var slot = targetCanvas.transform.Find($"ToolSlot_{i}");
                if (slot != null && isPlaying)
                {
                    slot.SetAsLastSibling();
                }
            }

            if (_upgradeBar != null && isPlaying)
            {
                _upgradeBar.SetAsLastSibling();
            }

            var statusTransform = targetCanvas.transform.Find("StatusText");
            if (statusTransform != null && statusTransform.TryGetComponent(out Text statusText))
            {
                statusText.color = new Color(1f, 0.97f, 0.86f, 1f);
                var rt = statusTransform.GetComponent<RectTransform>();
                if (rt != null && rt.sizeDelta.y < 105f)
                {
                    rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 820f), 112f);
                }
            }

            if (_upgradeStatusText != null && session != null)
            {
                string upgInfo = TryReadUpgradeSummary(session);
                string mktInfo = TryReadMarketForecast(session);
                _upgradeStatusText.text = $"{upgInfo} | {mktInfo}";
            }
        }

        private void OnClickSellPoor()
        {
            var session = bootstrap?.Session;
            if (session == null) return;

            if (!TryInvokeZeroArg(session, "SellAllPoorCrops", "SellPoorCrops", "SellPoor"))
            {
                int poorCount = session.Farmer.Inventory.GetCount("turnip__q0");
                if (poorCount > 0 && session.Farmer.Inventory.RemoveItem("turnip__q0", poorCount))
                {
                    int unit = ResolveFallbackUnitPrice(session.Market, "turnip", CropQuality.Poor);
                    session.Farmer.AddGold(poorCount * unit);
                }
            }

            RefreshAfterAction(session);
        }

        private void OnClickUpgradeStamina()
        {
            var session = bootstrap?.Session;
            if (session == null) return;

            if (!TryInvokeZeroArg(session, "UpgradeStamina", "TryUpgradeStamina", "BuyStaminaUpgrade"))
            {
                if (session.Farmer.SpendGold(80))
                {
                    session.Farmer.IncreaseMaxStamina(20);
                }
            }

            RefreshAfterAction(session);
        }

        private void OnClickUpgradeFertilizer()
        {
            var session = bootstrap?.Session;
            if (session == null) return;

            TryInvokeZeroArg(session, "UpgradeFertilizer", "TryUpgradeFertilizer", "BuyFertilizerUpgrade");
            RefreshAfterAction(session);
        }

        private void OnClickUnlockForecast()
        {
            var session = bootstrap?.Session;
            if (session == null) return;

            TryInvokeZeroArg(session, "UnlockForecast", "TryUnlockForecast", "BuyForecastUpgrade");
            RefreshAfterAction(session);
        }

        private void RefreshAfterAction(GameSession session)
        {
            hudView?.Refresh(session);
            SyncLayoutAndState();
        }

        private static int ResolveFallbackUnitPrice(object market, string cropId, CropQuality quality)
        {
            if (market != null)
            {
                var type = market.GetType();
                foreach (string name in new[] { "GetEffectiveUnitPrice", "GetUnitPrice", "GetSellPrice", "GetPrice", "GetCropPrice" })
                {
                    var m2 = type.GetMethod(
                        name,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        new[] { typeof(string), typeof(CropQuality) },
                        null);

                    if (m2 != null && m2.ReturnType == typeof(int))
                    {
                        return Math.Max(1, (int)m2.Invoke(market, new object[] { cropId, quality }));
                    }

                    var m1 = type.GetMethod(
                        name,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null,
                        new[] { typeof(string) },
                        null);

                    if (m1 != null && m1.ReturnType == typeof(int))
                    {
                        return Math.Max(1, (int)m1.Invoke(market, new object[] { cropId }));
                    }
                }
            }

            return quality switch
            {
                CropQuality.Poor => 8,
                CropQuality.Normal => 15,
                CropQuality.Silver => 22,
                CropQuality.Gold => 32,
                CropQuality.Iridium => 50,
                _ => 10
            };
        }

        private static bool TryInvokeZeroArg(object target, params string[] methodNames)
        {
            if (target == null) return false;
            Type type = target.GetType();
            foreach (string name in methodNames)
            {
                MethodInfo m = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (m == null) continue;
                m.Invoke(target, null);
                return true;
            }
            return false;
        }

        private static string TryReadUpgradeSummary(GameSession session)
        {
            object upgrades = session.GetType().GetProperty("Upgrades")?.GetValue(session);
            if (upgrades == null) return $"MaxStam:{session.Farmer.MaxStamina}";

            string stam = GetPropOrField(upgrades, "StaminaLevel", "staminaLevel") ?? "?";
            string fert = GetPropOrField(upgrades, "FertilizerLevel", "fertilizerLevel") ?? "?";
            string fcst = GetPropOrField(upgrades, "ForecastUnlocked", "forecastUnlocked") ?? "?";
            return $"Upg S:{stam} F:{fert} Fcst:{fcst}";
        }

        private static string TryReadMarketForecast(GameSession session)
        {
            var market = session.Market;
            if (market == null) return "Forecast: N/A";

            MethodInfo m = market.GetType().GetMethod("GetForecastSummary", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m != null)
            {
                ParameterInfo[] parameters = m.GetParameters();
                object val = parameters.Length == 1
                    ? m.Invoke(market, new object[] { "turnip" })
                    : m.Invoke(market, Array.Empty<object>());
                if (val != null) return val.ToString();
            }
            return "Forecast: Ready";
        }

        private static string GetPropOrField(object obj, string propName, string fieldName)
        {
            var p = obj.GetType().GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null) return p.GetValue(obj)?.ToString();
            var f = obj.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f?.GetValue(obj)?.ToString();
        }

        private static int FindSiblingIndexByName(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).name == name) return i;
            }
            return -1;
        }

        private static void CreateButton(
            RectTransform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = new Color(0.20f, 0.25f, 0.34f, 0.95f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Text", typeof(RectTransform));
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var txt = txtGo.AddComponent<Text>();
            txt.text = label;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 13;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.raycastTarget = false;
        }
    }
}