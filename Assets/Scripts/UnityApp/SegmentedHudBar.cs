using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StardewMini.UnityApp
{
    [ExecuteAlways]
    public sealed class SegmentedHudBar : MonoBehaviour
    {
        [Header("Segments")]
        [SerializeField, Min(1)] private int segmentCount = 10;
        [SerializeField] private float spacing = 3f;
        [SerializeField] private float padding = 2f;
        [SerializeField] private Sprite segmentSprite;

        [Header("Colors (Keep Fill Color, Only Deplete Segments)")]
        [SerializeField] private Color filledColor = new Color(0.28f, 0.72f, 0.32f, 1f);
        [SerializeField] private Color emptyColor = new Color(0.16f, 0.12f, 0.09f, 0.75f);
        [SerializeField] private bool hideEmptySegments = false;

        [Header("Optional Frame")]
        [SerializeField] private Image frameBackground;
        [SerializeField] private Color frameColor = new Color(0.12f, 0.08f, 0.05f, 0.85f);

        private readonly List<Image> _segments = new List<Image>();
        private RectTransform _container;

        private void OnEnable()
        {
            RebuildIfNeeded();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!gameObject.activeInHierarchy) return;
            UnityEditor.EditorApplication.delayCall -= DelayedRebuild;
            UnityEditor.EditorApplication.delayCall += DelayedRebuild;
        }

        private void DelayedRebuild()
        {
            if (this == null) return;
            RebuildIfNeeded();
        }
#endif

        [ContextMenu("Rebuild Segments")]
        public void RebuildIfNeeded()
        {
            EnsureContainer();
            SyncSegmentCount();
            ApplyLayout();
        }

        /// <summary>
        /// Cập nhật theo giá trị rời rạc (VD: stamina 7/10 -> bật 7 đoạn đầu, tắt 3 đoạn cuối).
        /// </summary>
        public void SetDiscreteValue(int current, int max)
        {
            RebuildIfNeeded();
            if (_segments.Count == 0) return;

            int activeCount;
            if (max <= 0)
            {
                activeCount = 0;
            }
            else if (max == _segments.Count)
            {
                activeCount = Mathf.Clamp(current, 0, _segments.Count);
            }
            else
            {
                float ratio = Mathf.Clamp01((float)current / max);
                activeCount = Mathf.RoundToInt(ratio * _segments.Count);
            }

            ApplyActiveSegments(activeCount);
        }

        /// <summary>
        /// Cập nhật theo tỉ lệ 0..1 (dùng cho Quota Bar).
        /// </summary>
        public void SetNormalized(float normalized01)
        {
            RebuildIfNeeded();
            if (_segments.Count == 0) return;

            float clamped = Mathf.Clamp01(normalized01);
            int activeCount = Mathf.RoundToInt(clamped * _segments.Count);
            ApplyActiveSegments(activeCount);
        }

        private void ApplyActiveSegments(int activeCount)
        {
            for (int i = 0; i < _segments.Count; i++)
            {
                Image seg = _segments[i];
                if (seg == null) continue;

                bool isFilled = i < activeCount;
                seg.color = isFilled ? filledColor : emptyColor;
                seg.gameObject.SetActive(!hideEmptySegments || isFilled);
            }
        }

        private void EnsureContainer()
        {
            if (frameBackground != null)
            {
                frameBackground.color = frameColor;
                frameBackground.raycastTarget = false;
            }

            Transform existing = transform.Find("SegmentsContainer");
            if (existing == null)
            {
                var go = new GameObject("SegmentsContainer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                go.transform.SetParent(transform, false);
                existing = go.transform;
            }

            _container = existing as RectTransform;
            _container.anchorMin = Vector2.zero;
            _container.anchorMax = Vector2.one;
            _container.pivot = new Vector2(0.5f, 0.5f);
            _container.offsetMin = new Vector2(padding, padding);
            _container.offsetMax = new Vector2(-padding, -padding);
            _container.localScale = Vector3.one;
            _container.localRotation = Quaternion.identity;

            var layout = _container.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.padding = new RectOffset(0, 0, 0, 0);
        }

        private void SyncSegmentCount()
        {
            _segments.Clear();

            for (int i = _container.childCount - 1; i >= 0; i--)
            {
                Transform child = _container.GetChild(i);
                if (i >= segmentCount)
                {
#if UNITY_EDITOR
                    if (!Application.isPlaying)
                        UnityEditor.Undo.DestroyObjectImmediate(child.gameObject);
                    else
                        Destroy(child.gameObject);
#else
                    Destroy(child.gameObject);
#endif
                }
            }

            for (int i = 0; i < segmentCount; i++)
            {
                GameObject segGo;
                if (i < _container.childCount)
                {
                    segGo = _container.GetChild(i).gameObject;
                }
                else
                {
                    segGo = new GameObject($"Seg_{i + 1:00}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    segGo.transform.SetParent(_container, false);
                }

                segGo.name = $"Seg_{i + 1:00}";
                var rt = segGo.GetComponent<RectTransform>();
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;

                var img = segGo.GetComponent<Image>();
                img.sprite = segmentSprite;
                img.type = segmentSprite != null && HasNineSlice(segmentSprite) ? Image.Type.Sliced : Image.Type.Simple;
                img.raycastTarget = false;

                var le = segGo.GetComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.flexibleHeight = 1f;

                _segments.Add(img);
            }
        }

        private void ApplyLayout()
        {
            if (_container == null) return;
            _container.offsetMin = new Vector2(padding, padding);
            _container.offsetMax = new Vector2(-padding, -padding);

            var layout = _container.GetComponent<HorizontalLayoutGroup>();
            if (layout != null)
                layout.spacing = spacing;

            for (int i = 0; i < _segments.Count; i++)
            {
                Image seg = _segments[i];
                if (seg == null) continue;
                seg.sprite = segmentSprite;
                seg.type = segmentSprite != null && HasNineSlice(segmentSprite) ? Image.Type.Sliced : Image.Type.Simple;
                if (!Application.isPlaying)
                    seg.color = filledColor;
            }
        }

        private static bool HasNineSlice(Sprite sprite)
        {
            if (sprite == null) return false;
            Vector4 b = sprite.border;
            return b != Vector4.zero && (b.x + b.z) < sprite.rect.width && (b.y + b.w) < sprite.rect.height;
        }
    }
}