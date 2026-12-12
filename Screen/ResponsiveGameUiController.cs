using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class ResponsiveGameUiController : MonoBehaviour
{
    public static readonly Vector2 ReferenceResolution = new Vector2(1280f, 720f);
    public static readonly Vector2 BombButtonSize = new Vector2(196f, 196f);
    public static readonly Vector2 MovementJoystickSize = new Vector2(248f, 248f);
    public static readonly Vector2 ReturnButtonSize = new Vector2(240f, 76f);
    public static readonly Vector2 OnlineReturnButtonSize = new Vector2(280f, 104f);
    // 420x64 is a little over twice the previous visible area (300x42) while
    // still fitting all eight players in one 720p column.
    public static readonly Vector2 PowerGaugeSize = new Vector2(420f, 64f);

    private const float Margin = 28f;
    public const float BottomControlHorizontalMargin = 26f;
    private const float BottomControlVerticalMargin = 34f;
    public const float BottomLaneGap = 20f;
    public const float MinimumStatusPanelWidth = 420f;
    public const float MinimumControlScale = 0.62f;
    public const float GaugeGap = 8f;
    public const float TopGaugeMargin = 8f;
    public const float TopCenterHudReservation = 240f;
    private const float CompactLayoutWidth = 900f;
    private const float RefreshInterval = 0.25f;

    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;
    private Rect lastSafeArea;
    private float nextRefreshTime;

    private void OnEnable()
    {
        RefreshLayout();
    }

    private void Update()
    {
        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight ||
            Screen.safeArea != lastSafeArea || Time.unscaledTime >= nextRefreshTime)
        {
            RefreshLayout();
        }
    }

    public void RefreshLayout()
    {
        Canvas[] canvases = FindObjectsOfType<Canvas>();
        foreach (Canvas canvas in canvases)
        {
            if (IsManagedCanvas(canvas)) ConfigureScaler(canvas);
        }

        Canvas.ForceUpdateCanvases();
        LayoutMainControls();

        foreach (Canvas canvas in canvases)
        {
            LayoutReturnButton(canvas);
            LayoutTowerActionButton(canvas);
        }

        foreach (PowerGage_Slider gauge in FindObjectsOfType<PowerGage_Slider>())
            LayoutPowerGauge(gauge);

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
        lastSafeArea = Screen.safeArea;
        nextRefreshTime = Time.unscaledTime + RefreshInterval;
    }

    public static void LayoutPowerGauge(PowerGage_Slider gauge)
    {
        if (gauge == null || gauge.UsesOverheadPresentation) return;
        Canvas canvas = gauge.GetComponent<Canvas>();
        RectTransform slider = gauge.transform.Find("Slider") as RectTransform;
        RectTransform canvasRect = canvas != null ? canvas.transform as RectTransform : null;
        if (canvas == null || slider == null || canvasRect == null) return;

        ConfigureScaler(canvas);
        Vector4 safe = GetSafeInsets(canvasRect);
        Vector2 canvasSize = GetCanvasSize(canvasRect);
        float availableWidth = canvasSize.x - safe.x - safe.y;
        float topMargin = GetPowerGaugeTopMargin(availableWidth);
        int gaugeCount = FindObjectsOfType<PowerGage_Slider>().Length;
        Vector2 gaugeSlotSize = CalculatePowerGaugeSize(availableWidth, gaugeCount);
        Vector2 gaugeSize = gauge.IsLocalGauge
            ? gaugeSlotSize
            : new Vector2(gaugeSlotSize.x * 0.78f, gaugeSlotSize.y * 0.82f);
        float gaugeGap = gaugeCount > 8 ? 4f : GaugeGap;
        int position = Mathf.Max(0, gauge.GetPlayerPosition() - 1);
        bool towerMatch = FindObjectsOfType<PowerGage_Slider_Tower>().Length > 0;
        bool towerGauge = gauge is PowerGage_Slider_Tower;
        int column = towerMatch ? (towerGauge ? 1 : 0) : position % 2;
        int row = towerMatch ? position : position / 2;
        float vertical = safe.z + topMargin + gaugeSlotSize.y * 0.5f +
            row * (gaugeSlotSize.y + gaugeGap);
        bool rightColumn = column == 1;

        slider.anchorMin = slider.anchorMax = rightColumn ? Vector2.one : new Vector2(0f, 1f);
        slider.pivot = new Vector2(0.5f, 0.5f);
        slider.sizeDelta = gaugeSize;
        float horizontal = TopGaugeMargin + gaugeSize.x * 0.5f;
        slider.anchoredPosition = rightColumn
            ? new Vector2(-(safe.y + horizontal), -vertical)
            : new Vector2(safe.x + horizontal, -vertical);
    }

    private static void ConfigureScaler(Canvas canvas)
    {
        if (canvas == null || canvas.renderMode == RenderMode.WorldSpace) return;
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) return;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    private static bool IsManagedCanvas(Canvas canvas)
    {
        if (canvas == null || canvas.renderMode == RenderMode.WorldSpace) return false;
        Transform root = canvas.transform;
        return root.Find("JoystickPlayer") != null || root.Find("bom") != null ||
            root.Find("ReturnTitle") != null || root.Find("SpawnPlayer") != null ||
            root.Find("MatchmakingView") != null ||
            canvas.GetComponent<PowerGage_Slider>() != null;
    }

    private void LayoutMainControls()
    {
        Canvas canvas = GetComponent<Canvas>();
        RectTransform canvasRect = transform as RectTransform;
        if (canvas == null || canvasRect == null) return;

        Vector4 safe = GetSafeInsets(canvasRect);
        Vector2 canvasSize = GetCanvasSize(canvasRect);
        float controlScale = CalculateBottomControlScale(canvasSize, safe);
        Vector2 joystickSize = MovementJoystickSize * controlScale;
        Transform joystick = transform.Find("JoystickPlayer");
        LayoutBottomCorner(joystick as RectTransform,
            canvasSize, joystickSize, safe, false);
        StyleMovementJoystick(joystick);

        Transform bomb = transform.Find("bom");
        if (bomb != null)
        {
            bomb.gameObject.SetActive(false);
        }
    }

    private static void LayoutBottomCorner(RectTransform rect, Vector2 canvasSize,
        Vector2 size, Vector4 safeInsets, bool right)
    {
        if (rect == null) return;
        rect.anchorMin = rect.anchorMax = right ? Vector2.right : Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = CalculateBottomCornerPosition(
            canvasSize, size, safeInsets, right);
    }

    // Safe-area clamping also protects controls when the WebGL canvas changes size
    // while a phone is rotating or while the browser toolbar is expanding.
    public static Vector2 CalculateBottomCornerPosition(Vector2 canvasSize,
        Vector2 size, Vector4 safeInsets, bool right)
    {
        float halfWidth = size.x * 0.5f;
        float halfHeight = size.y * 0.5f;
        float left = safeInsets.x + BottomControlHorizontalMargin + halfWidth;
        float rightEdge = canvasSize.x - safeInsets.y -
            BottomControlHorizontalMargin - halfWidth;
        float bottom = safeInsets.w + BottomControlVerticalMargin + halfHeight;
        float top = canvasSize.y - safeInsets.z -
            BottomControlVerticalMargin - halfHeight;

        float x = right ? Mathf.Max(left, rightEdge) : Mathf.Min(left, rightEdge);
        float y = Mathf.Min(bottom, top);
        x = Mathf.Clamp(x, halfWidth, Mathf.Max(halfWidth, canvasSize.x - halfWidth));
        y = Mathf.Clamp(y, halfHeight, Mathf.Max(halfHeight, canvasSize.y - halfHeight));
        return new Vector2(right ? x - canvasSize.x : x, y);
    }

    public static float CalculateBottomControlScale(Vector2 canvasSize,
        Vector4 safeInsets)
    {
        float availableWidth = Mathf.Max(1f,
            canvasSize.x - safeInsets.x - safeInsets.y);
        float fixedSpace = BottomControlHorizontalMargin * 2f +
            BottomLaneGap + MinimumStatusPanelWidth;
        float scale = (availableWidth - fixedSpace) /
            MovementJoystickSize.x;
        return Mathf.Clamp(scale, MinimumControlScale, 1f);
    }

    // x/y are the status panel's center in bottom-left Canvas coordinates.
    // z is its width. The left/right limits are derived from the actual scaled
    // controls, so browser aspect-ratio changes can never push the HUD over them.
    public static Vector3 CalculateStatusPanelLane(Vector2 canvasSize,
        Vector4 safeInsets)
    {
        float scale = CalculateBottomControlScale(canvasSize, safeInsets);
        float left = safeInsets.x + BottomControlHorizontalMargin +
            MovementJoystickSize.x * scale + BottomLaneGap;
        float right = canvasSize.x - safeInsets.y - BottomControlHorizontalMargin;
        float laneWidth = Mathf.Max(1f, right - left);
        float width = Mathf.Min(GameStatusHudController.StatusPanelMaximumWidth,
            laneWidth);
        return new Vector3((left + right) * 0.5f,
            safeInsets.w + GameStatusHudController.StatusPanelBottomMargin +
            GameStatusHudController.StatusPanelHeight * 0.5f,
            width);
    }

    private static void LayoutReturnButton(Canvas canvas)
    {
        RectTransform canvasRect = canvas.transform as RectTransform;
        RectTransform button = canvas.transform.Find("ReturnTitle") as RectTransform;
        if (canvasRect == null || button == null) return;
        Vector4 safe = GetSafeInsets(canvasRect);
        Vector2 canvasSize = GetCanvasSize(canvasRect);
        bool online = canvas.GetComponent<ButtonClickScript_Online>() != null;
        Vector2 preferredSize = online ? OnlineReturnButtonSize : ReturnButtonSize;
        float centerWidth = CalculateTopCenterHudWidth(canvasSize, safe);
        Vector2 buttonSize = new Vector2(Mathf.Min(preferredSize.x, centerWidth), preferredSize.y);
        button.anchorMin = button.anchorMax = new Vector2(0.5f, 1f);
        button.pivot = new Vector2(0.5f, 0.5f);
        button.sizeDelta = buttonSize;
        button.anchoredPosition = new Vector2((safe.x - safe.y) * 0.5f,
            -(safe.z + Margin + buttonSize.y * 0.5f));
        Image image = button.GetComponent<Image>();
        if (image != null) image.color = new Color(0.055f, 0.16f, 0.3f, 0.96f);
        Button uiButton = button.GetComponent<Button>();
        if (uiButton != null && image != null)
        {
            uiButton.targetGraphic = image;
            ColorBlock colors = uiButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.78f, 0.32f, 1f);
            colors.pressedColor = new Color(0.76f, 0.9f, 1f, 1f);
            colors.selectedColor = colors.highlightedColor;
            uiButton.colors = colors;
        }
        Text label = button.GetComponentInChildren<Text>(true);
        if (label != null) label.text = online ? "BACK TO MENU" : "TITLE";
        ConfigureLabel(label, 20, 38);
        ConfigureHighContrastLabel(label);
    }

    private static void LayoutTowerActionButton(Canvas canvas)
    {
        RectTransform canvasRect = canvas.transform as RectTransform;
        RectTransform button = canvas.transform.Find("SpawnPlayer") as RectTransform;
        if (canvasRect == null || button == null) return;
        Vector4 safe = GetSafeInsets(canvasRect);
        Vector2 canvasSize = GetCanvasSize(canvasRect);
        float availableWidth = canvasSize.x - safe.x - safe.y;
        Vector2 size = new Vector2(200f, 104f);
        button.anchorMin = button.anchorMax = new Vector2(0.5f, 0f);
        button.pivot = new Vector2(0.5f, 0.5f);
        button.sizeDelta = size;
        button.anchoredPosition = new Vector2(0f,
            safe.w + GetTowerActionBottomMargin(availableWidth) + size.y * 0.5f);
    }

    private static float GetPowerGaugeTopMargin(float availableWidth)
    {
        return TopGaugeMargin;
    }

    private static float GetPowerGaugeWidth(float availableWidth)
    {
        float twoColumnWidth = (availableWidth - TopCenterHudReservation -
            GaugeGap * 2f - TopGaugeMargin * 2f) * 0.5f;
        return Mathf.Clamp(twoColumnWidth, 150f, PowerGaugeSize.x);
    }

    public static Vector2 CalculatePowerGaugeSize(float availableWidth,
        int gaugeCount)
    {
        float width = GetPowerGaugeWidth(availableWidth);
        if (gaugeCount <= 8) return new Vector2(width, PowerGaugeSize.y);

        int rows = Mathf.Max(5, Mathf.CeilToInt(gaugeCount * 0.5f));
        const float crowdedCenterWidth = 320f;
        const float crowdedGap = 4f;
        const float crowdedTopBudget = 264f;
        float crowdedWidth = (availableWidth - crowdedCenterWidth -
            GaugeGap * 2f - TopGaugeMargin * 2f) * 0.5f;
        width = Mathf.Clamp(Mathf.Min(width, crowdedWidth), 250f, PowerGaugeSize.x);
        float height = (crowdedTopBudget - TopGaugeMargin -
            crowdedGap * (rows - 1)) / rows;
        height = Mathf.Clamp(height, 42f, 52f);
        return new Vector2(width, height);
    }

    public static float CalculateTopCenterHudWidth(Vector2 canvasSize,
        Vector4 safeInsets)
    {
        float availableWidth = Mathf.Max(1f,
            canvasSize.x - safeInsets.x - safeInsets.y);
        float gaugeWidth = GetPowerGaugeWidth(availableWidth);
        return Mathf.Max(140f, availableWidth -
            2f * (TopGaugeMargin + gaugeWidth + GaugeGap));
    }

    private static float GetTowerActionBottomMargin(float availableWidth)
    {
        float statusClearance = GameStatusHudController.StatusPanelBottomMargin +
            GameStatusHudController.StatusPanelHeight + GameStatusHudController.PanelGap;
        if (availableWidth >= CompactLayoutWidth) return Mathf.Max(Margin, statusClearance);
        return Mathf.Max(statusClearance,
            Margin + Mathf.Max(MovementJoystickSize.y, BombButtonSize.y) + GaugeGap * 2f);
    }

    private static void ConfigureLabel(Text text, int minSize, int maxSize)
    {
        if (text == null) return;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = minSize;
        text.resizeTextMaxSize = maxSize;
    }

    private static void ConfigureHighContrastLabel(Text text)
    {
        if (text == null) return;
        text.color = Color.white;
        text.fontStyle = FontStyle.Bold;
        Outline outline = text.GetComponent<Outline>();
        if (outline == null) outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    private static void StyleMovementJoystick(Transform joystick)
    {
        if (joystick == null) return;
        Graphic background = joystick.GetComponent<Graphic>();
        if (background != null)
        {
            background.color = new Color(0.04f, 0.72f, 1f, 0.5f);
            Outline outline = joystick.GetComponent<Outline>();
            if (outline == null) outline = joystick.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.1f, 0.92f, 1f, 0.95f);
            outline.effectDistance = new Vector2(5f, -5f);
        }

        Transform handle = joystick.Find("Handle");
        Graphic handleGraphic = handle != null ? handle.GetComponent<Graphic>() : null;
        if (handleGraphic != null)
            handleGraphic.color = new Color(1f, 0.76f, 0.08f, 0.96f);

        Transform existingLabel = joystick.Find("MoveLabel");
        Text label = existingLabel != null ? existingLabel.GetComponent<Text>() : null;
        if (label == null)
        {
            GameObject labelObject = new GameObject("MoveLabel", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            labelObject.transform.SetParent(joystick, false);
            label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.18f, 0.72f);
            rect.anchorMax = new Vector2(0.82f, 0.94f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
        label.text = "MOVE";
        label.alignment = TextAnchor.MiddleCenter;
        label.fontStyle = FontStyle.Bold;
        label.color = Color.white;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 18;
        label.resizeTextMaxSize = 32;
        Outline labelOutline = label.GetComponent<Outline>();
        labelOutline.effectColor = new Color(0f, 0.08f, 0.16f, 0.95f);
        labelOutline.effectDistance = new Vector2(2f, -2f);
    }

    // x: left, y: right, z: top, w: bottom (all in Canvas units).
    private static Vector4 GetSafeInsets(RectTransform canvasRect)
    {
        Vector2 size = GetCanvasSize(canvasRect);
        float screenWidth = Mathf.Max(1f, Screen.width);
        float screenHeight = Mathf.Max(1f, Screen.height);
        return CalculateSafeInsets(size, new Vector2(screenWidth, screenHeight),
            Screen.safeArea);
    }

    public static Vector4 CalculateSafeInsets(Vector2 canvasSize,
        Vector2 screenSize, Rect safeArea)
    {
        float screenWidth = Mathf.Max(1f, screenSize.x);
        float screenHeight = Mathf.Max(1f, screenSize.y);
        return new Vector4(
            Mathf.Max(0f, safeArea.xMin) / screenWidth * canvasSize.x,
            Mathf.Max(0f, screenWidth - safeArea.xMax) / screenWidth * canvasSize.x,
            Mathf.Max(0f, screenHeight - safeArea.yMax) / screenHeight * canvasSize.y,
            Mathf.Max(0f, safeArea.yMin) / screenHeight * canvasSize.y);
    }

    private static Vector2 GetCanvasSize(RectTransform canvasRect)
    {
        Vector2 size = canvasRect.rect.size;
        if (size.x <= 0f || size.y <= 0f) return ReferenceResolution;
        return size;
    }
}

[DisallowMultipleComponent]
public sealed class BombButtonVisualFeedback : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private static readonly Color ReadyColor =
        new Color(0.94f, 0.16f, 0.055f, 0.96f);
    private static readonly Color PressedColor =
        new Color(1f, 0.68f, 0.08f, 1f);

    private Image image;
    private Vector3 restScale = Vector3.one;
    private float tapFeedbackUntil;
    private bool configured;

    private void Awake()
    {
        restScale = transform.localScale;
        image = GetComponent<Image>();
    }

    public void Configure(Image targetImage)
    {
        if (targetImage != null) image = targetImage;
        if (configured) return;
        configured = true;
        restScale = transform.localScale;
        SetPressed(false);
    }

    public void ShowTap()
    {
        tapFeedbackUntil = Time.unscaledTime + 0.14f;
        SetPressed(true);
    }

    private void Update()
    {
        if (tapFeedbackUntil > 0f && Time.unscaledTime >= tapFeedbackUntil)
        {
            tapFeedbackUntil = 0f;
            SetPressed(false);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        tapFeedbackUntil = 0f;
        SetPressed(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        SetPressed(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (tapFeedbackUntil <= 0f) SetPressed(false);
    }

    private void OnDisable()
    {
        tapFeedbackUntil = 0f;
        SetPressed(false);
    }

    private void SetPressed(bool pressed)
    {
        transform.localScale = restScale * (pressed ? 0.9f : 1f);
        if (image != null) image.color = pressed ? PressedColor : ReadyColor;
    }
}
