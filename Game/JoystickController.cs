using UnityEngine;

public class JoystickController : MonoBehaviour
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
