using System;
using StardewMini.UnityApp;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp.Editor
{
    public static class PersistDayTransitionBanner
    {
        private const string BannerName = "DayTransitionBanner";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string PrefabPath = PrefabFolder + "/" + BannerName + ".prefab";

        [MenuItem("Tools/StardewMini/Persist Day Transition Banner In Scene")]
        public static void PersistInScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PersistDayTransition] Hãy thoát Play Mode trước khi lưu banner vào Scene.");
                return;
            }

            var overlay = UnityEngine.Object.FindAnyObjectByType<DayTransitionOverlay>();
            if (overlay == null)
            {
                Debug.LogWarning("[PersistDayTransition] Không tìm thấy DayTransitionOverlay trong Scene.");
                return;
            }

            var canvas = overlay.GetComponentInParent<Canvas>() ?? UnityEngine.Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[PersistDayTransition] Không tìm thấy Canvas trong Scene.");
                return;
            }

            Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Persist Day Transition Banner");

            // 1. Tạo hoặc tái sử dụng DayTransitionBanner dưới Canvas (tồn tại cả ở Edit Mode)
            Transform existing = canvas.transform.Find(BannerName);
            GameObject bannerGo;
            if (existing != null)
            {
                bannerGo = existing.gameObject;
            }
            else
            {
                bannerGo = new GameObject(BannerName, typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(bannerGo, "Create DayTransitionBanner");
                bannerGo.transform.SetParent(canvas.transform, false);
            }

            var panelRt = bannerGo.GetComponent<RectTransform>();
            panelRt.localScale = Vector3.one;
            panelRt.localRotation = Quaternion.identity;
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(480f, 220f);

            var bg = bannerGo.GetComponent<Image>() ?? bannerGo.AddComponent<Image>();
            bg.raycastTarget = true;
            if (bg.color.a <= 0.01f)
                bg.color = new Color(0.05f, 0.07f, 0.11f, 0.96f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            // 2. Title
            Text titleText = EnsureText(panelRt, "Title", new Vector2(0f, -22f), new Vector2(440f, 34f), 22, FontStyle.Bold, TextAnchor.MiddleCenter, font);
            if (string.IsNullOrEmpty(titleText.text)) titleText.text = "NEW DAY - SLEEP";
            titleText.color = new Color(1f, 0.90f, 0.42f, 1f);

            // 3. Detail
            Text detailText = EnsureText(panelRt, "Detail", new Vector2(0f, -64f), new Vector2(440f, 102f), 16, FontStyle.Normal, TextAnchor.MiddleCenter, font);
            if (string.IsNullOrEmpty(detailText.text)) detailText.text = "Day 1 -> Day 2\nGold: 120 -> 120 (+0g)\nStamina: 10 -> 10/10";
            detailText.color = Color.white;

            // 4. ContinueBtn + Label
            Transform btnTr = panelRt.Find("ContinueBtn");
            GameObject btnGo = btnTr != null ? btnTr.gameObject : new GameObject("ContinueBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            if (btnTr == null)
            {
                Undo.RegisterCreatedObjectUndo(btnGo, "Create ContinueBtn");
                btnGo.transform.SetParent(panelRt, false);
            }

            var btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.localScale = Vector3.one;
            btnRt.localRotation = Quaternion.identity;
            btnRt.anchorMin = new Vector2(0.5f, 0f);
            btnRt.anchorMax = new Vector2(0.5f, 0f);
            btnRt.pivot = new Vector2(0.5f, 0f);
            btnRt.anchoredPosition = new Vector2(0f, 16f);
            btnRt.sizeDelta = new Vector2(150f, 36f);

            var btnImg = btnGo.GetComponent<Image>() ?? btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.24f, 0.56f, 0.36f, 1f);

            var btn = btnGo.GetComponent<Button>() ?? btnGo.AddComponent<Button>();
            btn.targetGraphic = btnImg;

            Text btnLabel = EnsureText(btnRt, "Label", Vector2.zero, new Vector2(150f, 36f), 15, FontStyle.Bold, TextAnchor.MiddleCenter, font);
            var lblRt = btnLabel.rectTransform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.pivot = new Vector2(0.5f, 0.5f);
            lblRt.offsetMin = Vector2.zero;
            lblRt.offsetMax = Vector2.zero;
            btnLabel.text = "Continue";
            btnLabel.color = Color.white;

            // 5. Nối toàn bộ reference vào DayTransitionOverlay và tắt AutoBuildIfMissing để không sinh đè
            var so = new SerializedObject(overlay);
            so.Update();
            SetRef(so, "targetCanvas", canvas);
            SetRef(so, "panelRoot", panelRt);
            SetRef(so, "backgroundImage", bg);
            SetRef(so, "titleText", titleText);
            SetRef(so, "detailText", detailText);
            SetRef(so, "continueButton", btn);
            SetBool(so, "autoBuildIfMissing", false);
            so.ApplyModifiedProperties();

            // Giữ panel tắt ở Edit Mode cho gọn Scene, nhưng vẫn tồn tại trong Hierarchy
            bannerGo.SetActive(false);

            // 6. Lưu thêm bản Prefab dự phòng để tái sử dụng giữa các Scene
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAssetAndConnect(bannerGo, PrefabPath, InteractionMode.AutomatedAction);

            EditorUtility.SetDirty(overlay);
            EditorUtility.SetDirty(bannerGo);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[PersistDayTransition] Đã giữ {BannerName} trong Scene và lưu prefab tại {PrefabPath}.");
        }

        private static Text EnsureText(
            RectTransform parent, string name, Vector2 anchoredTopPos, Vector2 size,
            int fontSize, FontStyle style, TextAnchor align, Font font)
        {
            Transform tr = parent.Find(name);
            GameObject go = tr != null ? tr.gameObject : new GameObject(name, typeof(RectTransform), typeof(Text));
            if (tr == null)
            {
                Undo.RegisterCreatedObjectUndo(go, "Create " + name);
                go.transform.SetParent(parent, false);
            }

            var rt = go.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredTopPos;
            rt.sizeDelta = size;

            var txt = go.GetComponent<Text>() ?? go.AddComponent<Text>();
            if (txt.font == null) txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        private static void SetRef(SerializedObject so, string propName, UnityEngine.Object value)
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