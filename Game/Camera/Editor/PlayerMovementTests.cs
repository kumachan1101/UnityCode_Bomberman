using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class PlayerMovementTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private int originalXMax;
    private int originalZMax;
    private float originalFixedDeltaTime;
    private bool originalAutoSimulation;
    private GameObject player;
    private GameObject wall;
    private Rigidbody body;
    private PlayerMovement movement;

    [SetUp]
    public void SetUp()
    {
        originalXMax = GameManager.xmax;
        originalZMax = GameManager.zmax;
        originalFixedDeltaTime = Time.fixedDeltaTime;
        originalAutoSimulation = Physics.autoSimulation;
        GameManager.xmax = 20;
        GameManager.zmax = 20;
        Time.fixedDeltaTime = 0.02f;

        player = new GameObject("Player movement test");
        Animator animator = player.AddComponent<Animator>();
        animator.runtimeAnimatorController = Resources.Load<GameObject>("Player")
            .GetComponent<Animator>().runtimeAnimatorController;
        body = player.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezePositionY |
                           RigidbodyConstraints.FreezeRotation;
        player.AddComponent<CapsuleCollider>();
        movement = player.AddComponent<PlayerMovement>();
        movement.Awake();
        player.GetComponent<PlayerAnimation>().Awake();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(player);
        if (wall != null) Object.DestroyImmediate(wall);
        GameManager.xmax = originalXMax;
        GameManager.zmax = originalZMax;
        Time.fixedDeltaTime = originalFixedDeltaTime;
        Physics.autoSimulation = originalAutoSimulation;
    }

    [Test]
    public void MoveQueuesPhysicsVelocityWithoutChangingTransformImmediately()
    {
        player.transform.position = new Vector3(10f, 0.5f, 10f);
        Vector3 start = player.transform.position;

        movement.Move(Vector3.right);

        Assert.That(player.transform.position, Is.EqualTo(start));
        InvokePrivate("FixedUpdate");
        Assert.That(body.velocity.x, Is.EqualTo(3f).Within(0.001f));
        Assert.That(body.velocity.z, Is.EqualTo(0f).Within(0.001f));
        Assert.That(body.collisionDetectionMode, Is.EqualTo(CollisionDetectionMode.ContinuousDynamic));
        Assert.That(body.interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));
    }

    [Test]
    public void FixedUpdateLimitsAHighSpeedStepToTheOuterWallBoundary()
    {
        player.transform.position = new Vector3(10f, 0.5f, 10f);
        typeof(PlayerMovement).GetField("moveSpeed", PrivateInstance).SetValue(movement, 1000f);
        movement.Move(Vector3.right);

        InvokePrivate("FixedUpdate");

        float predictedX = body.position.x + body.velocity.x * Time.fixedDeltaTime;
        Assert.That(predictedX, Is.LessThanOrEqualTo(17f + 0.001f));
        Assert.That(predictedX, Is.EqualTo(17f).Within(0.001f));
    }

    [Test]
    public void LateUpdateReturnsAnEscapedPlayerInsideThePlayableArea()
    {
        body.position = new Vector3(-50f, 0.5f, 90f);
        body.velocity = new Vector3(-20f, 0f, 20f);

        InvokePrivate("LateUpdate");

        Assert.That(body.position.x, Is.EqualTo(2f).Within(0.001f));
        Assert.That(body.position.z, Is.EqualTo(17f).Within(0.001f));
        Assert.That(body.velocity.x, Is.Zero.Within(0.001f));
        Assert.That(body.velocity.z, Is.Zero.Within(0.001f));
    }

    [Test]
    public void ContinuousPhysicsCannotTunnelThroughAWallAtExtremeSpeed()
    {
        Physics.autoSimulation = false;
        player.transform.position = new Vector3(10f, 0.5f, 10f);
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Outer wall test";
        wall.transform.position = new Vector3(12f, 0.5f, 10f);
        typeof(PlayerMovement).GetField("moveSpeed", PrivateInstance).SetValue(movement, 1000f);
        Physics.SyncTransforms();

        movement.Move(Vector3.right);
        InvokePrivate("FixedUpdate");
        Physics.Simulate(Time.fixedDeltaTime);

        Assert.That(body.position.x, Is.LessThanOrEqualTo(11.01f));
        Assert.That(body.position.x, Is.GreaterThan(10f));
    }

    [Test]
    public void ClampUsesTheCurrentFieldSizeForAllGameModes()
    {
        GameManager.xmax = 40;
        GameManager.zmax = 28;

        Vector3 clamped = PlayerMovement.ClampToPlayableArea(new Vector3(100f, 3f, -10f));

        Assert.That(clamped, Is.EqualTo(new Vector3(37f, 3f, 2f)));
    }

    [TestCase(0.02f)]
    [TestCase(0.10f)]
    [TestCase(0.25f)]
    public void FloorAndInputCannotPushThroughThinInteriorWall(float step)
    {
        Physics.autoSimulation = false;
        Time.fixedDeltaTime = step;
        body.position = new Vector3(8f, 0.5f, 8f);
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(10f, 0.5f, 8f);
        wall.transform.localScale = new Vector3(0.1f, 3f, 8f);
        GameObject floorObject = new GameObject("Conveyor");
        try
        {
            ObjMove floor = floorObject.AddComponent<ObjMove>();
            floor.moveSpeed = 20f;
            Collider playerCollider = player.GetComponent<Collider>();
            MethodInfo onTriggerStay = typeof(ObjMove).GetMethod("OnTriggerStay", PrivateInstance);
            Physics.SyncTransforms();
            movement.Move(Vector3.right);
            for (int i = 0; i < 30; i++)
            {
                Vector3 beforePush = body.position;
                onTriggerStay.Invoke(floor, new object[] { playerCollider });
                onTriggerStay.Invoke(floor, new object[] { playerCollider });
                Assert.That(body.position, Is.EqualTo(beforePush));
                InvokePrivate("FixedUpdate");
                Physics.Simulate(step);
                // Wall near face at 9.95, player radius 0.5.
                Assert.That(body.position.x, Is.LessThanOrEqualTo(9.46f));
            }
            Assert.That(body.position.x, Is.GreaterThan(9.3f));
        }
        finally
        {
            Object.DestroyImmediate(floorObject);
        }
    }

    [Test]
    public void FloorPushIsConsumedOnceAndKeepsVerticalVelocity()
    {
        body.position = new Vector3(8f, 0.5f, 8f);
        body.constraints &= ~RigidbodyConstraints.FreezePositionY;
        body.velocity = Vector3.down;
        ObjMove floor = player.AddComponent<ObjMove>();
        movement.QueueFloorVelocity(floor, Vector3.right * 2f);
        movement.QueueFloorVelocity(floor, Vector3.right * 2f);
        InvokePrivate("FixedUpdate");
        Assert.That(body.velocity.x, Is.EqualTo(2f).Within(0.001f));
        Assert.That(body.velocity.y, Is.EqualTo(-1f));
        InvokePrivate("FixedUpdate");
        Assert.That(body.velocity.x, Is.Zero.Within(0.001f));
    }

    [Test]
    public void PlayerInputReacquiresCanvasJoystickCreatedAfterPlayer()
    {
        PlayerInput input = new PlayerInput();
        Assert.That(input.HasJoystickController, Is.False);

        GameObject joystickObject = new GameObject("JoystickPlayer");
        try
        {
            JoystickController controller = joystickObject.AddComponent<JoystickController>();
            controller.SetGestureControlEnabled(true);
            controller.SetGestureMoveVector(new Vector2(0.85f, 0.25f));

            input.UpdateInput();

            Assert.That(input.HasJoystickController, Is.True);
            Assert.That(input.IsInputActive(InputAction.Right), Is.True);
            Assert.That(input.IsInputActive(InputAction.Up), Is.True);
            Assert.That(input.GetJoystickVector().x, Is.GreaterThan(0.85f),
                "Arcade response shaping should make a deliberate thumb input immediate.");
            Assert.That(input.GetJoystickVector().magnitude, Is.LessThanOrEqualTo(1.001f));

            Object.DestroyImmediate(joystickObject);
            joystickObject = null;
            input.UpdateInput();
            Assert.That(input.GetJoystickVector(), Is.EqualTo(Vector3.zero),
                "Destroying an old Canvas must not leave a stale movement vector.");
        }
        finally
        {
            if (joystickObject != null) Object.DestroyImmediate(joystickObject);
        }
    }

    [Test]
    public void KeyboardDirectionCombinesDiagonalsAndCancelsOpposites()
    {
        var input = new PlayerInput();
        var states = (Dictionary<InputAction, bool>)typeof(PlayerInput)
            .GetField("inputStates", PrivateInstance).GetValue(input);
        states[InputAction.Up] = true;
        states[InputAction.Right] = true;
        Assert.That(input.GetMovementDirection(), Is.EqualTo((Vector3.forward + Vector3.right).normalized));

        states[InputAction.Down] = true;
        Assert.That(input.GetMovementDirection(), Is.EqualTo(Vector3.right));
        states[InputAction.Left] = true;
        Assert.That(input.GetMovementDirection(), Is.EqualTo(Vector3.zero));
    }

    private void InvokePrivate(string methodName)
    {
        typeof(PlayerMovement).GetMethod(methodName, PrivateInstance).Invoke(movement, null);
    }
}
