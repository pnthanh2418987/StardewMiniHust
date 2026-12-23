using StardewMini.UnityApp;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp.Editor
{
    public static class BuildRemainingHudSlots
    {
        [MenuItem("Tools/StardewMini/Build Remaining HUD Slots")]
        public static void Execute()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[BuildRemainingHudSlots] Hãy thoát Play Mode trước khi tạo slot vào Scene.");
                return;
            }

            var hud = Object.FindAnyObjectByType<GameHudView>();
            if (hud == null)
            {
                Debug.LogWarning("[BuildRemainingHudSlots] Không tìm thấy GameHudView trong Scene.");
                return;
            }

            var canvas = hud.GetComponentInParent<Canvas>() ?? Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[BuildRemainingHudSlots] Không tìm thấy Canvas trong Scene.");
                return;
            }

            Transform panelParent = canvas.transform.Find("HudTopPanel") ?? canvas.transform;

            Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Build Remaining HUD Slots");

            var so = new SerializedObject(hud);
            so.Update();

            Sprite woodSprite = so.FindProperty("woodFrameSprite")?.objectReferenceValue as Sprite;
            Sprite goldIconSprite = so.FindProperty("goldIconSprite")?.objectReferenceValue as Sprite
                ?? FindSpriteByNameContains("gold", "coin");
            Sprite turnipIconSprite = so.FindProperty("turnipIconSprite")?.objectReferenceValue as Sprite
                ?? FindSpriteByNameContains("turnip", "crop");

            Font legacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            // 1. Hud Frame Image (nền khung góc trên-trái, đặt ở sibling 0 để không che text)
            Image frameImg = GetOrCreateImage(
                canvas.transform,
                "HudFrameImage",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(12f, -12f),
                new Vector2(476f, 152f),
                woodSprite != null && HasNineSlice(woodSprite) ? Image.Type.Sliced : Image.Type.Simple,
                woodSprite != null ? Color.white : new Color(0.20f, 0.15f, 0.11f, 0.85f));
            frameImg.sprite = woodSprite;
            frameImg.transform.SetSiblingIndex(0);
            SetRef(so, "hudFrameImage", frameImg);

            // 2. Icon Gold gắn cạnh Txt_GoldQuota (nếu có)
            Text goldQuotaTxt = so.FindProperty("goldQuotaText")?.objectReferenceValue as Text;
            if (goldQuotaTxt != null)
            {
                Image goldIcon = GetOrCreateImage(
                    goldQuotaTxt.transform.parent,
                    "Icon_Gold",
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, 0.5f),
                    new Vector2(goldQuotaTxt.rectTransform.anchoredPosition.x - 22f, goldQuotaTxt.rectTransform.anchoredPosition.y - 8f),
                    new Vector2(18f, 18f),
                    Image.Type.Simple,
                    Color.white);
                goldIcon.sprite = goldIconSprite;
                goldIcon.preserveAspect = true;
                SetRef(so, "goldIconImage", goldIcon);
                if (goldIconSprite != null)
                    SetRef(so, "goldIconSprite", goldIconSprite);
            }

            // 3. Stamina Segmented Bar (10 đoạn, hụt dần theo stamina, giữ nguyên màu xanh)
            SegmentedHudBar staminaBar = GetOrCreateSegmentedBar(
                panelParent,
                "StaminaBar_Segmented",
                new Vector2(18f, -122f),
                new Vector2(214f, 18f),
                segmentCount: 10,
                filledColor: new Color(0.28f, 0.72f, 0.32f, 1f),
                emptyColor: new Color(0.16f, 0.12f, 0.09f, 0.75f),
                frameColor: new Color(0.12f, 0.08f, 0.05f, 0.85f));
            SetRef(so, "staminaSegmentedBar", staminaBar);

            // 4. Quota Segmented Bar (10 đoạn, đầy dần theo tiến độ quota vàng)
            SegmentedHudBar quotaBar = GetOrCreateSegmentedBar(
                panelParent,
                "QuotaBar_Segmented",
                new Vector2(244f, -122f),
                new Vector2(214f, 18f),
                segmentCount: 10,
                filledColor: new Color(0.92f, 0.72f, 0.18f, 1f),
                emptyColor: new Color(0.16f, 0.12f, 0.09f, 0.75f),
                frameColor: new Color(0.12f, 0.08f, 0.05f, 0.85f));
            SetRef(so, "quotaSegmentedBar", quotaBar);

            // 5. Giữ tương thích fallback fill image nếu cần (ẩn mặc định để không đè bar chia đoạn)
            Image staminaFill = GetOrCreateImage(
                panelParent,
                "StaminaFillImage",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(18f, -122f),
                new Vector2(214f, 16f),
                Image.Type.Filled,
                new Color(0.28f, 0.68f, 0.31f, 1f));
            staminaFill.fillMethod = Image.FillMethod.Horizontal;
            staminaFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            staminaFill.fillAmount = 1f;
            staminaFill.gameObject.SetActive(false);
            SetRef(so, "staminaFillImage", staminaFill);

            Image quotaFill = GetOrCreateImage(
                panelParent,
                "QuotaFillImage",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(244f, -122f),
                new Vector2(214f, 16f),
                Image.Type.Filled,
                new Color(0.92f, 0.72f, 0.18f, 1f));
            quotaFill.fillMethod = Image.FillMethod.Horizontal;
            quotaFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            quotaFill.fillAmount = 0f;
            quotaFill.gameObject.SetActive(false);
            SetRef(so, "quotaFillImage", quotaFill);

            // 6. Panel phụ: Turnip đã hái + phân loại phẩm chất (đặt ngay dưới HudFrameImage)
            Image harvestPanel = GetOrCreateImage(
                canvas.transform,
                "TurnipHarvestHud",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(12f, -170f),
                new Vector2(476f, 38f),
                woodSprite != null && HasNineSlice(woodSprite) ? Image.Type.Sliced : Image.Type.Simple,
                woodSprite != null ? Color.white : new Color(0.20f, 0.15f, 0.11f, 0.9f));
            harvestPanel.sprite = woodSprite;
            SetRef(so, "turnipHarvestPanel", harvestPanel.gameObject);

            Image turnipIcon = GetOrCreateImage(
                harvestPanel.transform,
                "Icon_Turnip",
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(10f, 0f),
                new Vector2(22f, 22f),
                Image.Type.Simple,
                Color.white);
            turnipIcon.sprite = turnipIconSprite;
            turnipIcon.preserveAspect = true;
            SetRef(so, "turnipIconImage", turnipIcon);
            if (turnipIconSprite != null)
                SetRef(so, "turnipIconSprite", turnipIconSprite);

            Text harvestSummary = GetOrCreateText(
                harvestPanel.transform,
                "Txt_TurnipSummary",
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(38f, 0f),
                new Vector2(110f, 24f),
                TextAnchor.MiddleLeft,
                new Color(0.12f, 0.08f, 0.05f, 1f),
                legacyFont);
            harvestSummary.fontStyle = FontStyle.Bold;
            SetRef(so, "turnipHarvestSummaryText", harvestSummary);

            Text harvestBreakdown = GetOrCreateText(
                harvestPanel.transform,
                "Txt_TurnipBreakdown",
                new Vector2(0f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(150f, 0f),
                new Vector2(-160f, 24f),
                TextAnchor.MiddleRight,
                new Color(0.18f, 0.10f, 0.04f, 1f),
                legacyFont);
            SetRef(so, "turnipQualityBreakdownText", harvestBreakdown);

            // 7. Quota Compact Text (đưa xuống dưới TurnipHarvestHud, gọn trong cụm top-left)
            Text quotaCompact = GetOrCreateText(
                canvas.transform,
                "Txt_QuotaCompact",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(18f, -214f),
                new Vector2(280f, 44f),
                TextAnchor.UpperLeft,
                new Color(0.12f, 0.08f, 0.05f, 1f),
                legacyFont);
            SetRef(so, "quotaCompactText", quotaCompact);

            // Giữ EndGamePanel ở cuối cùng để không bị che khi kết thúc ván
            GameObject endPanel = so.FindProperty("endGamePanel")?.objectReferenceValue as GameObject;
            if (endPanel != null)
                endPanel.transform.SetAsLastSibling();

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);

            Debug.Log("[BuildRemainingHudSlots] Đã tạo và nối HudFrameImage, Icon_Gold, StaminaBar_Segmented, QuotaBar_Segmented, TurnipHarvestHud, Txt_QuotaCompact.");
        }

        private static Sprite FindSpriteByNameContains(params string[] keywords)
        {
            string[] guids = AssetDatabase.FindAssets("t:Sprite");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).ToLowerInvariant();
                foreach (string kw in keywords)
                {
                    if (path.Contains(kw))
                    {
                        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guid));
                        if (sprite != null) return sprite;
                    }
                }
            }
            return null;
        }

        private static SegmentedHudBar GetOrCreateSegmentedBar(
            Transform parent,
            string name,
            Vector2 anchoredPos,
            Vector2 size,
            int segmentCount,
            Color filledColor,
            Color emptyColor,
            Color frameColor)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(Image), typeof(SegmentedHudBar));

            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(go, "Create " + name);
                go.transform.SetParent(parent, false);
            }

            var rt = go.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var bg = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            bg.raycastTarget = false;
            bg.color = frameColor;

            var bar = go.GetComponent<SegmentedHudBar>() ?? go.AddComponent<SegmentedHudBar>();
            var bso = new SerializedObject(bar);
            bso.Update();
            SetInt(bso, "segmentCount", segmentCount);
            SetColor(bso, "filledColor", filledColor);
            SetColor(bso, "emptyColor", emptyColor);
            SetColor(bso, "frameColor", frameColor);
            SetRef(bso, "frameBackground", bg);
            bso.ApplyModifiedProperties();

            bar.RebuildIfNeeded();
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(bar);
            return bar;
        }

        private static bool HasNineSlice(Sprite sprite)
        {
            Vector4 b = sprite.border;
            return b != Vector4.zero && (b.x + b.z) < sprite.rect.width && (b.y + b.w) < sprite.rect.height;
        }

        private static Image GetOrCreateImage(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size, Image.Type type, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(Image));
            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(go, "Create " + name);
                go.transform.SetParent(parent, false);
            }

            var rt = go.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.raycastTarget = false;
            img.type = type;
            img.color = color;
            EditorUtility.SetDirty(go);
            return img;
        }

        private static Text GetOrCreateText(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size, TextAnchor align, Color color, Font font)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(Text));
            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(go, "Create " + name);
                go.transform.SetParent(parent, false);
            }

            var rt = go.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var txt = go.GetComponent<Text>() ?? go.AddComponent<Text>();
            if (txt.font == null) txt.font = font;
            txt.fontSize = 14;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            EditorUtility.SetDirty(go);
            return txt;
        }

        private static void SetRef(SerializedObject so, string propName, Object value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetInt(SerializedObject so, string propName, int value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetColor(SerializedObject so, string propName, Color value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.colorValue = value;
        }
    }
}