using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
[DefaultExecutionOrder(100)]
public sealed class PlayerPowerOverlay : MonoBehaviour
{
    private const float NearbyDistance = 5f;
    private const float DamageVisibilitySeconds = 1.8f;
    private const float HeadGap = 3f;
    private static readonly Vector2 NumberSize = new Vector2(64f, 25f);
    private static readonly Vector2 BarSize = new Vector2(43f, 7f);
    private static readonly Color EmptyBar = new Color(0.025f, 0.04f, 0.06f, 0.95f);
    private static readonly Color HealthyFill = new Color(0.42f, 0.95f, 0.61f);
    private static readonly Color LowFill = new Color(1f, 0.37f, 0.24f);

    private sealed class Badge
    {
        public Player_Base player;
        public PowerGageIF power;
        public RectTransform root;
        public Text number;
        public Image track;
        public Image fill;
        public float headHeight;
        public float previousPower = float.NaN;
        public float damageVisibleUntil = float.NegativeInfinity;
        public bool usesOverheadPresentation;
        public Rect bounds;
        public float distanceSquared;
        public int displayedCurrent = -1;
        public int displayedMaximum = -1;
        public float displayedFraction = -1f;
    }

    private readonly List<Badge> badges = new List<Badge>();
    private readonly List<Badge> opponents = new List<Badge>();
    private readonly List<Rect> blockedAreas = new List<Rect>();
    private readonly Vector3[] corners = new Vector3[4];
    private static readonly string[] HudAreaNames =
        { "ReturnTitle", "StageStatus", "OpponentStatus", "ItemStatus", "JoystickPlayer" };
    private readonly RectTransform[] hudAreas = new RectTransform[HudAreaNames.Length];
    private RectTransform layer;
    private Canvas gameCanvas;
    private Font badgeFont;
    private Camera sceneCamera;

    private void Awake()
    {
        gameCanvas = GetComponent<Canvas>();
        layer = MakeRect("OverheadPower", transform);
        Stretch(layer);
        layer.SetAsFirstSibling();
        layer.gameObject.AddComponent<Canvas>();
        badgeFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        for (int i = 0; i < HudAreaNames.Length; i++)
            hudAreas[i] = transform.Find(HudAreaNames[i]) as RectTransform;
    }

    private void OnEnable()
    {
        Player_Base.onPlayerAdded.AddListener(OnPlayerAdded);
        Player_Base.onPlayerRemoved.AddListener(OnPlayerRemoved);
        foreach (Player_Base player in FindObjectsOfType<Player_Base>())
            OnPlayerAdded(player);
    }

    private void OnDisable()
    {
        Player_Base.onPlayerAdded.RemoveListener(OnPlayerAdded);
        Player_Base.onPlayerRemoved.RemoveListener(OnPlayerRemoved);
        foreach (Badge badge in badges)
            RemoveBadge(badge);
        badges.Clear();
    }

    private void OnPlayerAdded(Player_Base player)
    {
        foreach (Badge existing in badges)
            if (existing.player == player) return;

        CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
        var badge = new Badge
        {
            player = player,
            root = MakeRect("Power_" + player.name, layer),
            headHeight = capsule != null ? capsule.center.y + capsule.height * 0.5f : 1.6f
        };
        badge.root.anchorMin = badge.root.anchorMax = new Vector2(0.5f, 0.5f);
        badge.number = MakeRect("Value", badge.root).gameObject.AddComponent<Text>();
        Stretch(badge.number.rectTransform);
        badge.number.raycastTarget = false;
        badge.number.font = badgeFont;
        badge.number.fontSize = 22;
        badge.number.fontStyle = FontStyle.Bold;
        badge.number.alignment = TextAnchor.MiddleCenter;
        badge.number.horizontalOverflow = HorizontalWrapMode.Overflow;
        badge.number.verticalOverflow = VerticalWrapMode.Overflow;
        badge.number.color = Color.white;
        Outline outline = badge.number.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.98f);
        outline.effectDistance = new Vector2(1.6f, -1.6f);

        badge.track = MakeImage("Bar", badge.root, EmptyBar);
        Stretch(badge.track.rectTransform);
        badge.fill = MakeImage("Fill", badge.track.transform, HealthyFill);
        Stretch(badge.fill.rectTransform);
        badge.fill.rectTransform.offsetMin = new Vector2(1f, 1f);
        badge.fill.rectTransform.offsetMax = new Vector2(-1f, -1f);
        badge.root.gameObject.SetActive(false);
        badges.Add(badge);
    }

    private void OnPlayerRemoved(Player_Base player)
    {
        for (int i = badges.Count - 1; i >= 0; i--)
        {
            if (badges[i].player != player) continue;
            RemoveBadge(badges[i]);
            badges.RemoveAt(i);
        }
    }

    private static void RemoveBadge(Badge badge)
    {
        if (badge.power != null && badge.usesOverheadPresentation)
            badge.power.SetOverheadPresentation(false);
        if (badge.root != null) Destroy(badge.root.gameObject);
    }

    private void LateUpdate()
    {
        if (sceneCamera == null) sceneCamera = Camera.main;
        Player_Base local = null;
        foreach (Badge badge in badges)
            if (GameStatusHudController.IsLocalPlayer(badge.player))
            {
                local = badge.player;
                break;
            }

        blockedAreas.Clear();
        foreach (RectTransform area in hudAreas)
            if (area != null && area.gameObject.activeInHierarchy)
                blockedAreas.Add(GetBounds(area));
        opponents.Clear();

        foreach (Badge badge in badges)
        {
            if (!UpdateBadge(badge, local))
            {
                SetVisible(badge, false);
                continue;
            }
            if (badge.player == local) ShowIfClear(badge);
            else opponents.Add(badge);
        }

        opponents.Sort(CompareDistance);
        foreach (Badge badge in opponents) ShowIfClear(badge);
    }

    private bool UpdateBadge(Badge badge, Player_Base local)
    {
        if (badge.player == null || !badge.player.isActiveAndEnabled || sceneCamera == null)
            return false;
        if (badge.power == null) badge.power = badge.player.GetComponent<PowerGageIF>();
        if (badge.power == null || !badge.power.TryGetPower(out float current, out float maximum))
            return false;
        if (!badge.usesOverheadPresentation)
        {
            badge.power.SetOverheadPresentation(true);
            badge.usesOverheadPresentation = true;
        }
        if (current < badge.previousPower)
            badge.damageVisibleUntil = Time.unscaledTime + DamageVisibilitySeconds;
        badge.previousPower = current;

        bool isLocal = badge.player == local;
        badge.distanceSquared = local == null ? float.PositiveInfinity :
            (badge.player.transform.position - local.transform.position).sqrMagnitude;
        if (current <= 0f || (!isLocal &&
            badge.distanceSquared > NearbyDistance * NearbyDistance &&
            Time.unscaledTime >= badge.damageVisibleUntil))
            return false;

        Vector3 head = badge.player.transform.TransformPoint(Vector3.up * badge.headHeight);
        Vector3 screen = sceneCamera.WorldToScreenPoint(head);
        // The WebGL canvas is already inset by the page. Its live projected
        // bounds stay in sync with the game after a browser orientation change.
        if (screen.z <= sceneCamera.nearClipPlane || !sceneCamera.pixelRect.Contains(screen))
            return false;

        Camera uiCamera = gameCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : gameCanvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            layer, screen, uiCamera, out Vector2 point)) return false;

        Vector2 size = isLocal ? NumberSize : BarSize;
        Vector2 center = point + Vector2.up * (size.y * 0.5f + HeadGap);
        Rect bounds = new Rect(center - size * 0.5f, size);
        if (!layer.rect.Contains(bounds.min) || !layer.rect.Contains(bounds.max)) return false;
        badge.bounds = bounds;
        badge.root.sizeDelta = size;
        badge.root.anchoredPosition = center;
        badge.number.enabled = isLocal;
        badge.track.enabled = !isLocal;
        badge.fill.enabled = !isLocal;

        if (isLocal) RefreshNumber(badge, current, maximum);
        else RefreshBar(badge, current / maximum);
        return true;
    }

    private void ShowIfClear(Badge badge)
    {
        foreach (Rect area in blockedAreas)
            if (badge.bounds.Overlaps(area))
            {
                SetVisible(badge, false);
                return;
            }
        SetVisible(badge, true);
        blockedAreas.Add(badge.bounds);
    }

    private static void SetVisible(Badge badge, bool visible)
    {
        if (badge.root.gameObject.activeSelf != visible)
            badge.root.gameObject.SetActive(visible);
    }

    private Rect GetBounds(RectTransform area)
    {
        area.GetWorldCorners(corners);
        Vector2 minimum = layer.InverseTransformPoint(corners[0]);
        Vector2 maximum = layer.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
    }

    private static int CompareDistance(Badge left, Badge right) =>
        left.distanceSquared.CompareTo(right.distanceSquared);

    private static void RefreshNumber(Badge badge, float current, float maximum)
    {
        int currentNumber = Mathf.CeilToInt(current);
        int maximumNumber = Mathf.CeilToInt(maximum);
        if (currentNumber == badge.displayedCurrent && maximumNumber == badge.displayedMaximum)
            return;
        badge.displayedCurrent = currentNumber;
        badge.displayedMaximum = maximumNumber;
        badge.number.text = currentNumber + "/" + maximumNumber;
    }

    private static void RefreshBar(Badge badge, float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        if (Mathf.Approximately(fraction, badge.displayedFraction)) return;
        badge.displayedFraction = fraction;
        badge.fill.rectTransform.anchorMax = new Vector2(fraction, 1f);
        badge.fill.color = Color.Lerp(LowFill, HealthyFill, fraction);
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        Image image = MakeRect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
