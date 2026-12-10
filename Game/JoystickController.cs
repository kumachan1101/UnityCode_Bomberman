using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class JoystickController : MonoBehaviour, IPointerDownHandler,
    IDragHandler, IPointerUpHandler
{
    public const float ResponseDeadZone = 0.08f;
    public const float MinimumOutputMagnitude = 0.76f;

    private static JoystickController sharedUiPointerController;
    private static JoystickController sharedGestureController;
    private static Vector3 sharedUiPointerMoveVector;
    private static Vector3 sharedGestureMoveVector;

    public Joystick joystick;
	private Vector3 moveVector;
    private Vector3 uiPointerMoveVector;
    private bool uiPointerActive;
    private int uiPointerId;
    private bool uiPointerInputEnabled = true;
    private bool gestureControlEnabled;
    private RectTransform gestureHandle;
    private Vector2 gestureHandleHome;

    public bool GestureControlEnabled { get { return gestureControlEnabled; } }
    public bool HasActiveUiPointer { get { return uiPointerActive; } }
    public static Vector3 SharedMoveVector
    {
        get
        {
            return sharedUiPointerController != null
                ? sharedUiPointerMoveVector
                : sharedGestureController != null
                    ? sharedGestureMoveVector
                    : Vector3.zero;
        }
    }

    private void Awake()
    {
        Transform handle = transform.Find("Handle");
        gestureHandle = handle as RectTransform;
        if (gestureHandle != null)
            gestureHandleHome = gestureHandle.anchoredPosition;
    }

    private void OnDisable()
    {
        if (sharedUiPointerController == this)
        {
            sharedUiPointerController = null;
            sharedUiPointerMoveVector = Vector3.zero;
        }
        if (sharedGestureController == this)
        {
            sharedGestureController = null;
            sharedGestureMoveVector = Vector3.zero;
        }
    }

    void FixedUpdate()
    {
        if (gestureControlEnabled)
        {
            // TouchGestureInputController owns the lifecycle and clears stale
            // pointers. Do not zero a valid vector here because WebGL may report
            // touchCount one frame later than the UI update.
            return;
        }

        if (joystick == null)
        {
            Debug.LogWarning("Joystick reference not set in JoystickController!");
            return;
        }

        float x = joystick.Horizontal;
        float y = joystick.Vertical;

        Vector2 response = ShapeMovement(new Vector2(x, y));
        moveVector = new Vector3(response.x, 0f, response.y);
    }

	public Vector3 GetMoveVector(){
		return gestureControlEnabled && uiPointerActive
            ? uiPointerMoveVector
            : moveVector;
	}

    public void SetGestureControlEnabled(bool enabled)
    {
        gestureControlEnabled = enabled;
        ResetPointerState();
    }

    public void SetGestureMoveVector(Vector2 direction)
    {
        if (!gestureControlEnabled) return;
        Vector2 response = ShapeMovement(direction);
        moveVector = new Vector3(response.x, 0f, response.y);
        // Unity WebGL can deliver UI pointer-down but lose the following drag.
        // A zero UI vector must never mask a valid raw gesture indefinitely.
        if (moveVector.sqrMagnitude > Mathf.Epsilon && uiPointerActive &&
            uiPointerMoveVector.sqrMagnitude <= Mathf.Epsilon)
        {
            ReleaseUiPointer();
        }
        if (moveVector.sqrMagnitude > Mathf.Epsilon)
        {
            sharedGestureController = this;
            sharedGestureMoveVector = moveVector;
        }
        else if (sharedGestureController == this)
        {
            sharedGestureController = null;
            sharedGestureMoveVector = Vector3.zero;
        }
        if (!uiPointerActive)
            UpdateGestureHandle(direction);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (uiPointerActive && eventData?.pointerId != uiPointerId) return;
        UpdateFromUiPointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (uiPointerActive && eventData?.pointerId == uiPointerId)
            UpdateFromUiPointer(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!gestureControlEnabled || !uiPointerActive || eventData?.pointerId != uiPointerId)
            return;
        ReleaseUiPointer();
        UpdateGestureHandle(new Vector2(moveVector.x, moveVector.z));
    }

    public void SetUiPointerInputEnabled(bool enabled)
    {
        uiPointerInputEnabled = enabled;
        if (!enabled) ReleaseUiPointer();
    }

    public void ReconcileUiPointer(ICollection<int> activePointers)
    {
        if (uiPointerActive && !activePointers.Contains(uiPointerId))
            ReleaseUiPointer();
    }

    public void ResetPointerState()
    {
        moveVector = Vector3.zero;
        ReleaseUiPointer();
        if (sharedGestureController == this)
        {
            sharedGestureController = null;
            sharedGestureMoveVector = Vector3.zero;
        }
        UpdateGestureHandle(Vector2.zero);
    }

    private void ReleaseUiPointer()
    {
        uiPointerActive = false;
        uiPointerMoveVector = Vector3.zero;
        if (sharedUiPointerController == this)
        {
            sharedUiPointerController = null;
            sharedUiPointerMoveVector = Vector3.zero;
        }
    }

    private void UpdateFromUiPointer(PointerEventData eventData)
    {
        if (!gestureControlEnabled || !uiPointerInputEnabled || eventData == null) return;
        RectTransform area = transform as RectTransform;
        if (area == null) return;

        Vector2 localPoint;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            area, eventData.position, eventData.pressEventCamera, out localPoint)) return;
        float responseRadius = Mathf.Max(
            Mathf.Min(area.rect.width, area.rect.height) * 0.34f, 1f);
        Vector2 direction = Vector2.ClampMagnitude(
            (localPoint - area.rect.center) / responseRadius, 1f);
        // Keep UI pointer input separate from the full-screen recognizer. A WebGL
        // browser can report both streams for one finger, and the raw stream may
        // briefly publish zero; the active joystick must win until pointer-up.
        uiPointerActive = true;
        uiPointerId = eventData.pointerId;
        Vector2 response = ShapeMovement(direction);
        uiPointerMoveVector = new Vector3(response.x, 0f, response.y);
        sharedUiPointerController = this;
        sharedUiPointerMoveVector = uiPointerMoveVector;
        UpdateGestureHandle(direction);
    }

    public static Vector2 ShapeMovement(Vector2 direction)
    {
        float magnitude = Mathf.Clamp01(direction.magnitude);
        if (magnitude <= ResponseDeadZone) return Vector2.zero;

        float range = Mathf.Max(1f - ResponseDeadZone, Mathf.Epsilon);
        float normalized = Mathf.Clamp01((magnitude - ResponseDeadZone) / range);
        float outputMagnitude = Mathf.Lerp(MinimumOutputMagnitude, 1f, normalized);
        return direction.normalized * outputMagnitude;
    }

    private void UpdateGestureHandle(Vector2 direction)
    {
        if (gestureHandle == null) return;
        RectTransform area = transform as RectTransform;
        float radius = area != null
            ? Mathf.Min(area.rect.width, area.rect.height) * 0.23f
            : 48f;
        gestureHandle.anchoredPosition = gestureHandleHome +
            Vector2.ClampMagnitude(direction, 1f) * radius;
    }

}
