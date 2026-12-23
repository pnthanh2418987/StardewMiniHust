using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp.Editor
{
    public static class ImportBitmapFontMain
    {
        private const string FontFolder = "Assets/Fonts"; // đổi nếu bạn đặt font ở thư mục khác
        private const string PngPath = FontFolder + "/font_main.png";
        private const string FntPath = FontFolder + "/font_main.fnt";
        private const string FontAssetPath = FontFolder + "/font_main.fontsettings";
        private const string MatAssetPath = FontFolder + "/font_main.mat";

        [MenuItem("Tools/StardewMini/Build Bitmap Font (font_main)")]
        public static void BuildFont()
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PngPath);
            if (tex == null)
            {
                Debug.LogError($"[BitmapFont] Không tìm thấy {PngPath}");
                return;
            }

            // 1. Đảm bảo texture là Point filter, không nén, có alpha/mask sạch
            TextureImporter importer = AssetImporter.GetAtPath(PngPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PngPath);
            }

            // 2. Tạo Material dùng Unlit/Transparent hoặc UI/Default để tint màu chữ (đen/trắng)
            Shader shader = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatAssetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MatAssetPath);
            }
            mat.shader = shader;
            mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);

            // 3. Parse glyphs từ .fnt (ưu tiên) hoặc fallback từ JSON/bảng mặc định
            int lineHeight = 10;
            int texW = tex.width > 0 ? tex.width : 128;
            int texH = tex.height > 0 ? tex.height : 64;
            List<CharacterInfo> chars = LoadCharactersFromFnt(FntPath, texW, texH, ref lineHeight);

            Font fontAsset = AssetDatabase.LoadAssetAtPath<Font>(FontAssetPath);
            if (fontAsset == null)
            {
                fontAsset = new Font("font_main");
                AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            }

            fontAsset.material = mat;
            fontAsset.characterInfo = chars.ToArray();

            // Gán lineHeight qua SerializedObject (tránh lỗi read-only ở một số bản Unity)
            SerializedObject fso = new SerializedObject(fontAsset);
            SerializedProperty lineHeightProp = fso.FindProperty("m_LineSpacing");
            if (lineHeightProp != null)
            {
                lineHeightProp.floatValue = lineHeight;
                fso.ApplyModifiedProperties();
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();

            // 4. Áp font cho toàn bộ Text trên Canvas (trừ EndGameText nếu muốn giữ riêng)
            Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Text[] texts = canvas.GetComponentsInChildren<Text>(true);
                foreach (Text t in texts)
                {
                    if (t == null) continue;
                    Undo.RecordObject(t, "Apply font_main");
                    t.font = fontAsset;
                    t.material = mat;
                    EditorUtility.SetDirty(t);
                }
            }

            Debug.Log($"[BitmapFont] Đã tạo {FontAssetPath} ({chars.Count} glyphs) và áp cho Canvas.");
        }

        private static List<CharacterInfo> LoadCharactersFromFnt(string path, int texW, int texH, ref int lineHeight)
        {
            var list = new List<CharacterInfo>();
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[BitmapFont] Không thấy {path}, hãy đặt font_main.fnt cạnh font_main.png để đủ 105 glyph.");
                return list;
            }

            string[] lines = File.ReadAllLines(path);
            Regex charRegex = new Regex(
                @"char\s+id=(?<id>\d+)\s+x=(?<x>\d+)\s+y=(?<y>\d+)\s+width=(?<w>\d+)\s+height=(?<h>\d+)\s+xoffset=(?<xo>-?\d+)\s+yoffset=(?<yo>-?\d+)\s+xadvance=(?<adv>-?\d+)",
                RegexOptions.Compiled);

            foreach (string line in lines)
            {
                if (line.StartsWith("common "))
                {
                    Match m = Regex.Match(line, @"lineHeight=(\d+)");
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int lh))
                        lineHeight = lh;
                    continue;
                }

                Match cm = charRegex.Match(line);
                if (!cm.Success) continue;

                int id = int.Parse(cm.Groups["id"].Value, CultureInfo.InvariantCulture);
                float x = float.Parse(cm.Groups["x"].Value, CultureInfo.InvariantCulture);
                float y = float.Parse(cm.Groups["y"].Value, CultureInfo.InvariantCulture);
                float w = float.Parse(cm.Groups["w"].Value, CultureInfo.InvariantCulture);
                float h = float.Parse(cm.Groups["h"].Value, CultureInfo.InvariantCulture);
                float xo = float.Parse(cm.Groups["xo"].Value, CultureInfo.InvariantCulture);
                float yo = float.Parse(cm.Groups["yo"].Value, CultureInfo.InvariantCulture);
                int adv = int.Parse(cm.Groups["adv"].Value, CultureInfo.InvariantCulture);

                // Unity UV: y=0 ở đáy texture
                float u0 = x / texW;
                float u1 = (x + w) / texW;
                float v1 = 1f - (y / texH);
                float v0 = 1f - ((y + h) / texH);

                var info = new CharacterInfo
                {
                    index = id,
                    uv = new Rect(u0, v0, u1 - u0, v1 - v0),
                    vert = new Rect(xo, -yo - h, w, h),
                    advance = adv,
                    flipped = false
                };
                list.Add(info);
            }

            return list;
        }
    }
}