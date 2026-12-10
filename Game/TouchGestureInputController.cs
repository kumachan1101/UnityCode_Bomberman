using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum TouchGestureResult
{
    None,
    BombTap
}

// Keeps gesture classification independent from Unity's frame input so the
// tap/drag boundary and multi-touch behaviour can be regression tested.
public sealed class TouchGestureRecognizer
{
    private sealed class GestureState
    {
        public Vector2 startPosition;
        public Vector2 currentPosition;
        public float startTime;
        public float maximumDistance;
        public long sequence;
        public bool canTap;
        public bool joystick;
    }

    public const int NoPointer = int.MinValue;

    private readonly Dictionary<int, GestureState> gestures =
        new Dictionary<int, GestureState>();
    private readonly List<int> missingPointers = new List<int>();
    private long nextSequence;
    private int movementPointer = NoPointer;

    public float DragThreshold { get; set; }
    public float TapMaximumDuration { get; set; }
    public Vector2 Movement { get; private set; }
    public bool IsMoving { get { return movementPointer != NoPointer; } }
    public bool HasPointer(int pointerId) => gestures.ContainsKey(pointerId);

    public TouchGestureRecognizer(float dragThreshold, float tapMaximumDuration)
    {
        DragThreshold = Mathf.Max(1f, dragThreshold);
        TapMaximumDuration = Mathf.Max(0.01f, tapMaximumDuration);
    }

    public void PointerDown(int pointerId, Vector2 position, float time, bool canTap = true)
    {
        // WebGL can reuse a finger id immediately after a fast flick. If the
        // preceding end event was skipped, never inherit its movement state.
        if (gestures.ContainsKey(pointerId))
            CancelPointer(pointerId);

        gestures[pointerId] = new GestureState
        {
            startPosition = position,
            currentPosition = position,
            startTime = time,
            sequence = nextSequence++,
            canTap = canTap
        };
    }

    public void PointerDownForMovement(int pointerId, Vector2 position, float time)
    {
        PointerDown(pointerId, position, time, canTap: false);
        gestures[pointerId].joystick = true;
        if (movementPointer == NoPointer || !gestures[movementPointer].joystick)
        {
            movementPointer = pointerId;
            Movement = Vector2.zero;
        }
    }

    public void PointerMove(int pointerId, Vector2 position)
    {
        GestureState gesture;
        if (!gestures.TryGetValue(pointerId, out gesture)) return;

        gesture.currentPosition = position;
        Vector2 delta = position - gesture.startPosition;
        gesture.maximumDistance = Mathf.Max(gesture.maximumDistance, delta.magnitude);

        Vector2 direction = CalculateMovement(delta);
        float deadZoneSquared = JoystickController.ResponseDeadZone * JoystickController.ResponseDeadZone;
        bool canTakeOverNeutralJoystick = gesture.joystick &&
            direction.sqrMagnitude > deadZoneSquared && Movement.sqrMagnitude <= deadZoneSquared;
        if ((movementPointer == NoPointer && delta.sqrMagnitude >= DragThreshold * DragThreshold) ||
            canTakeOverNeutralJoystick)
        {
            movementPointer = pointerId;
        }

        if (movementPointer == pointerId)
            Movement = direction;
    }

    public TouchGestureResult PointerUp(int pointerId, Vector2 position, float time)
    {
        GestureState gesture;
        if (!gestures.TryGetValue(pointerId, out gesture)) return TouchGestureResult.None;

        PointerMove(pointerId, position);
        bool wasMovementPointer = movementPointer == pointerId;
        bool isTap = gesture.canTap && !wasMovementPointer &&
            gesture.maximumDistance < DragThreshold &&
            time - gesture.startTime <= TapMaximumDuration;

        gestures.Remove(pointerId);
        if (wasMovementPointer)
        {
            movementPointer = NoPointer;
            Movement = Vector2.zero;
            PromoteWaitingDrag();
        }

        return isTap ? TouchGestureResult.BombTap : TouchGestureResult.None;
    }

    public void CancelPointer(int pointerId)
    {
        if (!gestures.Remove(pointerId)) return;
        if (movementPointer != pointerId) return;

        movementPointer = NoPointer;
        Movement = Vector2.zero;
        PromoteWaitingDrag();
    }

    public void Reset()
    {
        gestures.Clear();
        movementPointer = NoPointer;
        Movement = Vector2.zero;
    }

    public void CancelPointersExcept(ICollection<int> activePointerIds)
    {
        missingPointers.Clear();
        foreach (int pointerId in gestures.Keys)
        {
            if (!activePointerIds.Contains(pointerId))
                missingPointers.Add(pointerId);
        }

        foreach (int pointerId in missingPointers)
            CancelPointer(pointerId);
        missingPointers.Clear();
    }

    private Vector2 CalculateMovement(Vector2 delta)
    {
        float responseRadius = Mathf.Max(DragThreshold * 2f, 1f);
        return Vector2.ClampMagnitude(delta / responseRadius, 1f);
    }

    private void PromoteWaitingDrag()
    {
        int candidateId = NoPointer;
        GestureState candidate = null;
        foreach (KeyValuePair<int, GestureState> pair in gestures)
        {
            Vector2 delta = pair.Value.currentPosition - pair.Value.startPosition;
            float threshold = pair.Value.joystick
                ? DragThreshold * 2f * JoystickController.ResponseDeadZone
                : DragThreshold;
            if (delta.sqrMagnitude < threshold * threshold) continue;
            if (candidate == null || pair.Value.sequence < candidate.sequence)
            {
                candidateId = pair.Key;
                candidate = pair.Value;
            }
        }

        if (candidate == null) return;
        movementPointer = candidateId;
        Movement = CalculateMovement(candidate.currentPosition - candidate.startPosition);
    }
}

[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public sealed class TouchGestureInputController : MonoBehaviour
{
    private const float TapMaximumDuration = 0.3f;
    private const float MinimumDragThreshold = 18f;
    private const float MaximumDragThreshold = 48f;
    private const float RelativeDragThreshold = 0.04f;
    private const int MousePointerId = -1;

#if UNITY_WEBGL && !UNITY_EDITOR
    private const int MaxBrowserSamples = 256;
    private const int BrowserSampleSize = 7;
    private const float TouchMouseGracePeriod = 0.35f;
    private const float BrowserTouchReleaseGracePeriod = 0.10f;
    private readonly int[] browserSamples = new int[MaxBrowserSamples * BrowserSampleSize];
    private bool browserBridgeAvailable;
    private bool browserOwnsInput;
    private float nextUnityTouchInputTime;
    private float nextMouseInputTime;

    private enum BrowserTouchPhase { Down, Move, Up, Cancel, Active, Reset }

    [DllImport("__Internal")]
    private static extern int BombermanInitializeWebTouch();

    [DllImport("__Internal")]
    private static extern int BombermanReadWebTouch([Out] int[] samples, int capacity,
        int screenWidth, int screenHeight);
#endif

    private readonly HashSet<int> ignoredPointers = new HashSet<int>();
    private readonly HashSet<int> observedPointers = new HashSet<int>();
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

    private TouchGestureRecognizer recognizer;
    private JoystickController joystickController;
    private DropBomBtn dropBomButton;
    private BombButtonVisualFeedback bombFeedback;
    private RectTransform joystickArea;
    private bool gestureModeEnabled;
    private bool stageControlsAvailable = true;
    private int lastInputScreenWidth;
    private int lastInputScreenHeight;

    public bool GestureModeEnabled { get { return gestureModeEnabled; } }
    public Vector2 CurrentMovement
    {
        get { return recognizer != null ? recognizer.Movement : Vector2.zero; }
    }

    private void Awake()
    {
        Transform joystick = transform.Find("JoystickPlayer");
        Transform bomb = transform.Find("bom");
        joystickArea = joystick as RectTransform;
        joystickController = joystick != null ? joystick.GetComponent<JoystickController>() : null;
        dropBomButton = bomb != null ? bomb.GetComponent<DropBomBtn>() : null;
        bombFeedback = bomb != null ? bomb.GetComponent<BombButtonVisualFeedback>() : null;
        recognizer = new TouchGestureRecognizer(CalculateDragThreshold(), TapMaximumDuration);
        lastInputScreenWidth = Screen.width;
        lastInputScreenHeight = Screen.height;
#if UNITY_WEBGL && !UNITY_EDITOR
        browserBridgeAvailable = BombermanInitializeWebTouch() != 0;
#endif
        // Unity 2021 WebGL does not consistently forward pointer-drag callbacks to
        // the legacy joystick. Use the direct pointer stream on every platform.
        SetGestureMode(true);
    }

    private void Update()
    {
        if (!gestureModeEnabled || !stageControlsAvailable) return;

        if (Screen.width != lastInputScreenWidth ||
            Screen.height != lastInputScreenHeight)
        {
            ResetInput();
            lastInputScreenWidth = Screen.width;
            lastInputScreenHeight = Screen.height;
        }

        recognizer.DragThreshold = CalculateDragThreshold();
        observedPointers.Clear();
#if UNITY_WEBGL && !UNITY_EDITOR
        int browserCount = ReadBrowserSamples();
        if (browserCount > 0)
        {
            SetBrowserInputOwnership(true);
            ReadBrowserTouches(browserCount);
        }
        else if (Time.unscaledTime >= nextUnityTouchInputTime)
        {
            SetBrowserInputOwnership(false);
            ReadUnityTouches();
            if (Input.touchCount == 0 && Time.unscaledTime >= nextMouseInputTime) ProcessMouse();
        }
#else
        ReadUnityTouches();
        if (Input.touchCount == 0) ProcessMouse();
#endif

        // Reconcile both input paths even when a release event was dropped.
        recognizer.CancelPointersExcept(observedPointers);
        ignoredPointers.RemoveWhere(pointerId => !observedPointers.Contains(pointerId));
        if (joystickController != null)
            joystickController.ReconcileUiPointer(observedPointers);

        ApplyMovement();
    }

    private void ReadUnityTouches()
    {
        for (int index = 0; index < Input.touchCount; index++)
        {
            Touch touch = Input.GetTouch(index);
            if (touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled)
                observedPointers.Add(touch.fingerId);
            ProcessTouch(touch);
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    private int ReadBrowserSamples()
    {
        return browserBridgeAvailable
            ? BombermanReadWebTouch(browserSamples, MaxBrowserSamples, Screen.width, Screen.height)
            : 0;
    }

    private void SetBrowserInputOwnership(bool ownsInput)
    {
        if (browserOwnsInput == ownsInput) return;
        browserOwnsInput = ownsInput;
        ResetInput();
        if (joystickController != null)
            joystickController.SetUiPointerInputEnabled(!ownsInput && stageControlsAvailable);
    }

    private void ReadBrowserTouches(int count)
    {
        float now = Time.unscaledTime;
        for (int index = 0; index < count; index++)
        {
            int offset = index * BrowserSampleSize;
            int id = browserSamples[offset];
            BrowserTouchPhase phase = (BrowserTouchPhase)browserSamples[offset + 1];
            if (phase != BrowserTouchPhase.Reset)
            {
                nextUnityTouchInputTime = now + BrowserTouchReleaseGracePeriod;
                nextMouseInputTime = now + TouchMouseGracePeriod;
            }
            Vector2 position = new Vector2(browserSamples[offset + 2], browserSamples[offset + 3]);
            Vector2 previous = new Vector2(browserSamples[offset + 4], browserSamples[offset + 5]);
            float time = browserSamples[offset + 6] * 0.001f;
            switch (phase)
            {
                case BrowserTouchPhase.Down:
                    StartPointer(id, position, time);
                    break;
                case BrowserTouchPhase.Move:
                    MovePointer(id, position, previous, time);
                    break;
                case BrowserTouchPhase.Up:
                    EndPointer(id, position, time);
                    break;
                case BrowserTouchPhase.Cancel:
                    CancelPointer(id);
                    break;
                case BrowserTouchPhase.Active:
                    ObservePointer(id, position, previous, time);
                    break;
                case BrowserTouchPhase.Reset:
                    ResetInput();
                    break;
            }
        }
    }
#endif

    private void OnDisable()
    {
        ResetInput();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        ResetInput();
    }

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused) ResetInput();
    }

    public void SetGestureMode(bool enabled)
    {
        gestureModeEnabled = enabled;
        // Keep the joystick raycastable as a second input path. Some WebGL
        // browsers report UI pointer events more reliably than Input.touch, while
        // others do the opposite; both paths write the same movement vector.
        SetControlState(joystickArea, stageControlsAvailable, stageControlsAvailable);
        SetControlState(transform.Find("bom"), false, false);

        if (joystickController != null)
            joystickController.SetGestureControlEnabled(enabled);
        ResetInput();
    }

    public void SetStageControlsAvailable(bool available)
    {
        if (stageControlsAvailable == available) return;
        stageControlsAvailable = available;
        SetControlState(joystickArea, available, available);
        ResetInput();
#if UNITY_WEBGL && !UNITY_EDITOR
        SetBrowserInputOwnership(false);
        nextUnityTouchInputTime = 0f;
        ReadBrowserSamples();
#endif
        if (joystickController != null)
            joystickController.SetUiPointerInputEnabled(available);
    }

    private void ProcessTouch(Touch touch)
    {
        int pointerId = touch.fingerId;
        switch (touch.phase)
        {
            case TouchPhase.Began:
                StartPointer(pointerId, touch.position, Time.unscaledTime);
                break;
            case TouchPhase.Moved:
            case TouchPhase.Stationary:
                MovePointer(pointerId, touch.position, touch.position - touch.deltaPosition,
                    Time.unscaledTime);
                break;
            case TouchPhase.Ended:
                EndPointer(pointerId, touch.position, Time.unscaledTime);
                break;
            case TouchPhase.Canceled:
                CancelPointer(pointerId);
                break;
        }
    }

    private void ProcessMouse()
    {
        Vector2 position = Input.mousePosition;
        if (Input.GetMouseButtonDown(0))
        {
            observedPointers.Add(MousePointerId);
            StartPointer(MousePointerId, position, Time.unscaledTime);
            return;
        }

        if (Input.GetMouseButton(0))
        {
            observedPointers.Add(MousePointerId);
            MovePointer(MousePointerId, position, position, Time.unscaledTime);
            return;
        }

        if (Input.GetMouseButtonUp(0)) EndPointer(MousePointerId, position, Time.unscaledTime);
    }

    private void ObservePointer(int pointerId, Vector2 position, Vector2 start, float time)
    {
        observedPointers.Add(pointerId);
        if (ignoredPointers.Contains(pointerId)) return;
        if (recognizer.HasPointer(pointerId))
        {
            recognizer.PointerMove(pointerId, position);
            return;
        }

        // Recover a held thumb from the browser snapshot even if neither a
        // down nor a move event survived a viewport reset or a dropped frame.
        if (IsInsideJoystick(start))
            MovePointer(pointerId, position, start, time);
        else if (IsInsideJoystick(position))
            MovePointer(pointerId, position, position, time);
    }

    private void StartPointer(int pointerId, Vector2 position, float time)
    {
        CancelPointer(pointerId);
        if (IsOverProtectedButton(pointerId, position))
        {
            ignoredPointers.Add(pointerId);
            return;
        }
        BeginPointer(pointerId, position, time);
    }

    private void MovePointer(int pointerId, Vector2 position, Vector2 previousPosition, float time)
    {
        if (ignoredPointers.Contains(pointerId)) return;
        if (!recognizer.HasPointer(pointerId))
        {
            // A live finger can outlast a viewport reset, or its down event can
            // be lost. Resume movement without turning its release into a bomb.
            if (IsOverProtectedButton(pointerId, previousPosition))
            {
                ignoredPointers.Add(pointerId);
                return;
            }
            if (IsInsideJoystick(previousPosition))
                recognizer.PointerDownForMovement(pointerId, GetJoystickScreenCenter(), time);
            else
                recognizer.PointerDown(pointerId, previousPosition, time, canTap: false);
        }
        recognizer.PointerMove(pointerId, position);
    }

    private void EndPointer(int pointerId, Vector2 position, float time)
    {
        if (ignoredPointers.Remove(pointerId)) return;
        if (recognizer.PointerUp(pointerId, position, time) == TouchGestureResult.BombTap)
            RequestDropBomb();
    }

    private void CancelPointer(int pointerId)
    {
        ignoredPointers.Remove(pointerId);
        recognizer.CancelPointer(pointerId);
    }

    private void ApplyMovement()
    {
        if (joystickController != null)
            joystickController.SetGestureMoveVector(recognizer.Movement);
    }

    private void BeginPointer(int pointerId, Vector2 position, float time)
    {
        if (!IsInsideJoystick(position))
        {
            recognizer.PointerDown(pointerId, position, time);
            return;
        }

        // A physical joystick reacts when its edge is pressed; it does not require
        // the thumb to start exactly in the middle. Seed this gesture at the visual
        // center so tap-and-hold and drag both produce an immediate direction.
        recognizer.PointerDownForMovement(pointerId, GetJoystickScreenCenter(), time);
        recognizer.PointerMove(pointerId, position);
    }

    private void RequestDropBomb()
    {
        if (bombFeedback == null)
        {
            Transform bomb = transform.Find("bom");
            if (bomb != null) bombFeedback = bomb.GetComponent<BombButtonVisualFeedback>();
        }
        if (bombFeedback != null) bombFeedback.ShowTap();
        if (dropBomButton != null) dropBomButton.PushButton();
    }

    private bool IsOverProtectedButton(int pointerId, Vector2 position)
    {
        if (EventSystem.current == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            pointerId = pointerId,
            position = position
        };
        raycastResults.Clear();
        EventSystem.current.RaycastAll(eventData, raycastResults);
        foreach (RaycastResult result in raycastResults)
        {
            Transform current = result.gameObject.transform;
            while (current != null)
            {
                if (current == joystickArea) return false;
                Button button = current.GetComponent<Button>();
                if (button != null && button.isActiveAndEnabled && button.IsInteractable())
                    return true;
                current = current.parent;
            }
        }
        return false;
    }

    private void ResetInput()
    {
        ignoredPointers.Clear();
        observedPointers.Clear();
        if (recognizer != null) recognizer.Reset();
        if (joystickController != null)
            joystickController.ResetPointerState();
    }

    private static float CalculateDragThreshold()
    {
        float shortestSide = Mathf.Min(Screen.width, Screen.height);
        return Mathf.Clamp(shortestSide * RelativeDragThreshold,
            MinimumDragThreshold, MaximumDragThreshold);
    }

    private bool IsInsideJoystick(Vector2 screenPosition)
    {
        if (joystickArea == null || !joystickArea.gameObject.activeInHierarchy) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(
            joystickArea, screenPosition, GetJoystickEventCamera());
    }

    private Vector2 GetJoystickScreenCenter()
    {
        Vector3 worldCenter = joystickArea.TransformPoint(joystickArea.rect.center);
        return RectTransformUtility.WorldToScreenPoint(GetJoystickEventCamera(), worldCenter);
    }

    private Camera GetJoystickEventCamera()
    {
        Canvas canvas = joystickArea != null ? joystickArea.GetComponentInParent<Canvas>() : null;
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
    }

    private static void SetControlState(Transform control, bool visible, bool interactive)
    {
        if (control == null) return;
        CanvasGroup canvasGroup = control.GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = control.gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = interactive;
        canvasGroup.blocksRaycasts = interactive;
    }
}
