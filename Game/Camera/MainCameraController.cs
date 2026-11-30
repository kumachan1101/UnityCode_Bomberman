using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

public struct StageCameraPose
{
    public Vector3 Position { get; }
    public Quaternion Rotation { get; }
    public float FieldOfView { get; }

    public StageCameraPose(Vector3 position, Quaternion rotation, float fieldOfView)
    {
        Position = position;
        Rotation = rotation;
        FieldOfView = fieldOfView;
    }
}

[RequireComponent(typeof(Camera))]
public class MainCameraController : MonoBehaviour
{
    private static MainCameraController instance;

    [SerializeField] private Vector3 followOffset = new Vector3(0f, 12f, -8f);
    [SerializeField, Min(0f)] private float lookHeight = 0.5f;
    [SerializeField, Min(0.01f)] private float smoothTime = 0.15f;
    [SerializeField, Range(30f, 90f)] private float followFieldOfView = 60f;
    [SerializeField, Range(40f, 80f)] private float stageOverviewFieldOfView = 58f;
    [SerializeField, Range(50f, 85f)] private float stageOverviewPitch = 68f;

    private Camera followCamera;
    private Player_Base followTarget;
    private Vector3 followPosition;
    private Vector3 followVelocity;
    private Vector3 overviewPosition;
    private Quaternion overviewRotation;
    private float overviewFieldOfView;
    private float nextTargetSearchTime;
    private Vector3 baseCameraPosition;
    private Quaternion baseCameraRotation;
    private float impactShakeRemaining;
    private float impactShakeDuration;
    private float impactShakeMagnitude;
    private int lastOverviewX = -1;
    private int lastOverviewZ = -1;
    private float lastOverviewAspect = -1f;
    private float lastOverviewDisplayAspect = -1f;
    private int lastOverviewGaugeCount = -1;
    private float nextOverviewLayoutRefreshTime;
    private bool isGameplayScene;
    private Rect defaultViewportRect;

    private const float TargetSearchInterval = 0.5f;
    private const float OverviewLayoutRefreshInterval = 0.25f;
    public const int OverviewFieldThreshold = 24;
    // Wide stages render only inside the middle gameplay lane. Power gauges and
    // stage information stay above it; item status and touch controls stay below.
    public static readonly Rect StageOverviewViewport =
        new Rect(0f, 0.32f, 1f, 0.48f);

    public float ImpactShakeRemaining => impactShakeRemaining;
    public float ImpactShakeMagnitude => impactShakeMagnitude;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this.gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(this.gameObject);
        followCamera = GetComponent<Camera>();
        defaultViewportRect = followCamera.rect;
        overviewPosition = transform.position;
        overviewRotation = transform.rotation;
        overviewFieldOfView = followCamera.fieldOfView;
        isGameplayScene = IsGameplayScene(SceneManager.GetActiveScene().name);
        SetBaseCameraPose(overviewPosition, overviewRotation);

        // Keep existing prefab references, but give automatic following sole control.
        CameraControlWithButtons buttons = GetComponent<CameraControlWithButtons>();
        if (buttons != null) buttons.enabled = false;
        JoystickCameraController joystick = GetComponent<JoystickCameraController>();
        if (joystick != null) joystick.enabled = false;
    }

    void OnEnable()
    {
        if (instance != this) return;
        Player_Base.onPlayerAdded.AddListener(OnPlayerAdded);
        Player_Base.onPlayerRemoved.AddListener(OnPlayerRemoved);
        SceneManager.sceneLoaded += OnSceneLoaded;
        FindLocalPlayer();
    }

    void OnDisable()
    {
        Player_Base.onPlayerAdded.RemoveListener(OnPlayerAdded);
        Player_Base.onPlayerRemoved.RemoveListener(OnPlayerRemoved);
        SceneManager.sceneLoaded -= OnSceneLoaded;
        followTarget = null;
        followVelocity = Vector3.zero;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private static bool IsLocalPlayer(Player_Base player)
    {
        if (player == null || !player.isActiveAndEnabled) return false;
        if (player is Player) return true;
        if (!(player is Player_Online) || player is Player_Online_Dummy) return false;
        PhotonView view = player.GetComponent<PhotonView>();
        return view != null && view.IsMine;
    }

    private void FindLocalPlayer()
    {
        foreach (Player_Base player in FindObjectsOfType<Player_Base>())
        {
            OnPlayerAdded(player);
            if (followTarget != null) break;
        }
    }

    private void OnPlayerAdded(Player_Base player)
    {
        if (followTarget != null || !IsLocalPlayer(player)) return;
        followTarget = player;
        nextTargetSearchTime = 0f;
        followPosition = player.transform.position + Vector3.up * lookHeight;
        followVelocity = Vector3.zero;
        if (ShouldShowWholeStage(GameManager.xmax, GameManager.zmax))
        {
            ApplyStageOverview();
            return;
        }
        followCamera.fieldOfView = followFieldOfView;
        ApplyFollowPosition();
    }

    private void OnPlayerRemoved(Player_Base player)
    {
        if (followTarget != player) return;
        followTarget = null;
        nextTargetSearchTime = 0f;
        followVelocity = Vector3.zero;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        followTarget = null;
        nextTargetSearchTime = 0f;
        followVelocity = Vector3.zero;
        isGameplayScene = IsGameplayScene(scene.name);
        followCamera.rect = defaultViewportRect;
        lastOverviewX = -1;
        lastOverviewZ = -1;
        lastOverviewAspect = -1f;
        lastOverviewDisplayAspect = -1f;
        lastOverviewGaugeCount = -1;
        nextOverviewLayoutRefreshTime = 0f;
        SetBaseCameraPose(overviewPosition, overviewRotation);
        followCamera.fieldOfView = overviewFieldOfView;
        FindLocalPlayer();
    }

    void LateUpdate()
    {
        UpdateFollow(Time.deltaTime);
        UpdateImpactShake(Time.unscaledDeltaTime);
    }

    private void UpdateFollow(float deltaTime)
    {
        if ((isGameplayScene || followTarget != null) &&
            ShouldShowWholeStage(GameManager.xmax, GameManager.zmax))
        {
            float displayAspect = Mathf.Max(0.2f,
                Screen.width / (float)Mathf.Max(1, Screen.height));
            bool refreshLayout = Time.unscaledTime >= nextOverviewLayoutRefreshTime;
            int gaugeCount = refreshLayout
                ? FindObjectsOfType<PowerGage_Slider>().Length
                : lastOverviewGaugeCount;
            if (lastOverviewX != GameManager.xmax || lastOverviewZ != GameManager.zmax ||
                !Mathf.Approximately(lastOverviewDisplayAspect, displayAspect) ||
                (refreshLayout && gaugeCount != lastOverviewGaugeCount))
            {
                ApplyStageOverview();
            }
            if (refreshLayout)
                nextOverviewLayoutRefreshTime = Time.unscaledTime +
                    OverviewLayoutRefreshInterval;
            return;
        }

        if (followTarget == null)
        {
            if (Time.unscaledTime < nextTargetSearchTime) return;
            nextTargetSearchTime = Time.unscaledTime + TargetSearchInterval;
            FindLocalPlayer();
            if (followTarget == null) return;
        }

        if (!IsLocalPlayer(followTarget))
        {
            followTarget = null;
            followVelocity = Vector3.zero;
            nextTargetSearchTime = Time.unscaledTime + TargetSearchInterval;
            FindLocalPlayer();
            if (followTarget == null) return;
        }

        Vector3 targetPosition = followTarget.transform.position + Vector3.up * lookHeight;
        followCamera.rect = defaultViewportRect;
        followPosition = Vector3.SmoothDamp(followPosition, targetPosition,
            ref followVelocity, smoothTime, Mathf.Infinity, deltaTime);
        ApplyFollowPosition();

        // A teleport or fast height change must not leave the player off-screen.
        Vector3 viewport = followCamera.WorldToViewportPoint(targetPosition);
        if (viewport.z <= followCamera.nearClipPlane || viewport.x < 0.15f ||
            viewport.x > 0.85f || viewport.y < 0.15f || viewport.y > 0.85f)
        {
            followPosition = targetPosition;
            followVelocity = Vector3.zero;
            ApplyFollowPosition();
        }
    }

    private void ApplyFollowPosition()
    {
        // Keep north fixed so movement controls do not rotate with the character.
        SetBaseCameraPose(followPosition + followOffset,
            Quaternion.LookRotation(-followOffset, Vector3.up));
    }

    private void ApplyStageOverview()
    {
        float displayAspect = Mathf.Max(0.2f,
            Screen.width / (float)Mathf.Max(1, Screen.height));
        int gaugeCount = FindObjectsOfType<PowerGage_Slider>().Length;
        followCamera.rect = CalculateStageOverviewViewport(displayAspect, gaugeCount);
        float aspect = Mathf.Max(0.2f, followCamera.aspect);
        StageCameraPose pose = CalculateStageOverview(GameManager.xmax,
            GameManager.zmax, aspect, stageOverviewFieldOfView, stageOverviewPitch);
        followCamera.orthographic = false;
        followCamera.fieldOfView = pose.FieldOfView;
        followVelocity = Vector3.zero;
        SetBaseCameraPose(pose.Position, pose.Rotation);
        lastOverviewX = GameManager.xmax;
        lastOverviewZ = GameManager.zmax;
        lastOverviewAspect = aspect;
        lastOverviewDisplayAspect = displayAspect;
        lastOverviewGaugeCount = gaugeCount;
        nextOverviewLayoutRefreshTime = Time.unscaledTime +
            OverviewLayoutRefreshInterval;
    }

    public static Rect CalculateStageOverviewViewport(float displayAspect,
        int gaugeCount)
    {
        float safeAspect = Mathf.Max(0.2f, displayAspect);
        float bottom = safeAspect >= 1.45f ? 0.30f :
            safeAspect >= 1f ? 0.32f : 0.38f;
        float top = gaugeCount <= 2 ? 0.88f :
            gaugeCount <= 4 ? 0.86f :
            gaugeCount <= 6 ? 0.83f : 0.80f;

        // Landscape has spare horizontal space between the two gauge columns.
        // Use it to make the whole field larger instead of preserving a fixed,
        // overly short letterbox. Portrait keeps more room for touch controls.
        if (safeAspect >= 1.65f) top += 0.04f;
        else if (safeAspect >= 1.35f) top += 0.02f;
        else if (safeAspect < 1f) top = Mathf.Min(top, 0.82f);

        top = Mathf.Clamp(top, bottom + 0.34f, 0.92f);
        return new Rect(0f, bottom, 1f, top - bottom);
    }

    public static bool ShouldShowWholeStage(int xMax, int zMax)
    {
        return Mathf.Max(xMax, zMax) >= OverviewFieldThreshold;
    }

    public static StageCameraPose CalculateStageOverview(int xMax, int zMax,
        float aspect, float fieldOfView = 58f, float pitch = 68f)
    {
        float safeAspect = Mathf.Max(0.2f, aspect);
        float safeFov = Mathf.Clamp(fieldOfView, 40f, 80f);
        Quaternion rotation = Quaternion.Euler(Mathf.Clamp(pitch, 50f, 85f), 0f, 0f);
        Vector3 center = new Vector3((Mathf.Max(1, xMax) - 1f) * 0.5f, 0.8f,
            (Mathf.Max(1, zMax) - 1f) * 0.5f);
        float stageScale = Mathf.InverseLerp(OverviewFieldThreshold, 30f,
            Mathf.Max(xMax, zMax));
        float framePadding = Mathf.Lerp(1.45f, 0.75f, stageScale);
        float halfX = Mathf.Max(1f, xMax * 0.5f) + framePadding;
        float halfZ = Mathf.Max(1f, zMax * 0.5f) + framePadding;
        float tangentVertical = Mathf.Tan(safeFov * Mathf.Deg2Rad * 0.5f);
        float tangentHorizontal = tangentVertical * safeAspect;
        Quaternion inverse = Quaternion.Inverse(rotation);
        float distance = 8f;

        for (int xSign = -1; xSign <= 1; xSign += 2)
        {
            for (int zSign = -1; zSign <= 1; zSign += 2)
            {
                for (int heightIndex = 0; heightIndex < 2; heightIndex++)
                {
                    float height = heightIndex == 0 ? -0.8f : 3.2f;
                    Vector3 relative = new Vector3(halfX * xSign, height,
                        halfZ * zSign);
                    Vector3 local = inverse * relative;
                    distance = Mathf.Max(distance,
                        Mathf.Abs(local.x) / tangentHorizontal - local.z,
                        Mathf.Abs(local.y) / tangentVertical - local.z);
                }
            }
        }

        distance += Mathf.Lerp(1.15f, 0.65f, stageScale);
        Vector3 position = center - rotation * Vector3.forward * distance;
        return new StageCameraPose(position, rotation, safeFov);
    }

    private static bool IsGameplayScene(string sceneName)
    {
        return sceneName == "GameScene" || sceneName == "GameOnline" ||
            sceneName == "GameTower" || sceneName == "GameTowerOnline";
    }

    private void SetBaseCameraPose(Vector3 position, Quaternion rotation)
    {
        baseCameraPosition = position;
        baseCameraRotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
    }

    public static void AddExplosionImpulse(Vector3 worldPosition, float strength = 1f)
    {
        if (instance == null || strength <= 0f) return;
        instance.ApplyExplosionImpulse(worldPosition, strength);
    }

    public void ApplyExplosionImpulse(Vector3 worldPosition, float strength = 1f)
    {
        if (strength <= 0f) return;
        float distance = Vector3.Distance(baseCameraPosition, worldPosition);
        float proximity = 1f - Mathf.Clamp01(distance / 28f);
        float magnitude = Mathf.Lerp(0.045f, 0.22f, proximity) *
            Mathf.Clamp(strength, 0.25f, 1.5f);
        float duration = Mathf.Lerp(0.14f, 0.28f, proximity);
        impactShakeMagnitude = Mathf.Max(impactShakeMagnitude, magnitude);
        impactShakeDuration = Mathf.Max(impactShakeDuration, duration);
        impactShakeRemaining = Mathf.Max(impactShakeRemaining, duration);
    }

    public void AdvanceImpactShake(float unscaledDeltaTime)
    {
        UpdateImpactShake(unscaledDeltaTime);
    }

    private void UpdateImpactShake(float unscaledDeltaTime)
    {
        if (impactShakeRemaining <= 0f)
        {
            transform.SetPositionAndRotation(baseCameraPosition, baseCameraRotation);
            impactShakeMagnitude = 0f;
            return;
        }

        impactShakeRemaining = Mathf.Max(0f, impactShakeRemaining - unscaledDeltaTime);
        float progress = impactShakeDuration <= 0f ? 1f :
            1f - impactShakeRemaining / impactShakeDuration;
        float envelope = 1f - progress;
        float phase = Time.unscaledTime * 48f;
        float horizontal = (Mathf.PerlinNoise(phase, 0.17f) - 0.5f) * 2f;
        float vertical = (Mathf.PerlinNoise(0.43f, phase) - 0.5f) * 2f;
        Vector3 localOffset = new Vector3(horizontal, vertical * 0.65f, 0f) *
            impactShakeMagnitude * envelope;
        float roll = horizontal * impactShakeMagnitude * envelope * 7f;
        transform.SetPositionAndRotation(baseCameraPosition + baseCameraRotation * localOffset,
            baseCameraRotation * Quaternion.Euler(vertical * 0.35f, horizontal * 0.45f, roll));
    }
}
