using System.Collections.Generic;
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

    public TouchGestureRecognizer(float dragThreshold, float tapMaximumDuration)
    {
        DragThreshold = Mathf.Max(1f, dragThreshold);
        TapMaximumDuration = Mathf.Max(0.01f, tapMaximumDuration);
    }

    public void PointerDown(int pointerId, Vector2 position, float time)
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
            sequence = nextSequence++
        };
    }

    public void PointerDownForMovement(int pointerId, Vector2 position, float time)
    {
        PointerDown(pointerId, position, time);
        if (movementPointer == NoPointer)
            movementPointer = pointerId;
    }

    public void PointerMove(int pointerId, Vector2 position)
    {
        GestureState gesture;
        if (!gestures.TryGetValue(pointerId, out gesture)) return;

        gesture.currentPosition = position;
        Vector2 delta = position - gesture.startPosition;
        gesture.maximumDistance = Mathf.Max(gesture.maximumDistance, delta.magnitude);

        if (movementPointer == NoPointer && gesture.maximumDistance >= DragThreshold)
            movementPointer = pointerId;

        if (movementPointer == pointerId)
            Movement = CalculateMovement(delta);
    }

    public TouchGestureResult PointerUp(int pointerId, Vector2 position, float time)
    {
        GestureState gesture;
        if (!gestures.TryGetValue(pointerId, out gesture)) return TouchGestureResult.None;

        PointerMove(pointerId, position);
        bool wasMovementPointer = movementPointer == pointerId;
        bool isTap = !wasMovementPointer &&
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
            if (pair.Value.maximumDistance < DragThreshold) continue;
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
public sealed class TouchGestureInputController : MonoBehaviour
{
    private const float TapMaximumDuration = 0.3f;
    private const float MinimumDragThreshold = 18f;
    private const float MaximumDragThreshold = 48f;
    private const float RelativeDragThreshold = 0.04f;
    private const int MousePointerId = -1;

    private readonly HashSet<int> ignoredPointers = new HashSet<int>();
    private readonly HashSet<int> movementOnlyPointers = new HashSet<int>();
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
        for (int index = 0; index < Input.touchCount; index++)
        {
            Touch touch = Input.GetTouch(index);
            observedPointers.Add(touch.fingerId);
            ProcessTouch(touch);
        }
        if (Input.touchCount == 0)
            ProcessMouse();

        // Do not rely solely on Ended/Canceled. Under a rapid WebGL flick the
        // browser can drop that one-frame event, while the next frame already
        // reports no finger. Reconcile against the actual active touch list.
        recognizer.CancelPointersExcept(observedPointers);
        ignoredPointers.RemoveWhere(pointerId => !observedPointers.Contains(pointerId));
        movementOnlyPointers.RemoveWhere(pointerId => !observedPointers.Contains(pointerId));
        if (observedPointers.Count == 0)
            recognizer.Reset();

        ApplyMovement();
    }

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

    private void OnRectTransformDimensionsChange()
    {
        if (recognizer != null) ResetInput();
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
    }

    private void ProcessTouch(Touch touch)
    {
        int pointerId = touch.fingerId;
        switch (touch.phase)
        {
            case TouchPhase.Began:
                if (IsOverProtectedButton(pointerId, touch.position))
                {
                    ignoredPointers.Add(pointerId);
                    return;
                }
                BeginPointer(pointerId, touch.position, Time.unscaledTime);
                break;
            case TouchPhase.Moved:
            case TouchPhase.Stationary:
                if (!ignoredPointers.Contains(pointerId))
                    recognizer.PointerMove(pointerId, touch.position);
                break;
            case TouchPhase.Ended:
                if (ignoredPointers.Remove(pointerId)) return;
                TouchGestureResult result = recognizer.PointerUp(
                    pointerId, touch.position, Time.unscaledTime);
                bool movementOnly = movementOnlyPointers.Remove(pointerId);
                if (!movementOnly && result == TouchGestureResult.BombTap)
                {
                    RequestDropBomb();
                }
                break;
            case TouchPhase.Canceled:
                movementOnlyPointers.Remove(pointerId);
                if (!ignoredPointers.Remove(pointerId)) recognizer.CancelPointer(pointerId);
                break;
        }
    }

    private void ProcessMouse()
    {
        Vector2 position = Input.mousePosition;
        if (Input.GetMouseButtonDown(0))
        {
            observedPointers.Add(MousePointerId);
            if (IsOverProtectedButton(MousePointerId, position))
            {
                ignoredPointers.Add(MousePointerId);
                return;
            }
            BeginPointer(MousePointerId, position, Time.unscaledTime);
            return;
        }

        if (Input.GetMouseButton(0))
        {
            observedPointers.Add(MousePointerId);
            if (!ignoredPointers.Contains(MousePointerId))
                recognizer.PointerMove(MousePointerId, position);
            return;
        }

        if (!Input.GetMouseButtonUp(0)) return;
        if (ignoredPointers.Remove(MousePointerId)) return;
        TouchGestureResult result = recognizer.PointerUp(
            MousePointerId, position, Time.unscaledTime);
        bool movementOnly = movementOnlyPointers.Remove(MousePointerId);
        if (!movementOnly && result == TouchGestureResult.BombTap)
            RequestDropBomb();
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
        movementOnlyPointers.Add(pointerId);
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
        movementOnlyPointers.Clear();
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
