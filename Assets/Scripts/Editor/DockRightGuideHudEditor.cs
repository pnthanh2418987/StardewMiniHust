using System.Reflection;
using StardewMini.UnityApp;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp.Editor
{
    public static class DockRightGuideHudEditor
    {
        [MenuItem("Tools/StardewMini/Dock Right Guide HUD")]
        public static void Execute()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[DockRightGuideHudEditor] Hãy thoát Play Mode trước khi gán HUD bên phải.");
                return;
            }

            var bootstrap = Object.FindAnyObjectByType<GameBootstrap>();
            var hudView = Object.FindAnyObjectByType<GameHudView>();

            Canvas canvas = hudView != null
                ? hudView.GetComponentInParent<Canvas>()
                : Object.FindAnyObjectByType<Canvas>();

            if (canvas == null)
            {
                Debug.LogWarning("[DockRightGuideHudEditor] Không tìm thấy Canvas trong Scene.");
                return;
            }

            Transform hostTransform = hudView != null ? hudView.transform : canvas.transform;
            RightGuideHud guide = Object.FindAnyObjectByType<RightGuideHud>();

            if (guide == null)
            {
                var go = new GameObject("RightGuideHud", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create RightGuideHud");
                go.transform.SetParent(hostTransform, false);
                guide = go.AddComponent<RightGuideHud>();
            }

            Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Dock Right Guide HUD");
            Undo.RecordObject(guide, "Configure RightGuideHud");

            Sprite woodSprite = null;
            if (hudView != null)
            {
                var hudSo = new SerializedObject(hudView);
                woodSprite = hudSo.FindProperty("woodFrameSprite")?.objectReferenceValue as Sprite;
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            // 1. Nút bật/tắt ở góc trên-phải
            Button toggleButton = GetOrCreateToggleButton(canvas.transform, woodSprite, font);

            // 2. Panel hướng dẫn neo dọc cạnh phải (không đè hàng nút dưới cùng)
            RectTransform panelRoot = GetOrCreateRightPanel(canvas.transform, woodSprite);

            // 3. Text nội dung bên trong panel
            Text guideText = GetOrCreateGuideText(panelRoot, font);

            // 4. Gán references qua SerializedObject để lưu bền vững vào Scene
            var so = new SerializedObject(guide);
            so.Update();

            SetRef(so, "targetCanvas", canvas);
            if (bootstrap != null) SetRef(so, "bootstrap", bootstrap);
            if (woodSprite != null) SetRef(so, "panelSprite", woodSprite);

            SetRef(so, "panelRoot", panelRoot);
            SetRef(so, "guideText", guideText);
            SetRef(so, "toggleButton", toggleButton);

            SetBool(so, "autoBuildIfMissing", true);
            SetBool(so, "preserveInspectorColors", true);

            so.ApplyModifiedProperties();

            // Gọi RefreshGuide() qua reflection nếu tồn tại để cập nhật text ngay ở Edit Mode
            MethodInfo refreshMethod = typeof(RightGuideHud).GetMethod(
                "RefreshGuide",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            refreshMethod?.Invoke(guide, null);

            // Đưa EndGamePanel xuống cuối cùng để không bị HUD che khi kết thúc ván
            if (hudView != null)
            {
                var hudSo = new SerializedObject(hudView);
                var endPanel = hudSo.FindProperty("endGamePanel")?.objectReferenceValue as GameObject;
                if (endPanel != null)
                    endPanel.transform.SetAsLastSibling();
            }

            EditorUtility.SetDirty(guide);
            EditorUtility.SetDirty(toggleButton.gameObject);
            EditorUtility.SetDirty(panelRoot.gameObject);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);

            Selection.activeGameObject = guide.gameObject;
            Debug.Log("[DockRightGuideHudEditor] Đã gán và neo toàn bộ RightGuideHud lên bên phải Canvas.");
        }

        private static Button GetOrCreateToggleButton(Transform canvasRoot, Sprite woodSprite, Font font)
        {
            Transform existing = canvasRoot.Find("Btn_GuideToggle");
            GameObject btnGo = existing != null
                ? existing.gameObject
                : new GameObject("Btn_GuideToggle", typeof(RectTransform), typeof(Image), typeof(Button));

            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(btnGo, "Create Btn_GuideToggle");
                btnGo.transform.SetParent(canvasRoot, false);
            }

            var rt = btnGo.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-12f, -12f);
            rt.sizeDelta = new Vector2(92f, 32f);

            var img = btnGo.GetComponent<Image>() ?? btnGo.AddComponent<Image>();
            img.raycastTarget = true;
            if (woodSprite != null)
            {
                img.sprite = woodSprite;
                img.type = HasNineSlice(woodSprite) ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            else if (img.color.a <= 0.01f)
            {
                img.color = new Color(0.92f, 0.72f, 0.24f, 1f);
            }

            var btn = btnGo.GetComponent<Button>() ?? btnGo.AddComponent<Button>();
            btn.targetGraphic = img;

            Transform lblTr = btnGo.transform.Find("Label");
            GameObject lblGo = lblTr != null
                ? lblTr.gameObject
                : new GameObject("Label", typeof(RectTransform), typeof(Text));

            if (lblTr == null)
            {
                Undo.RegisterCreatedObjectUndo(lblGo, "Create Guide Toggle Label");
                lblGo.transform.SetParent(btnGo.transform, false);
            }

            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.localScale = Vector3.one;
            lrt.localRotation = Quaternion.identity;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            var txt = lblGo.GetComponent<Text>() ?? lblGo.AddComponent<Text>();
            if (txt.font == null) txt.font = font;
            if (txt.fontSize <= 0) txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            if (string.IsNullOrEmpty(txt.text)) txt.text = "Guide ×";
            if (txt.color.a <= 0.01f) txt.color = new Color(0.12f, 0.08f, 0.05f, 1f);

            return btn;
        }

        private static RectTransform GetOrCreateRightPanel(Transform canvasRoot, Sprite woodSprite)
        {
            Transform existing = canvasRoot.Find("RightGuideHudPanel");
            GameObject panelGo = existing != null
                ? existing.gameObject
                : new GameObject("RightGuideHudPanel", typeof(RectTransform), typeof(Image));

            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(panelGo, "Create RightGuideHudPanel");
                panelGo.transform.SetParent(canvasRoot, false);
            }

            var rt = panelGo.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            // Neo dọc theo cạnh phải: chừa 52px trên cho nút toggle, 76px dưới cho hàng nút hành động
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(-288f, 76f);
            rt.offsetMax = new Vector2(-12f, -52f);

            var img = panelGo.GetComponent<Image>() ?? panelGo.AddComponent<Image>();
            img.raycastTarget = false;
            if (woodSprite != null)
            {
                img.sprite = woodSprite;
                img.type = HasNineSlice(woodSprite) ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            else if (img.color.a <= 0.01f)
            {
                img.color = new Color(0.14f, 0.10f, 0.07f, 0.92f);
            }

            return rt;
        }

        private static Text GetOrCreateGuideText(RectTransform panelRoot, Font font)
        {
            Transform existing = panelRoot.Find("Txt_GuideBody");
            GameObject txtGo = existing != null
                ? existing.gameObject
                : new GameObject("Txt_GuideBody", typeof(RectTransform), typeof(Text));

            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(txtGo, "Create Txt_GuideBody");
                txtGo.transform.SetParent(panelRoot, false);
            }

            var rt = txtGo.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(14f, 14f);
            rt.offsetMax = new Vector2(-14f, -14f);

            var txt = txtGo.GetComponent<Text>() ?? txtGo.AddComponent<Text>();
            if (txt.font == null) txt.font = font;
            if (txt.fontSize <= 0) txt.fontSize = 12;
            txt.lineSpacing = 1.15f;
            txt.alignment = TextAnchor.UpperLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            if (txt.color.a <= 0.01f) txt.color = new Color(0.95f, 0.90f, 0.82f, 1f);

            return txt;
        }

        private static bool HasNineSlice(Sprite sprite)
        {
            if (sprite == null) return false;
            Vector4 b = sprite.border;
            return b != Vector4.zero && (b.x + b.z) < sprite.rect.width && (b.y + b.w) < sprite.rect.height;
        }

        private static void SetRef(SerializedObject so, string propName, Object value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetBool(SerializedObject so, string propName, bool value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.boolValue = value;
        }
    }
}