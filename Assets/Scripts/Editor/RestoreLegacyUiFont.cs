using StardewMini.UnityApp;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class RestoreLegacyUiFont
{
    [MenuItem("Tools/StardewMini/Restore Legacy UI Font")]
    public static void Restore()
    {
        Font legacyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (legacyFont == null)
        {
            Debug.LogError("[RestoreFont] Không tìm thấy LegacyRuntime.ttf");
            return;
        }

        var hud = Object.FindAnyObjectByType<GameHudView>();
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("[RestoreFont] Không tìm thấy Canvas.");
            return;
        }

        Text[] texts = canvas.GetComponentsInChildren<Text>(true);
        int count = 0;
        foreach (Text t in texts)
        {
            if (t == null) continue;
            Undo.RecordObject(t, "Restore LegacyRuntime Font");
            t.font = legacyFont;
            t.material = null;
            EditorUtility.SetDirty(t);
            count++;
        }

        Debug.Log($"[RestoreFont] Đã khôi phục LegacyRuntime.ttf cho {count} Text.");
    }
}