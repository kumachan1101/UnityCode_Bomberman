using UnityEngine;
using UnityEngine.EventSystems;

public class JoystickController : MonoBehaviour, IPointerDownHandler,
    IDragHandler, IPointerUpHandler
{
    public Joystick joystick;
	private Vector3 moveVector;
    private bool gestureControlEnabled;
    private RectTransform gestureHandle;
    private Vector2 gestureHandleHome;

    public bool GestureControlEnabled { get { return gestureControlEnabled; } }

    private void Awake()
    {
        Transform handle = transform.Find("Handle");
        gestureHandle = handle as RectTransform;
        if (gestureHandle != null)
            gestureHandleHome = gestureHandle.anchoredPosition;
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

        moveVector = new Vector3(x, 0, y);
    }

	public Vector3 GetMoveVector(){
		return moveVector;
	}

    public void SetGestureControlEnabled(bool enabled)
    {
        gestureControlEnabled = enabled;
        moveVector = Vector3.zero;
        UpdateGestureHandle(Vector2.zero);
    }

    public void SetGestureMoveVector(Vector2 direction)
    {
        if (!gestureControlEnabled) return;
        moveVector = new Vector3(direction.x, 0f, direction.y);
        UpdateGestureHandle(direction);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        UpdateFromUiPointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        UpdateFromUiPointer(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (gestureControlEnabled)
            SetGestureMoveVector(Vector2.zero);
    }

    private void UpdateFromUiPointer(PointerEventData eventData)
    {
        if (!gestureControlEnabled || eventData == null) return;
        RectTransform area = transform as RectTransform;
        if (area == null) return;

        Vector2 localPoint;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            area, eventData.position, eventData.pressEventCamera, out localPoint)) return;
        float responseRadius = Mathf.Max(
            Mathf.Min(area.rect.width, area.rect.height) * 0.34f, 1f);
        Vector2 direction = Vector2.ClampMagnitude(
            (localPoint - area.rect.center) / responseRadius, 1f);
        SetGestureMoveVector(direction);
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
