using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class TouchGestureInputControllerTests
{
    [Test]
    public void ShortStationaryTouchPlacesOneBomb()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();

        recognizer.PointerDown(1, new Vector2(100f, 200f), 1f);
        TouchGestureResult result = recognizer.PointerUp(
            1, new Vector2(105f, 203f), 1.2f);

        Assert.That(result, Is.EqualTo(TouchGestureResult.BombTap));
        Assert.That(recognizer.IsMoving, Is.False);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void DragMovesInTouchDirectionAndNeverPlacesBomb()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();

        recognizer.PointerDown(3, new Vector2(100f, 100f), 5f);
        recognizer.PointerMove(3, new Vector2(160f, 130f));

        Assert.That(recognizer.IsMoving, Is.True);
        Assert.That(recognizer.Movement.x, Is.GreaterThan(0f));
        Assert.That(recognizer.Movement.y, Is.GreaterThan(0f));

        TouchGestureResult result = recognizer.PointerUp(
            3, new Vector2(102f, 101f), 5.2f);
        Assert.That(result, Is.EqualTo(TouchGestureResult.None),
            "A drag must not turn into a bomb tap after returning near its start.");
        Assert.That(recognizer.IsMoving, Is.False);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void JoystickTouchRespondsBeforeTheGeneralDragThreshold()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();

        recognizer.PointerDownForMovement(4, Vector2.zero, 1f);
        recognizer.PointerMove(4, Vector2.right * 6f);

        Assert.That(recognizer.IsMoving, Is.True);
        Assert.That(recognizer.Movement.x, Is.GreaterThan(0.1f),
            "The visible joystick must react to a short thumb movement immediately.");
        Assert.That(recognizer.PointerUp(4, Vector2.right * 6f, 1.1f),
            Is.EqualTo(TouchGestureResult.None));
    }

    [Test]
    public void SecondFingerCanTapBombWithoutStoppingMovement()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDown(10, Vector2.zero, 2f);
        recognizer.PointerMove(10, new Vector2(60f, 0f));
        Vector2 movementBeforeTap = recognizer.Movement;

        recognizer.PointerDown(11, new Vector2(300f, 200f), 2.1f);
        TouchGestureResult result = recognizer.PointerUp(
            11, new Vector2(302f, 202f), 2.2f);

        Assert.That(result, Is.EqualTo(TouchGestureResult.BombTap));
        Assert.That(recognizer.IsMoving, Is.True);
        Assert.That(recognizer.Movement, Is.EqualTo(movementBeforeTap));
    }

    [Test]
    public void HoldingOrCanceledTouchDoesNotPlaceBombAndStopsMovement()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDown(20, Vector2.zero, 0f);
        Assert.That(recognizer.PointerUp(20, Vector2.zero, 0.31f),
            Is.EqualTo(TouchGestureResult.None));

        recognizer.PointerDown(21, Vector2.zero, 1f);
        recognizer.PointerMove(21, Vector2.right * 60f);
        recognizer.CancelPointer(21);

        Assert.That(recognizer.IsMoving, Is.False);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void WaitingDragContinuesWhenFirstMovementFingerIsReleased()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDown(30, Vector2.zero, 0f);
        recognizer.PointerMove(30, Vector2.right * 60f);
        recognizer.PointerDown(31, Vector2.zero, 0.1f);
        recognizer.PointerMove(31, Vector2.up * 60f);

        recognizer.PointerUp(30, Vector2.right * 60f, 0.2f);

        Assert.That(recognizer.IsMoving, Is.True);
        Assert.That(recognizer.Movement.x, Is.EqualTo(0f).Within(0.001f));
        Assert.That(recognizer.Movement.y, Is.GreaterThan(0f));
    }

    [Test]
    public void MissingEndEventCannotLeaveMovementActive()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDown(40, Vector2.zero, 0f);
        recognizer.PointerMove(40, Vector2.right * 80f);
        Assert.That(recognizer.IsMoving, Is.True);

        recognizer.CancelPointersExcept(new int[0]);

        Assert.That(recognizer.IsMoving, Is.False);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void RepeatedFlicksAlwaysStopWithoutReceivingPointerUp()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        for (int index = 0; index < 100; index++)
        {
            int pointerId = index % 3;
            Vector2 start = new Vector2(index, index * 2f);
            recognizer.PointerDown(pointerId, start, index);
            recognizer.PointerMove(pointerId, start + Vector2.right * 80f);
            Assert.That(recognizer.IsMoving, Is.True, "flick " + index);

            recognizer.CancelPointersExcept(new int[0]);
            Assert.That(recognizer.IsMoving, Is.False, "release " + index);
            Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero),
                "release vector " + index);
        }
    }

    [Test]
    public void ReusedFingerIdDoesNotInheritStaleMovement()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDown(50, Vector2.zero, 0f);
        recognizer.PointerMove(50, Vector2.right * 80f);

        recognizer.PointerDown(50, new Vector2(300f, 200f), 0.1f);

        Assert.That(recognizer.IsMoving, Is.False);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero));
        Assert.That(recognizer.PointerUp(50, new Vector2(302f, 201f), 0.2f),
            Is.EqualTo(TouchGestureResult.BombTap));
    }

    [Test]
    public void ACenteredStaleThumbCannotLockOutTheNextJoystickDrag()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDownForMovement(1, Vector2.zero, 0f);
        recognizer.PointerMove(1, Vector2.zero);
        recognizer.PointerDownForMovement(2, Vector2.zero, 0.1f);
        recognizer.PointerMove(2, Vector2.right * 40f);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.right));

        recognizer.CancelPointer(2);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero));
        Assert.That(recognizer.IsMoving, Is.False);
    }

    [Test]
    public void JoystickGestureTakesPriorityOverAnEarlierFieldDrag()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDown(1, Vector2.zero, 0f);
        recognizer.PointerMove(1, Vector2.up * 40f);
        recognizer.PointerDownForMovement(2, Vector2.zero, 0.1f);
        recognizer.PointerMove(2, Vector2.zero);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.up));
        recognizer.PointerMove(2, Vector2.right * 40f);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.right));

        recognizer.PointerMove(1, Vector2.zero);
        recognizer.CancelPointer(2);
        Assert.That(recognizer.Movement, Is.EqualTo(Vector2.zero));
        Assert.That(recognizer.IsMoving, Is.False);
    }

    [Test]
    public void RecoveredFieldContactCannotDropABomb()
    {
        TouchGestureRecognizer recognizer = CreateRecognizer();
        recognizer.PointerDown(1, Vector2.zero, 0f, canTap: false);
        Assert.That(recognizer.PointerUp(1, Vector2.one, 0.1f), Is.EqualTo(TouchGestureResult.None));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void HeldSnapshotRestoresLocalMovementAfterResetWithoutNewTouchEvents(bool fieldDrag)
    {
        GameObject canvas = new GameObject("Touch canvas", typeof(RectTransform), typeof(Canvas));
        try
        {
            GameObject joystickObject = new GameObject("JoystickPlayer", typeof(RectTransform),
                typeof(JoystickController));
            RectTransform joystick = (RectTransform)joystickObject.transform;
            joystick.SetParent(canvas.transform, false);
            joystick.sizeDelta = new Vector2(160f, 160f);
            Canvas.ForceUpdateCanvases();

            var controller = canvas.AddComponent<TouchGestureInputController>();
            if (!controller.GestureModeEnabled) Invoke(controller, "Awake");
            var playerInput = new PlayerInput();
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null,
                joystick.TransformPoint(joystick.rect.center));
            Vector2 start = fieldDrag ? center + Vector2.right * 180f : center;
            Vector2 heldOutsideJoystick = start + Vector2.right * 120f;

            Invoke(controller, "ResetInput");
            Invoke(controller, "ObservePointer", 7, heldOutsideJoystick, start, 1f);
            Invoke(controller, "ApplyMovement");
            playerInput.UpdateInput();
            Assert.That(playerInput.GetJoystickVector().x, Is.GreaterThan(0.8f));

            Invoke(controller, "EndPointer", 7, heldOutsideJoystick, 1.1f);
            Invoke(controller, "ApplyMovement");
            playerInput.UpdateInput();
            Assert.That(playerInput.GetJoystickVector(), Is.EqualTo(Vector3.zero));
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [Test]
    public void RawInputCanReverseAndStopWhileTheSameUiPointerIsStale()
    {
        var root = new GameObject("Joystick", typeof(RectTransform), typeof(JoystickController));
        try
        {
            var joystick = root.GetComponent<JoystickController>();
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(160f, 160f);
            joystick.SetGestureControlEnabled(true);
            var staleUi = new PointerEventData(null)
            {
                pointerId = 5,
                position = RectTransformUtility.WorldToScreenPoint(null,
                    rect.TransformPoint(rect.rect.center + Vector2.right * 40f))
            };
            joystick.OnPointerDown(staleUi);
            Assert.That(joystick.GetMoveVector().x, Is.GreaterThan(0f));

            joystick.SetGestureMoveVector(Vector2.left, staleUi.pointerId);
            joystick.OnDrag(staleUi);
            Assert.That(joystick.GetMoveVector().x, Is.LessThan(0f));
            Assert.That(JoystickController.SharedMoveVector.x, Is.LessThan(0f));

            joystick.SetGestureMoveVector(Vector2.zero, staleUi.pointerId);
            Assert.That(joystick.GetMoveVector(), Is.EqualTo(Vector3.zero));
            Assert.That(JoystickController.SharedMoveVector, Is.EqualTo(Vector3.zero));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void Invoke(TouchGestureInputController controller, string method, params object[] args)
    {
        typeof(TouchGestureInputController).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(controller, args);
    }

    private static TouchGestureRecognizer CreateRecognizer()
    {
        return new TouchGestureRecognizer(20f, 0.3f);
    }
}
