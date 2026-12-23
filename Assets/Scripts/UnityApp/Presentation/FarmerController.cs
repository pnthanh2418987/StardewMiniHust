using System;
using System.Collections;
using System.Reflection;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;
using StardewMini.Core.Systems;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StardewMini.UnityApp
{
    public sealed class FarmerController : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private string selectedSeedId = "turnip";
        [SerializeField] private QteTimingController qteController;

        [Header("Adjacent Placement")]
        [SerializeField] private bool standAdjacentToGrid = true;
        [SerializeField] private Vector2Int adjacentOffset = new Vector2Int(1, 0);

        [Header("Animation")]
        [SerializeField] private Animator farmerAnimator;
        [SerializeField] private float actionResetDelay = 0.08f;

        private static readonly int DirXHash = Animator.StringToHash("DirX");
        private static readonly int DirYHash = Animator.StringToHash("DirY");
        private static readonly int ActionHash = Animator.StringToHash("Action");

        private GameSession _session;
        private FarmGridView _gridView;
        private GameHudView _hudView;
        private DayTransitionOverlay _dayOverlay;
        private bool _isQteRunning;
        private GridCoord _currentDisplayCoord;
        private Coroutine _resetActionCoroutine;

        private static Sprite _fallbackFarmerSprite;

        private static bool _reflectionInitialized;
        private static bool _inputSystemAvailable;
        private static PropertyInfo _keyboardCurrentProp;
        private static PropertyInfo _mouseCurrentProp;
        private static PropertyInfo _mousePositionProp;
        private static PropertyInfo _mouseLeftButtonProp;
        private static PropertyInfo _wasPressedThisFrameProp;
        private static MethodInfo _readVector2Method;
        private static PropertyInfo _digit1Prop;
        private static PropertyInfo _digit2Prop;
        private static PropertyInfo _digit3Prop;
        private static PropertyInfo _digit4Prop;

        public string SelectedSeedId
        {
            get => selectedSeedId;
            set => selectedSeedId = value;
        }

        private void Awake()
        {
            EnsureAnimator();
            EnsureFarmerVisual();
        }

        public void Bind(GameSession session, FarmGridView gridView, GameHudView hudView)
        {
            _session = session;
            _gridView = gridView;
            _hudView = hudView;
            if (targetCamera == null) targetCamera = Camera.main;
            if (qteController == null) qteController = FindAnyObjectByType<QteTimingController>();
            if (_dayOverlay == null) _dayOverlay = FindAnyObjectByType<DayTransitionOverlay>();
            EnsureAnimator();
            EnsureFarmerVisual();
            SyncFromSession();
        }

        public void SyncFromSession()
        {
            if (_session?.Farmer == null || _gridView == null) return;
            EnsureFarmerVisual();
            transform.position = ComputeFarmerWorldPosition(_session.Farmer.Position, out _currentDisplayCoord);
        }

        private Vector3 ComputeFarmerWorldPosition(GridCoord targetCoord, out GridCoord displayCoord)
        {
            displayCoord = targetCoord;

            if (standAdjacentToGrid && _session?.Grid != null)
            {
                int w = _session.Grid.Width;
                int h = _session.Grid.Height;

                Vector2Int[] candidates =
                {
                    new Vector2Int(targetCoord.X + adjacentOffset.x, targetCoord.Y + adjacentOffset.y),
                    new Vector2Int(targetCoord.X - adjacentOffset.x, targetCoord.Y - adjacentOffset.y),
                    new Vector2Int(targetCoord.X + 1, targetCoord.Y),
                    new Vector2Int(targetCoord.X - 1, targetCoord.Y),
                    new Vector2Int(targetCoord.X, targetCoord.Y + 1),
                    new Vector2Int(targetCoord.X, targetCoord.Y - 1)
                };

                foreach (var c in candidates)
                {
                    if (c.x >= 0 && c.x < w && c.y >= 0 && c.y < h &&
                        (c.x != targetCoord.X || c.y != targetCoord.Y))
                    {
                        displayCoord = new GridCoord(c.x, c.y);
                        break;
                    }
                }
            }

            return _gridView.GridToWorld(displayCoord) + new Vector3(0f, 0f, -0.2f);
        }

        private void EnsureAnimator()
        {
            if (farmerAnimator == null)
                farmerAnimator = GetComponent<Animator>();
        }

        private void UpdateFacingDirection(GridCoord targetCoord)
        {
            EnsureAnimator();
            if (farmerAnimator == null || _session?.Farmer == null) return;

            int dx = targetCoord.X - _currentDisplayCoord.X;
            int dy = targetCoord.Y - _currentDisplayCoord.Y;

            float dirX = 0f;
            float dirY = -1f; // mặc định nhìn xuống

            // Ưu tiên Up/Down trước; chỉ dùng Left/Right khi không có lệch trục Y
            if (dy != 0)
            {
                dirX = 0f;
                dirY = dy > 0 ? 1f : -1f;
            }
            else if (dx != 0)
            {
                dirX = dx > 0 ? 1f : -1f;
                dirY = 0f;
            }

            farmerAnimator.SetFloat(DirXHash, dirX);
            farmerAnimator.SetFloat(DirYHash, dirY);
        }

        private void PlayToolAnimation(string toolName, GridCoord targetCoord)
        {
            EnsureAnimator();
            if (farmerAnimator == null) return;

            UpdateFacingDirection(targetCoord);

            int action = 0;
            if (!string.IsNullOrEmpty(toolName))
            {
                if (toolName.IndexOf("Hoe", StringComparison.OrdinalIgnoreCase) >= 0) action = 1;
                else if (toolName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0) action = 2;
            }

            if (_resetActionCoroutine != null)
            {
                StopCoroutine(_resetActionCoroutine);
                _resetActionCoroutine = null;
            }

            farmerAnimator.SetInteger(ActionHash, action);
        }

        private void ScheduleResetAnimationToIdle()
        {
            EnsureAnimator();
            if (farmerAnimator == null) return;

            if (_resetActionCoroutine != null)
                StopCoroutine(_resetActionCoroutine);

            _resetActionCoroutine = StartCoroutine(ResetActionAfterDelay());
        }

        private IEnumerator ResetActionAfterDelay()
        {
            yield return new WaitForSeconds(actionResetDelay);
            if (farmerAnimator != null)
                farmerAnimator.SetInteger(ActionHash, 0);
            _resetActionCoroutine = null;
        }

        private void ResetAnimationImmediate()
        {
            if (_resetActionCoroutine != null)
            {
                StopCoroutine(_resetActionCoroutine);
                _resetActionCoroutine = null;
            }

            if (farmerAnimator != null)
                farmerAnimator.SetInteger(ActionHash, 0);
        }

        private void EnsureFarmerVisual()
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();

            if (sr.sprite == null)
            {
                if (_fallbackFarmerSprite == null)
                {
                    var tex = new Texture2D(16, 16);
                    var colors = new Color[16 * 16];
                    for (int y = 0; y < 16; y++)
                    {
                        for (int x = 0; x < 16; x++)
                        {
                            bool border = x == 0 || x == 15 || y == 0 || y == 15;
                            colors[y * 16 + x] = border
                                ? new Color(0.20f, 0.14f, 0.05f, 1f)
                                : new Color(0.98f, 0.82f, 0.25f, 1f);
                        }
                    }
                    tex.SetPixels(colors);
                    tex.filterMode = FilterMode.Point;
                    tex.Apply();
                    _fallbackFarmerSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
                }

                sr.sprite = _fallbackFarmerSprite;
                if (transform.localScale == Vector3.one)
                {
                    transform.localScale = new Vector3(0.85f, 0.85f, 1f);
                }
            }

            sr.sortingOrder = Mathf.Max(sr.sortingOrder, 20);
        }

        public void AbortActiveQte()
        {
            if (!_isQteRunning) return;
            _isQteRunning = false;
            qteController?.CancelQte();
            ResetAnimationImmediate();
        }

        public void EquipHoe() => SetTool(new HoeToolStrategy(2));
        public void EquipWateringCan() => SetTool(new WateringCanStrategy(1));
        public void EquipSeedPlanter() => SetTool(new SeedPlanterStrategy(_session.CropFactory));
        public void EquipScythe() => SetTool(new ScytheHarvestStrategy(1));

        private void SetTool(IToolStrategy strategy)
        {
            if (_session?.Farmer == null) return;
            _session.Farmer.EquipTool(strategy);
            _hudView?.Refresh(_session);
        }

        private void OnDisable()
        {
            AbortActiveQte();
        }

        private void Update()
        {
            if (_session == null || _session.State != GameState.Playing || _gridView == null) return;
            if (_isQteRunning) return;

            EnsureInputSystemReflection();
            if (!_inputSystemAvailable) return;

            HandleHotkeys();
            HandlePointerClick();
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static void EnsureInputSystemReflection()
        {
            if (_reflectionInitialized) return;
            _reflectionInitialized = true;

            Type keyboardType = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
            Type mouseType = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
            Type buttonControlType = Type.GetType("UnityEngine.InputSystem.Controls.ButtonControl, Unity.InputSystem");
            Type vector2ControlType = Type.GetType("UnityEngine.InputSystem.Controls.Vector2Control, Unity.InputSystem");

            if (keyboardType == null || mouseType == null || buttonControlType == null) return;

            _keyboardCurrentProp = keyboardType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            _mouseCurrentProp = mouseType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            _mousePositionProp = mouseType.GetProperty("position", BindingFlags.Public | BindingFlags.Instance);
            _mouseLeftButtonProp = mouseType.GetProperty("leftButton", BindingFlags.Public | BindingFlags.Instance);
            _wasPressedThisFrameProp = buttonControlType.GetProperty("wasPressedThisFrame", BindingFlags.Public | BindingFlags.Instance);

            _digit1Prop = keyboardType.GetProperty("digit1Key", BindingFlags.Public | BindingFlags.Instance);
            _digit2Prop = keyboardType.GetProperty("digit2Key", BindingFlags.Public | BindingFlags.Instance);
            _digit3Prop = keyboardType.GetProperty("digit3Key", BindingFlags.Public | BindingFlags.Instance);
            _digit4Prop = keyboardType.GetProperty("digit4Key", BindingFlags.Public | BindingFlags.Instance);

            if (vector2ControlType != null)
            {
                _readVector2Method = vector2ControlType.GetMethod(
                    "ReadValue",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    Type.EmptyTypes,
                    null);
            }

            _inputSystemAvailable =
                _keyboardCurrentProp != null &&
                _mouseCurrentProp != null &&
                _mousePositionProp != null &&
                _mouseLeftButtonProp != null &&
                _wasPressedThisFrameProp != null &&
                _readVector2Method != null;
        }

        private void HandleHotkeys()
        {
            object keyboard = _keyboardCurrentProp?.GetValue(null);
            if (keyboard == null) return;

            if (IsPressed(keyboard, _digit1Prop)) EquipHoe();
            else if (IsPressed(keyboard, _digit2Prop)) EquipWateringCan();
            else if (IsPressed(keyboard, _digit3Prop)) EquipSeedPlanter();
            else if (IsPressed(keyboard, _digit4Prop)) EquipScythe();
        }

        private static bool IsPressed(object instance, PropertyInfo controlProp)
        {
            object control = controlProp?.GetValue(instance);
            if (control == null) return false;

            object pressed = _wasPressedThisFrameProp.GetValue(control);
            return pressed is bool b && b;
        }

        private void HandlePointerClick()
        {
            object mouse = _mouseCurrentProp?.GetValue(null);
            if (mouse == null) return;

            object leftButton = _mouseLeftButtonProp.GetValue(mouse);
            if (leftButton == null) return;

            object pressed = _wasPressedThisFrameProp.GetValue(leftButton);
            if (!(pressed is bool isPressed) || !isPressed) return;

            if (IsPointerOverUi())
            {
                Debug.Log("[QTE] Blocked by UI (IsPointerOverGameObject == true).");
                return;
            }

            object positionControl = _mousePositionProp.GetValue(mouse);
            if (positionControl == null) return;

            object posObj = _readVector2Method.Invoke(positionControl, null);
            if (!(posObj is Vector2 screenPos)) return;

            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            float depth = Mathf.Abs(targetCamera.transform.position.z);
            Vector3 world = targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, depth));
            if (!_gridView.TryWorldToGrid(world, out GridCoord coord)) return;

            int dayBeforeQte = _session.TimeWeather?.Day ?? 0;
            _session.Farmer.MoveTo(coord, _session.Grid);
            SyncFromSession();

            string toolName = _session.Farmer.EquippedTool?.ToolName ?? "Tool";
            PlayToolAnimation(toolName, coord);

            if (qteController == null)
            {
                qteController = FindAnyObjectByType<QteTimingController>();
                if (qteController == null)
                {
                    Debug.LogWarning("[QTE] Not found in scene -> auto-creating QteTimingController on FarmerController.");
                    qteController = gameObject.AddComponent<QteTimingController>();
                }
            }

            if (!qteController.EnableQte)
            {
                Debug.LogWarning("[QTE] QteTimingController.EnableQte is FALSE -> running without QTE.");
                ExecuteTool(coord, QteRating.Good, dayBeforeQte);
                return;
            }

            Debug.Log($"[QTE] BeginQte: {toolName} at ({coord.X},{coord.Y})");
            _isQteRunning = true;
            qteController.BeginQte(toolName, rating =>
            {
                if (!_isQteRunning) return;
                _isQteRunning = false;
                ExecuteTool(coord, rating, dayBeforeQte);
            });
        }

        private void ExecuteTool(GridCoord coord, QteRating rating, int dayBeforeQte)
        {
            if (_session == null || _session.State != GameState.Playing)
            {
                ResetAnimationImmediate();
                return;
            }

            int prevGold = _session.Farmer?.Gold ?? 0;
            int prevStamina = _session.Farmer?.Stamina ?? 0;
            int staminaCost = _session.Farmer?.EquippedTool?.StaminaCost ?? 0;
            bool likelyExhausted = prevStamina <= staminaCost || prevStamina <= 0;

            if (_dayOverlay == null)
                _dayOverlay = FindAnyObjectByType<DayTransitionOverlay>();

            if (likelyExhausted)
                _dayOverlay?.NotifyPassOut();

            _session.UseToolAtWithQte(coord, rating, Time.time, selectedSeedId, out _);

            int dayAfter = _session.TimeWeather?.Day ?? dayBeforeQte;
            if (dayAfter != dayBeforeQte)
            {
                for (int y = 0; y < _session.Grid.Height; y++)
                {
                    for (int x = 0; x < _session.Grid.Width; x++)
                    {
                        var c = new GridCoord(x, y);
                        _gridView.RefreshTile(_session.Grid.GetTile(x, y), c);
                    }
                }

                bool passedOut = likelyExhausted || (_session.Farmer?.Stamina ?? 0) <= 0 || _session.State == GameState.GameOver;
                if (passedOut)
                {
                    _dayOverlay?.NotifyPassOut();
                    _dayOverlay?.ShowPassOutSummary(dayBeforeQte, prevGold, prevStamina, _session);
                }
            }
            else
            {
                _gridView.RefreshTile(_session.Grid.GetTile(coord.X, coord.Y), coord);
            }

            SyncFromSession();
            ScheduleResetAnimationToIdle();
            _hudView?.Refresh(_session);
        }
    }
}