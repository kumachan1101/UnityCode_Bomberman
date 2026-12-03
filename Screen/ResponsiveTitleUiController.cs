using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ResponsiveTitleUiController : MonoBehaviour
{
    public static readonly Vector2 PreferredButtonSize = new Vector2(460f, 120f);

    private const float Margin = 44f;
    private const float Gap = 40f;
    private const float StagePickerHeight = 92f;
    private const float StagePickerGap = 25f;
    private const float StagePickerSpace = StagePickerHeight + StagePickerGap;
    private const float RefreshInterval = 0.25f;
    private static readonly string[] ButtonNames =
    {
        "LocalPlay", "TowerLocalPlay", "OnlinePlay", "TowerOnlinePlay"
    };

    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;
    private Rect lastSafeArea;
    private float nextRefreshTime;
    private RectTransform stagePicker;
    private Text stagePreviewText;
    public int SelectedLocalStage { get; private set; } = 1;

    private void OnEnable()
    {
        if (stagePicker == null) BuildStagePicker();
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
        Canvas canvas = GetComponent<Canvas>();
        RectTransform canvasRect = transform as RectTransform;
        if (canvas == null || canvasRect == null) return;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ResponsiveGameUiController.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        Canvas.ForceUpdateCanvases();
        Vector2 canvasSize = canvasRect.rect.size;
        if (canvasSize.x <= 0f || canvasSize.y <= 0f)
            canvasSize = ResponsiveGameUiController.ReferenceResolution;
        Vector4 safeInsets = ResponsiveGameUiController.CalculateSafeInsets(
            canvasSize, new Vector2(Screen.width, Screen.height), Screen.safeArea);
        bool portrait = canvasSize.y > canvasSize.x;
        Vector2 buttonSize = CalculateButtonSize(canvasSize, safeInsets, portrait);

        for (int index = 0; index < ButtonNames.Length; index++)
        {
            RectTransform button = transform.Find(ButtonNames[index]) as RectTransform;
            if (button == null) continue;
            button.anchorMin = button.anchorMax = new Vector2(0.5f, 0.5f);
            button.pivot = new Vector2(0.5f, 0.5f);
            button.sizeDelta = buttonSize;
            button.anchoredPosition = CalculateButtonPosition(
                index, canvasSize, safeInsets, buttonSize, portrait);

            Text text = button.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 20;
                text.resizeTextMaxSize = 42;
            }
        }

        if (stagePicker != null)
        {
            float buttonRowsHeight = portrait ? 4f * buttonSize.y + 3f * Gap
                : 2f * buttonSize.y + Gap;
            Vector2 safeCenter = new Vector2((safeInsets.x - safeInsets.y) * 0.5f,
                (safeInsets.w - safeInsets.z) * 0.5f);
            float width = portrait ? buttonSize.x : 2f * buttonSize.x + Gap;
            stagePicker.sizeDelta = new Vector2(width, StagePickerHeight);
            stagePicker.anchoredPosition =
                safeCenter + Vector2.up * ((buttonRowsHeight + StagePickerGap) * 0.5f);
        }

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
        lastSafeArea = Screen.safeArea;
        nextRefreshTime = Time.unscaledTime + RefreshInterval;
    }

    public static Vector2 CalculateButtonSize(Vector2 canvasSize,
        Vector4 safeInsets, bool portrait)
    {
        float availableWidth = Mathf.Max(1f, canvasSize.x - safeInsets.x - safeInsets.y);
        float availableHeight = Mathf.Max(1f, canvasSize.y - safeInsets.z - safeInsets.w);
        float maxWidth = portrait
            ? availableWidth - Margin * 2f
            : (availableWidth - Margin * 2f - Gap) * 0.5f;
        float maxHeight = portrait
            ? (availableHeight - Margin * 2f - Gap * 3f - StagePickerSpace) * 0.25f
            : (availableHeight - Margin * 2f - Gap - StagePickerSpace) * 0.5f;
        return new Vector2(
            Mathf.Clamp(PreferredButtonSize.x, 180f, Mathf.Max(180f, maxWidth)),
            Mathf.Clamp(PreferredButtonSize.y, 72f, Mathf.Max(72f, maxHeight)));
    }

    public static Vector2 CalculateButtonPosition(int index, Vector2 canvasSize,
        Vector4 safeInsets, Vector2 buttonSize, bool portrait)
    {
        float safeLeft = safeInsets.x;
        float safeRight = canvasSize.x - safeInsets.y;
        float safeBottom = safeInsets.w;
        float safeTop = canvasSize.y - safeInsets.z;
        Vector2 safeCenter = new Vector2(
            (safeLeft + safeRight - canvasSize.x) * 0.5f,
            (safeBottom + safeTop - canvasSize.y - StagePickerSpace) * 0.5f);

        if (portrait)
        {
            float y = (1.5f - Mathf.Clamp(index, 0, 3)) * (buttonSize.y + Gap);
            return safeCenter + new Vector2(0f, y);
        }

        int clamped = Mathf.Clamp(index, 0, 3);
        int row = clamped / 2;
        int column = clamped % 2 == 0 ? 1 : 0;
        return safeCenter + new Vector2(
            (column - 0.5f) * (buttonSize.x + Gap),
            (0.5f - row) * (buttonSize.y + Gap));
    }

    private void BuildStagePicker()
    {
        GameObject panel = new GameObject("LocalStagePicker",
            typeof(RectTransform), typeof(Image));
        stagePicker = panel.GetComponent<RectTransform>();
        stagePicker.SetParent(transform, false);
        stagePicker.anchorMin = stagePicker.anchorMax = new Vector2(0.5f, 0.5f);
        Image background = panel.GetComponent<Image>();
        background.color = new Color(0.035f, 0.075f, 0.13f, 1f);
        background.raycastTarget = false;

        stagePreviewText = CreatePickerText("SelectedStage", stagePicker);
        stagePreviewText.rectTransform.offsetMin = new Vector2(74f, 5f);
        stagePreviewText.rectTransform.offsetMax = new Vector2(-74f, -5f);
        CreateStageArrow("PreviousStage", "<", -1);
        CreateStageArrow("NextStage", ">", 1);
        RefreshStagePreview();
    }

    private void CreateStageArrow(string name, string label, int delta)
    {
        GameObject arrow = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = arrow.GetComponent<RectTransform>();
        rect.SetParent(stagePicker, false);
        rect.anchorMin = rect.anchorMax = new Vector2(delta < 0 ? 0f : 1f, 0.5f);
        rect.sizeDelta = new Vector2(68f, StagePickerHeight);
        rect.anchoredPosition = new Vector2(-delta * 34f, 0f);
        Image image = arrow.GetComponent<Image>();
        image.color = new Color(0.08f, 0.22f, 0.39f, 1f);
        Button button = arrow.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() =>
        {
            int count = GameManager.StageLimit;
            SelectedLocalStage = (SelectedLocalStage - 1 + delta + count) % count + 1;
            RefreshStagePreview();
        });
        CreatePickerText("Arrow", rect).text = label;
    }

    private void RefreshStagePreview()
    {
        StageVariationProfile profile = StageVariationRules.GetProfile(SelectedLocalStage);
        stagePreviewText.text = "LOCAL STAGE " + SelectedLocalStage + "/" +
            GameManager.StageLimit + "  •  " + profile.DisplayName +
            "\n" + StageVariationRules.DescribeLocalStage(profile.Gimmick);
    }

    private static Text CreatePickerText(string name, RectTransform parent)
    {
        GameObject label = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rect = label.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Text text = label.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontStyle = FontStyle.Bold;
        text.fontSize = 26;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 26;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }
}
