using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using StardewMini.Core.Domain;
using StardewMini.Core.Systems;
using UnityEngine;

namespace StardewMini.UnityApp
{
    public sealed class FarmGridView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer tilePrefab;
        [SerializeField] private float tileSize = 1f;

        [Header("Pixel Snap & Seam Guard")]
        [SerializeField] private bool lockGridYPosition = true;
        [SerializeField] private float lockedGridY = -3.1f;
        [SerializeField] private bool snapRootToPixel = false;
        [SerializeField] private bool snapIndividualTiles = false;
        [SerializeField] private float pixelsPerUnit = 16f;
        [SerializeField] private float tileScaleOverlap = 1.004f;

        [Header("Soil Sprites (Fallback to colors if null)")]
        [SerializeField] private Sprite grassSprite;
        [SerializeField] private Sprite[] grassVariants;
        [SerializeField] private int grassVariantSeed = 1337;
        [SerializeField] private Sprite tilledSprite;
        [SerializeField] private Sprite wateredSprite;

        [Header("Soil Colors")]
        [SerializeField] private Color grassColor = new Color(0.36f, 0.66f, 0.28f);
        [SerializeField] private Color tilledColor = new Color(0.56f, 0.39f, 0.24f);
        [SerializeField] private Color wateredColor = new Color(0.31f, 0.20f, 0.12f);
        [SerializeField] private Color rainTint = new Color(0.84f, 0.92f, 1.00f, 1f);

        [Header("Turnip Growth Sprites (Optional)")]
        [SerializeField] private Sprite seedSprite;
        [SerializeField] private Sprite sproutSprite;
        [SerializeField] private Sprite growingSprite;
        [SerializeField] private Sprite matureSprite;

        [Header("Crop Fallback Colors & Base Settings")]
        [SerializeField] private Color growingCropColor = new Color(0.20f, 0.85f, 0.35f);
        [SerializeField] private Color matureCropColor = new Color(0.98f, 0.78f, 0.15f);
        [SerializeField] private float cropBaseScale = 1.00f;
        [SerializeField] private float cropZOffset = -0.05f;
        [SerializeField] private bool popOnStageChange = true;
        [SerializeField] private bool logCropStageDebug = false;

        [Header("Crop Per-Stage Settings (0:Seed, 1:Sprout, 2:Growing, 3:Mature)")]
        [SerializeField] private float[] cropStageScales = { 0.68f, 0.82f, 0.96f, 1.12f };
        [SerializeField]
        private Vector2[] cropStageOffsets =
        {
            Vector2.zero,
            Vector2.zero,
            Vector2.zero,
            Vector2.zero
        };

        private readonly Dictionary<GridCoord, SpriteRenderer> _soilRenderers = new Dictionary<GridCoord, SpriteRenderer>();
        private readonly Dictionary<GridCoord, SpriteRenderer> _cropRenderers = new Dictionary<GridCoord, SpriteRenderer>();
        private readonly Dictionary<GridCoord, int> _lastCropStage = new Dictionary<GridCoord, int>();
        private readonly Dictionary<GridCoord, Coroutine> _popCoroutines = new Dictionary<GridCoord, Coroutine>();

        private static readonly HashSet<Type> _loggedCropTypes = new HashSet<Type>();

        private GameSession _session;

        public void Bind(GameSession session)
        {
            _session = session;
            RebuildGrid(session?.Grid);
        }

        public void RebuildGrid(FarmGrid grid)
        {
            ClearGrid();
            if (grid == null || tilePrefab == null) return;

            ApplyRootPositionLock();

            Vector3 tileScale = Vector3.one * (tileSize * tileScaleOverlap);

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var coord = new GridCoord(x, y);
                    Vector3 worldPos = GridToWorld(coord);

                    SpriteRenderer soilSr = Instantiate(tilePrefab, worldPos, Quaternion.identity, transform);
                    soilSr.name = $"Tile_{x}_{y}";
                    soilSr.sortingOrder = 0;
                    soilSr.transform.localScale = tileScale;
                    _soilRenderers[coord] = soilSr;

                    SpriteRenderer cropSr = Instantiate(tilePrefab, soilSr.transform);
                    cropSr.name = $"Crop_{x}_{y}";
                    cropSr.transform.localPosition = new Vector3(0f, 0f, cropZOffset);
                    cropSr.transform.localScale = Vector3.one * cropBaseScale;
                    cropSr.sortingOrder = 5;
                    cropSr.enabled = false;
                    _cropRenderers[coord] = cropSr;

                    _lastCropStage[coord] = -1;
                }
            }

            RefreshAll(grid);
        }

        public void RefreshAll(FarmGrid grid)
        {
            if (grid == null) return;

            ApplyRootPositionLock();

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var coord = new GridCoord(x, y);
                    RefreshTile(grid.GetTile(x, y), coord);
                }
            }
        }

        public void RefreshTile(FarmTile tile, GridCoord coord)
        {
            if (tile == null) return;

            bool isRainy = _session?.TimeWeather?.CurrentWeather == WeatherType.Rainy;

            SpriteRenderer soilSr = null;
            if (_soilRenderers.TryGetValue(coord, out soilSr) && soilSr != null)
            {
                soilSr.transform.position = GridToWorld(coord);
                soilSr.transform.localScale = Vector3.one * (tileSize * tileScaleOverlap);

                Sprite chosenSoil = tile.SoilState switch
                {
                    SoilState.Tilled => tilledSprite,
                    SoilState.Watered => wateredSprite,
                    _ => ResolveGrassVariant(coord)
                };

                if (chosenSoil != null)
                {
                    soilSr.sprite = chosenSoil;
                    soilSr.color = (isRainy && tile.SoilState == SoilState.Tilled)
                        ? new Color(0.75f, 0.82f, 0.90f, 1f)
                        : Color.white;
                }
                else
                {
                    Color baseColor = tile.SoilState switch
                    {
                        SoilState.Tilled => tilledColor,
                        SoilState.Watered => wateredColor,
                        _ => grassColor
                    };
                    soilSr.color = isRainy ? baseColor * rainTint : baseColor;
                }
            }

            if (_cropRenderers.TryGetValue(coord, out SpriteRenderer cropSr) && cropSr != null)
            {
                CropBase crop = tile.Crop;
                if (!tile.HasCrop || crop == null)
                {
                    cropSr.enabled = false;
                    _lastCropStage[coord] = -1;
                    return;
                }

                cropSr.enabled = true;
                int stage = ComputeCropStage(crop);

                if (logCropStageDebug)
                {
                    int age = ReadNumericMember(crop, "CurrentAgeDays");
                    int days = Math.Max(1, ReadNumericMember(crop, "DaysToGrow"));
                    Debug.Log($"[CropStage] {coord} Age={age}/{days} Mature={crop.IsMature} Stage={stage}");
                }

                Sprite stageSprite = ResolveCropSprite(stage);
                if (stageSprite != null)
                {
                    cropSr.sprite = stageSprite;
                    cropSr.color = Color.white;
                }
                else
                {
                    cropSr.color = crop.IsMature ? matureCropColor : growingCropColor;
                }

                float stageScale = (cropStageScales != null && stage >= 0 && stage < cropStageScales.Length)
                    ? cropStageScales[stage]
                    : 1f;

                Vector2 stageOffset = (cropStageOffsets != null && stage >= 0 && stage < cropStageOffsets.Length)
                    ? cropStageOffsets[stage]
                    : Vector2.zero;

                float invTile = tileSize > 0.0001f ? 1f / tileSize : 1f;
                Vector3 localPos = new Vector3(
                    stageOffset.x * invTile,
                    stageOffset.y * invTile,
                    cropZOffset * invTile
                );
                cropSr.transform.localPosition = snapIndividualTiles ? SnapVector(localPos) : localPos;

                Vector3 baseScale = Vector3.one * (cropBaseScale * stageScale);

                int prevStage = _lastCropStage.TryGetValue(coord, out int s) ? s : -1;
                _lastCropStage[coord] = stage;

                if (popOnStageChange && prevStage != -1 && prevStage != stage && isActiveAndEnabled)
                {
                    TriggerPop(coord, cropSr, baseScale);
                }
                else
                {
                    cropSr.transform.localScale = baseScale;
                }
            }
        }

        private void ApplyRootPositionLock()
        {
            Vector3 pos = transform.position;
            if (snapRootToPixel)
            {
                pos = SnapVector(pos);
            }
            if (lockGridYPosition)
            {
                pos.y = lockedGridY;
            }
            transform.position = pos;
        }

        private Vector3 SnapVector(Vector3 v)
        {
            if (pixelsPerUnit <= 0.0001f) return v;
            float unit = 1f / pixelsPerUnit;
            return new Vector3(
                Mathf.Round(v.x / unit) * unit,
                Mathf.Round(v.y / unit) * unit,
                v.z
            );
        }

        private Sprite ResolveGrassVariant(GridCoord coord)
        {
            if (grassVariants != null && grassVariants.Length > 0)
            {
                unchecked
                {
                    int hash = coord.X * 73856093 ^ coord.Y * 19349663 ^ grassVariantSeed * 83492791;
                    int idx = (hash & int.MaxValue) % grassVariants.Length;
                    Sprite picked = grassVariants[idx];
                    if (picked != null) return picked;
                }
            }
            return grassSprite;
        }

        private static int ComputeCropStage(CropBase crop)
        {
            if (crop == null) return 0;
            LogCropMembersOnce(crop);

            if (crop.IsMature) return 3;

            int explicitStage = ReadNumericMember(
                crop,
                "Stage", "GrowthStage", "CurrentStage", "VisualStage", "CropStage"
            );
            if (explicitStage > 0)
                return Mathf.Clamp(explicitStage, 0, 3);

            float progress = ReadFloatMember(
                crop,
                "GrowthProgress", "Progress", "NormalizedGrowth", "GrowthRatio"
            );
            if (progress > 0f)
            {
                if (progress < 0.34f) return 1;
                if (progress < 0.85f) return 2;
                return 3;
            }

            int grown = ReadNumericMember(
                crop,
                "CurrentAgeDays", "DaysGrown", "AgeDays", "GrowthDays",
                "CurrentGrowthDays", "DaysWatered", "WateredDays", "GrownDays", "ElapsedDays"
            );
            int total = Math.Max(
                1,
                ReadNumericMember(
                    crop,
                    "DaysToGrow", "RequiredDays", "GrowthDuration",
                    "MaxGrowthDays", "HarvestDays", "DaysNeeded", "TotalDays"
                )
            );

            if (grown <= 0) return 0;

            float ratio = (float)grown / total;
            if (ratio < 0.34f) return 1;
            if (ratio < 0.85f) return 2;
            return 3;
        }

        private static void LogCropMembersOnce(CropBase crop)
        {
            if (crop == null) return;
            Type t = crop.GetType();
            if (!_loggedCropTypes.Add(t)) return;

            var names = new List<string>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var p in t.GetProperties(flags)) names.Add($"{p.Name}:{p.PropertyType.Name}");
            foreach (var f in t.GetFields(flags)) names.Add($"{f.Name}:{f.FieldType.Name}");
            Debug.Log($"[CropMembers] {t.Name} -> {string.Join(", ", names)}");
        }

        private static int ReadNumericMember(object instance, params string[] memberNames)
        {
            if (instance == null) return 0;
            Type type = instance.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (string name in memberNames)
            {
                PropertyInfo prop = type.GetProperty(name, flags);
                if (prop != null && prop.GetIndexParameters().Length == 0)
                {
                    object val = prop.GetValue(instance);
                    if (TryConvertToInt(val, out int result)) return result;
                }

                FieldInfo field = type.GetField(name, flags);
                if (field != null)
                {
                    object val = field.GetValue(instance);
                    if (TryConvertToInt(val, out int result)) return result;
                }
            }

            return 0;
        }

        private static float ReadFloatMember(object instance, params string[] memberNames)
        {
            if (instance == null) return 0f;
            Type type = instance.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            foreach (string name in memberNames)
            {
                PropertyInfo prop = type.GetProperty(name, flags);
                if (prop != null && prop.GetIndexParameters().Length == 0)
                {
                    object val = prop.GetValue(instance);
                    if (val is float f) return f;
                    if (val is double d) return (float)d;
                }

                FieldInfo field = type.GetField(name, flags);
                if (field != null)
                {
                    object val = field.GetValue(instance);
                    if (val is float f) return f;
                    if (val is double d) return (float)d;
                }
            }

            return 0f;
        }

        private static bool TryConvertToInt(object val, out int result)
        {
            switch (val)
            {
                case null:
                    result = 0;
                    return false;
                case Enum e:
                    result = Convert.ToInt32(e);
                    return true;
                case int i:
                    result = i;
                    return true;
                case float f:
                    result = Mathf.FloorToInt(f);
                    return true;
                case double d:
                    result = Mathf.FloorToInt((float)d);
                    return true;
                case short s:
                    result = s;
                    return true;
                case byte b:
                    result = b;
                    return true;
                default:
                    result = 0;
                    return false;
            }
        }

        private Sprite ResolveCropSprite(int stage)
        {
            return stage switch
            {
                0 => seedSprite ?? sproutSprite ?? growingSprite ?? matureSprite,
                1 => sproutSprite ?? growingSprite ?? matureSprite ?? seedSprite,
                2 => growingSprite ?? matureSprite ?? sproutSprite ?? seedSprite,
                _ => matureSprite ?? growingSprite ?? sproutSprite ?? seedSprite
            };
        }

        private void TriggerPop(GridCoord coord, SpriteRenderer target, Vector3 baseScale)
        {
            if (_popCoroutines.TryGetValue(coord, out Coroutine running) && running != null)
            {
                StopCoroutine(running);
            }
            _popCoroutines[coord] = StartCoroutine(PopRoutine(coord, target, baseScale));
        }

        private IEnumerator PopRoutine(GridCoord coord, SpriteRenderer target, Vector3 baseScale)
        {
            if (target == null) yield break;

            const float duration = 0.16f;
            float elapsed = 0f;
            Vector3 peakScale = baseScale * 1.18f;

            while (elapsed < duration)
            {
                if (target == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float curve = 1f - Mathf.Abs(t * 2f - 1f);
                target.transform.localScale = Vector3.Lerp(baseScale, peakScale, curve);
                yield return null;
            }

            if (target != null)
                target.transform.localScale = baseScale;

            _popCoroutines.Remove(coord);
        }

        public Vector3 GridToWorld(GridCoord coord)
        {
            Vector3 pos = transform.position + new Vector3(coord.X * tileSize, coord.Y * tileSize, 0f);
            return snapIndividualTiles ? SnapVector(pos) : pos;
        }

        public bool TryWorldToGrid(Vector3 worldPos, out GridCoord coord)
        {
            Vector3 local = worldPos - transform.position;
            int x = Mathf.FloorToInt(local.x / tileSize + 0.5f);
            int y = Mathf.FloorToInt(local.y / tileSize + 0.5f);

            coord = new GridCoord(x, y);
            FarmGrid grid = _session?.Grid;
            return grid != null && grid.InBounds(x, y);
        }

        private void ClearGrid()
        {
            foreach (var coroutine in _popCoroutines.Values)
            {
                if (coroutine != null) StopCoroutine(coroutine);
            }
            _popCoroutines.Clear();
            _lastCropStage.Clear();

            foreach (var sr in _soilRenderers.Values)
            {
                if (sr != null) Destroy(sr.gameObject);
            }
            foreach (var sr in _cropRenderers.Values)
            {
                if (sr != null) Destroy(sr.gameObject);
            }

            _soilRenderers.Clear();
            _cropRenderers.Clear();
        }
    }
}