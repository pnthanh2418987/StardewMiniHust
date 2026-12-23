using StardewMini.UnityApp;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

public static class WireStardewHud
{
    private static readonly string[] ButtonLabels =
    {
        "Buy Turnip", "Sell Turnip", "Sleep", "Save", "Load", "Restart"
    };

    private static readonly string[] ToolLabels =
    {
        "[1] Hoe", "[2] Water", "[3] Seed", "[4] Scythe"
    };

    [MenuItem("Tools/StardewMini/Build And Wire HUD")]
    public static void BuildAndWire()
    {
        var canvasGo = GameObject.Find("Canvas");
        if (canvasGo == null)
        {
            Debug.LogWarning("Chưa có Canvas trong Scene.");
            return;
        }

        var hud = canvasGo.GetComponent<GameHudView>() ?? canvasGo.AddComponent<GameHudView>();

        // 1. StatusText: neo rõ Top-Left, pivot (0, 1) để không bị lệch/dồn khi đổi độ phân giải
        var statusText = EnsureText(
            canvasGo.transform,
            "StatusText",
            new Vector2(16, -16),
            new Vector2(0, 1),
            new Vector2(0, 1),
            new Vector2(1, 1),
            new Vector2(760, 80));
        statusText.text = "Day 1 | Gold: 120 | Stamina: 100";
        statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
        statusText.verticalOverflow = VerticalWrapMode.Truncate;
        statusText.raycastTarget = false;

        // 2. EndGamePanel
        var panelGo = GameObject.Find("EndGamePanel");
        if (panelGo == null)
        {
            panelGo = new GameObject("EndGamePanel");
            Undo.RegisterCreatedObjectUndo(panelGo, "Create EndGamePanel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            var img = panelGo.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.75f);
            var rt = panelGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        var endGameText = EnsureText(
            panelGo.transform,
            "EndGameText",
            Vector2.zero,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(560, 140));
        endGameText.alignment = TextAnchor.MiddleCenter;
        endGameText.fontSize = 36;
        endGameText.text = "GAME OVER";
        endGameText.raycastTarget = false;
        panelGo.SetActive(false);

        // 3. Dọn toàn bộ Button cũ và ToolSlot_* cũ dưới Canvas để tránh trùng/nhân đôi
        var oldButtons = canvasGo.GetComponentsInChildren<Button>(true);
        foreach (var oldBtn in oldButtons)
        {
            if (oldBtn != null)
                Undo.DestroyObjectImmediate(oldBtn.gameObject);
        }

        for (int i = canvasGo.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = canvasGo.transform.GetChild(i);
            if (child != null && child.name.StartsWith("ToolSlot_"))
                Undo.DestroyObjectImmediate(child.gameObject);
        }

        // 4. Tạo lại đủ 6 nút hành động xếp 1 hàng ngang ở góc dưới-trái
        Button[] actionButtons = new Button[ButtonLabels.Length];
        for (int i = 0; i < ButtonLabels.Length; i++)
        {
            string label = ButtonLabels[i];
            string objectName = "Btn_" + label.Replace(" ", "");
            var btn = CreateCleanButton(canvasGo.transform, objectName, label, new Vector2(16 + i * 126, 16));
            actionButtons[i] = btn;

            btn.onClick.RemoveAllListeners();
            switch (i)
            {
                case 0: UnityEventTools.AddPersistentListener(btn.onClick, hud.OnClickBuyTurnip); break;
                case 1: UnityEventTools.AddPersistentListener(btn.onClick, hud.OnClickSellTurnip); break;
                case 2: UnityEventTools.AddPersistentListener(btn.onClick, hud.OnClickSleep); break;
                case 3: UnityEventTools.AddPersistentListener(btn.onClick, hud.OnClickSave); break;
                case 4: UnityEventTools.AddPersistentListener(btn.onClick, hud.OnClickLoad); break;
                case 5: UnityEventTools.AddPersistentListener(btn.onClick, hud.OnClickRestart); break;
            }
        }

        // 5. Tạo thanh Toolbar 4 ô (1-4) ngay phía trên hàng nút hành động
        var slotImages = new Image[ToolLabels.Length];
        for (int i = 0; i < ToolLabels.Length; i++)
        {
            string objectName = "ToolSlot_" + (i + 1);
            var btn = CreateCleanButton(canvasGo.transform, objectName, ToolLabels[i], new Vector2(16 + i * 116, 60));

            var rt = btn.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(110, 34);

            slotImages[i] = btn.GetComponent<Image>();

            btn.onClick.RemoveAllListeners();
            UnityEventTools.AddIntPersistentListener(btn.onClick, hud.OnClickSelectTool, i);
        }

        panelGo.transform.SetAsLastSibling();

        // 6. Wire GameHudView (giữ đúng các field hiện có, không gán hudFrameImage)
        var hudSo = new SerializedObject(hud);
        SetObjectRef(hudSo, "statusText", statusText);
        SetObjectRef(hudSo, "endGamePanel", panelGo);
        SetObjectRef(hudSo, "endGameText", endGameText);
        SetObjectRef(hudSo, "buyTurnipButton", actionButtons[0]);
        SetObjectRef(hudSo, "sellTurnipButton", actionButtons[1]);
        SetObjectRef(hudSo, "sleepButton", actionButtons[2]);

        var slotsProp = hudSo.FindProperty("toolSlotImages");
        if (slotsProp != null)
        {
            slotsProp.arraySize = slotImages.Length;
            for (int i = 0; i < slotImages.Length; i++)
                slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotImages[i];
        }
        hudSo.ApplyModifiedProperties();
        EditorUtility.SetDirty(hud);

        // 7. Wire GameBootstrap
        var rootGo = GameObject.Find("GameRoot");
        var gridGo = GameObject.Find("FarmGrid");
        var farmerGo = GameObject.Find("Farmer");
        if (rootGo != null && rootGo.TryGetComponent<GameBootstrap>(out var bootstrap))
        {
            var bootSo = new SerializedObject(bootstrap);
            if (gridGo != null)
                SetObjectRef(bootSo, "farmGridView", gridGo.GetComponent<FarmGridView>());
            if (farmerGo != null)
                SetObjectRef(bootSo, "farmerController", farmerGo.GetComponent<FarmerController>());
            SetObjectRef(bootSo, "gameHudView", hud);
            bootSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(rootGo);
        }

        EditorUtility.SetDirty(canvasGo);
        Debug.Log("Build And Wire HUD hoàn tất (không tạo HudTopPanel, đã dọn nút/toolbar cũ và wire đầy đủ).");
    }

    private static void SetObjectRef(SerializedObject so, string propName, Object value)
    {
        var prop = so.FindProperty(propName);
        if (prop != null)
            prop.objectReferenceValue = value;
    }

    private static Text EnsureText(
        Transform parent,
        string name,
        Vector2 pos,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 size)
    {
        Transform existing = parent.Find(name);
        GameObject go;

        if (existing != null)
        {
            go = existing.gameObject;
            if (go.GetComponent<RectTransform>() == null)
            {
                Undo.DestroyObjectImmediate(go);
                go = new GameObject(name, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Recreate " + name);
                go.transform.SetParent(parent, false);
            }
        }
        else
        {
            go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
        }

        var rt = go.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        var txt = go.GetComponent<Text>() ?? go.AddComponent<Text>();
        if (txt.font == null)
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.color = Color.white;
        txt.fontSize = 16;
        EditorUtility.SetDirty(go);
        return txt;
    }

    private static Button CreateCleanButton(Transform parent, string name, string label, Vector2 pos)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);

        var rt = go.AddComponent<RectTransform>();
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(118, 36);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.2f, 0.24f, 0.92f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        var textGo = new GameObject("Text");
        Undo.RegisterCreatedObjectUndo(textGo, "Create Button Text");
        textGo.transform.SetParent(go.transform, false);

        var textRt = textGo.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        var txt = textGo.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.text = label;
        txt.color = Color.white;
        txt.fontSize = 14;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.raycastTarget = false;

        EditorUtility.SetDirty(go);
        return btn;
    }
}