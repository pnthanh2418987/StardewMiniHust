using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp.Editor
{
    public sealed class StardewHudSetupWindow : EditorWindow
    {
        private GameHudView _targetHud;
        private Font _fallbackFont;
        private Sprite _panelWoodSprite;
        private Sprite _buttonWoodSprite;
        private bool _disableLegacyStatusText = true;
        private bool _disableDetailedBreakdown = true;
        private bool _disableAutoWireOnBind = true;
        private Vector2 _referenceResolution = new Vector2(1280f, 720f);

        [MenuItem("StardewMini/Setup Cozy HUD Slots")]
        public static void Open()
        {
            var win = GetWindow<StardewHudSetupWindow>("Cozy HUD Setup");
            win.minSize = new Vector2(380f, 260f);
            win.AutoDetectAssets();
        }

        private void OnEnable()
        {
            AutoDetectAssets();
        }

        private void AutoDetectAssets()
        {
            if (_targetHud == null)
                _targetHud = FindAnyObjectByType<GameHudView>();

            if (_fallbackFont == null)
                _fallbackFont = GetBuiltinUiFont();

            if (_panelWoodSprite == null)
                _panelWoodSprite = FindSpriteByName("panel_wood");

            if (_buttonWoodSprite == null)
                _buttonWoodSprite = FindSpriteByName("button_wide");
        }

        private static Font GetBuiltinUiFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }

        private static Sprite FindSpriteByName(string exactName)
        {
            string[] guids = AssetDatabase.FindAssets($"{exactName} t:Sprite");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null && string.Equals(sprite.name, exactName, StringComparison.OrdinalIgnoreCase))
                    return sprite;
            }
            return null;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            _targetHud = (GameHudView)EditorGUILayout.ObjectField("GameHudView", _targetHud, typeof(GameHudView), true);
            _fallbackFont = (Font)EditorGUILayout.ObjectField("Font", _fallbackFont, typeof(Font), false);
            _panelWoodSprite = (Sprite)EditorGUILayout.ObjectField("Panel Wood Sprite", _panelWoodSprite, typeof(Sprite), false);
            _buttonWoodSprite = (Sprite)EditorGUILayout.ObjectField("Button Sprite", _buttonWoodSprite, typeof(Sprite), false);

            _referenceResolution = EditorGUILayout.Vector2Field("Reference Resolution", _referenceResolution);
            _disableDetailedBreakdown = EditorGUILayout.Toggle("ShowDetailedCropBreakdown = false", _disableDetailedBreakdown);
            _disableLegacyStatusText = EditorGUILayout.Toggle("Hide Legacy StatusText", _disableLegacyStatusText);
            _disableAutoWireOnBind = EditorGUILayout.Toggle("Disable AutoWireOnBind After Setup", _disableAutoWireOnBind);

            if (_panelWoodSprite != null && !HasValidNineSliceBorder(_panelWoodSprite))
            {
                EditorGUILayout.HelpBox("panel_wood chưa có 9-slice border -> sẽ dùng Simple mode để tránh vỡ/phủ nền.", MessageType.Info);
            }

            EditorGUILayout.Space(10f);
            using (new EditorGUI.DisabledScope(_targetHud == null))
            {
                if (GUILayout.Button("Build & Wire HUD Slots", GUILayout.Height(34f)))
                {
                    BuildAndWire();
                }
            }
        }

        private void BuildAndWire()
        {
            Canvas canvas = _targetHud.GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("[CozyHudSetup] Không tìm thấy Canvas trong scene.");
                return;
            }

            if (_fallbackFont == null)
                _fallbackFont = GetBuiltinUiFont();

            Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Setup Cozy HUD Slots");

            // 1. Cấu hình CanvasScaler chuẩn 1280x720
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = _referenceResolution;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            // 2. Tạo panel Top-Left gọn (neo cứng góc trên-trái, không stretch)
            RectTransform topPanel = GetOrCreatePanel(
                canvas.transform,
                "HudTopPanel",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -16f),
                new Vector2(440f, 112f),
                _panelWoodSprite,
                new Color(0.22f, 0.16f, 0.12f, 0.92f));
            topPanel.SetSiblingIndex(0);

            Text dayWeather = GetOrCreateText(topPanel, "Txt_DayWeather", new Vector2(14f, -10f), new Vector2(412f, 22f), 15, FontStyle.Bold, TextAnchor.MiddleLeft);
            Text goldQuota = GetOrCreateText(topPanel, "Txt_GoldQuota", new Vector2(14f, -34f), new Vector2(412f, 22f), 15, FontStyle.Normal, TextAnchor.MiddleLeft);
            Text market = GetOrCreateText(topPanel, "Txt_Market", new Vector2(14f, -58f), new Vector2(412f, 22f), 14, FontStyle.Normal, TextAnchor.MiddleLeft);
            Text bestScore = GetOrCreateText(topPanel, "Txt_BestScore", new Vector2(14f, -82f), new Vector2(412f, 20f), 13, FontStyle.Italic, TextAnchor.MiddleLeft);

            // 3. Tạo nhãn Tool phía trên cụm nút đáy
            RectTransform toolBadge = GetOrCreatePanel(
                canvas.transform,
                "HudToolBadge",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 76f),
                new Vector2(220f, 30f),
                _buttonWoodSprite,
                new Color(0.32f, 0.24f, 0.18f, 0.95f));

            Text toolLabel = GetOrCreateText(toolBadge, "Txt_EquippedTool", Vector2.zero, new Vector2(220f, 30f), 14, FontStyle.Bold, TextAnchor.MiddleCenter);
            RectTransform toolLabelRt = toolLabel.rectTransform;
            toolLabelRt.anchorMin = Vector2.zero;
            toolLabelRt.anchorMax = Vector2.one;
            toolLabelRt.pivot = new Vector2(0.5f, 0.5f);
            toolLabelRt.offsetMin = Vector2.zero;
            toolLabelRt.offsetMax = Vector2.zero;

            // 4. Nối SerializedObject vào GameHudView
            var so = new SerializedObject(_targetHud);
            so.Update();

            SetBool(so, "showDetailedCropBreakdown", !_disableDetailedBreakdown);
            if (_disableAutoWireOnBind)
                SetBool(so, "autoWireOnBind", false);

            SetRef(so, "dayWeatherText", dayWeather);
            SetRef(so, "goldQuotaText", goldQuota);
            SetRef(so, "marketText", market);
            SetRef(so, "bestScoreText", bestScore);
            SetRef(so, "equippedToolLabel", toolLabel);

            // Chỉ gán hudFrameImage nếu panel_wood có 9-slice border hợp lệ, tránh phủ/méo nền
            if (_panelWoodSprite != null && HasValidNineSliceBorder(_panelWoodSprite))
            {
                SetRef(so, "woodFrameSprite", _panelWoodSprite);
                SetRef(so, "hudFrameImage", topPanel.GetComponent<Image>());
            }
            else
            {
                SetRef(so, "hudFrameImage", null);
            }

            if (_disableLegacyStatusText)
            {
                SerializedProperty statusProp = so.FindProperty("statusText");
                if (statusProp != null && statusProp.objectReferenceValue is Text legacyText)
                {
                    legacyText.gameObject.SetActive(false);
                }
            }

            MapButtonIfExists(canvas.transform, so, "Btn_BuyTurnip", "buyTurnipButton");
            MapButtonIfExists(canvas.transform, so, "Btn_SellTurnip", "sellTurnipButton");
            MapButtonIfExists(canvas.transform, so, "Btn_Sleep", "sleepButton");

            if (_buttonWoodSprite != null)
            {
                bool btnSliced = HasValidNineSliceBorder(_buttonWoodSprite);
                foreach (string btnName in new[] { "Btn_BuyTurnip", "Btn_SellTurnip", "Btn_Sleep", "Btn_Save", "Btn_Load", "Btn_Restart" })
                {
                    Transform t = canvas.transform.Find(btnName);
                    if (t != null && t.TryGetComponent<Image>(out var img))
                    {
                        img.sprite = _buttonWoodSprite;
                        img.type = btnSliced ? Image.Type.Sliced : Image.Type.Simple;
                        img.color = Color.white;
                    }
                }
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(_targetHud);
            Debug.Log("[CozyHudSetup] Đã dựng và nối xong các slot HUD sạch.");
        }

        private static bool HasValidNineSliceBorder(Sprite sprite)
        {
            if (sprite == null) return false;
            Vector4 b = sprite.border;
            return (b.x + b.z) < sprite.rect.width && (b.y + b.w) < sprite.rect.height && b != Vector4.zero;
        }

        private static RectTransform GetOrCreatePanel(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size, Sprite sprite, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
            if (existing == null) go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = HasValidNineSliceBorder(sprite) ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            else
            {
                img.sprite = null;
                img.type = Image.Type.Simple;
                img.color = color;
            }
            return rt;
        }

        private Text GetOrCreateText(
            Transform parent, string name,
            Vector2 anchoredPos, Vector2 size,
            int fontSize, FontStyle style, TextAnchor alignment)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(Text));
            if (existing == null) go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

            var txt = go.GetComponent<Text>();
            txt.font = _fallbackFont;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = alignment;
            txt.color = new Color(0.98f, 0.94f, 0.84f, 1f);
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            return txt;
        }

        private static void SetBool(SerializedObject so, string propName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.boolValue = value;
        }

        private static void SetRef(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void MapButtonIfExists(Transform canvasRoot, SerializedObject so, string childName, string propName)
        {
            Transform t = canvasRoot.Find(childName);
            if (t != null && t.TryGetComponent<Button>(out var btn))
                SetRef(so, propName, btn);
        }
    }
}