using System;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoomButton : MonoBehaviour
{
    [SerializeField] private int MaxPlayers;
    [SerializeField] private TextMeshProUGUI label;

    private Button button;

    public string RoomName { get; private set; }
    public event Action JoinStarted;

    public void Init(int roomId, string lobbyName)
    {
        MaxPlayers = roomId + 1;
        // Previous clients replace the return canvas and spawn players before the room fills.
        RoomName = $"{lobbyName}_v2_Room{MaxPlayers}P";
        button = GetComponent<Button>();
        button.interactable = false;
        button.onClick.AddListener(OnButtonClick);

        button.targetGraphic.color = Color.white;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.075f, 0.19f, 0.34f);
        colors.highlightedColor = new Color(0.11f, 0.32f, 0.55f);
        colors.pressedColor = new Color(0.045f, 0.13f, 0.24f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.09f, 0.13f, 0.2f);
        button.colors = colors;

        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(6f, 4f);
        labelRect.offsetMax = new Vector2(-6f, -4f);
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = TMPro.FontStyles.Bold;
        label.color = Color.white;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12f;
        label.fontSizeMax = 28f;
        label.overflowMode = TextOverflowModes.Truncate;
        label.raycastTarget = false;
    }

    private void OnButtonClick()
    {
        var roomOptions = new RoomOptions
        {
            CleanupCacheOnLeave = true,
            PlayerTtl = 0,
            EmptyRoomTtl = 0,
            MaxPlayers = MaxPlayers
        };
        PhotonNetwork.AutomaticallySyncScene = true;

        if (PhotonNetwork.JoinOrCreateRoom(RoomName, roomOptions,
                ResolveTargetLobby(PhotonNetwork.CurrentLobby)))
            JoinStarted?.Invoke();
    }

    public static TypedLobby ResolveTargetLobby(TypedLobby currentLobby)
    {
        return currentLobby != null && !string.IsNullOrEmpty(currentLobby.Name)
            ? currentLobby
            : TypedLobby.Default;
    }

    public void SetPlayerCount(int playerCount, bool isOpen = true)
    {
        string occupancy = isOpen ? $"{playerCount} / {MaxPlayers}" : "IN MATCH";
        label.text = $"{MaxPlayers} PLAYERS\n{occupancy}";
        button.interactable = isOpen && playerCount < MaxPlayers;
    }
}
