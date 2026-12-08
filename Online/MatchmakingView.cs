using System;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.UI;

public class MatchmakingView : MonoBehaviourPunCallbacks
{
    protected RoomListUI cRoomListUI;
    protected GameObject gField;

    protected virtual void Awake()
    {
        cRoomListUI = gameObject.AddComponent<RoomListUI>();
        gField = GameObject.Find("Field");
    }

    public override void OnJoinedRoom() => UpdateRoom();
    public override void OnPlayerEnteredRoom(Photon.Realtime.Player newPlayer) => UpdateRoom();
    public override void OnPlayerLeftRoom(Photon.Realtime.Player otherPlayer) => UpdateRoom();

    private void UpdateRoom()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (room == null) return;

        cRoomListUI.ShowWaitingRoom(room.Name, room.PlayerCount);
        if (room.PlayerCount < room.MaxPlayers) return;

        // Choose player slots once the room is full. Actor numbers can have gaps
        // when someone backs out while waiting.
        Photon.Realtime.Player[] players = PhotonNetwork.PlayerList;
        int localSlot = Array.IndexOf(players, PhotonNetwork.LocalPlayer) + 1;
        if (PhotonNetwork.IsMasterClient) room.IsOpen = false;
        gField.GetComponent<PlayerCountManager>().SetPlayerCount(players.Length);
        gField.GetComponent<PlayerPositionManager>().SetPlayerPositions();
        gField.GetComponent<PlayerSpawnManager>().SpawnPlayer(localSlot);

        gameObject.SetActive(false);
        gField.GetComponent<BlockCreateManager>().StartBlockCreation();
        HandleTowerObjects(players.Length);
    }

    protected virtual void HandleTowerObjects(int playerCount) { }
}

public class RoomListUI : MonoBehaviourPunCallbacks
{
    private const float Gap = 12f;
    private const float Margin = 20f;
    private const float StatusHeight = 48f;
    private static readonly float HeaderClearance = GameStatusHudController.StagePanelTopMargin +
        ResponsiveGameUiController.OnlineReturnButtonSize.y +
        GameStatusHudController.PanelGap + GameStatusHudController.StagePanelHeight + 16f;

    private readonly RoomList roomList = new RoomList();
    private readonly List<RoomButton> roomButtons = new List<RoomButton>();
    private CanvasGroup canvasGroup;
    private RectTransform listRect;
    private Text status;
    private string selectedRoom;
    private Rect lastSafeArea;

    private void Start()
    {
        listRect = (RectTransform)transform;
        listRect.anchorMin = Vector2.zero;
        listRect.anchorMax = Vector2.one;
        listRect.offsetMin = Vector2.zero;
        listRect.offsetMax = Vector2.zero;

        canvasGroup = GetComponent<CanvasGroup>();
        foreach (Transform child in transform)
        {
            if (!child.TryGetComponent(out RoomButton roomButton)) continue;
            roomButton.Init(roomButtons.Count + 1, GetRoomName(), RoomVersion);
            roomButton.SetPlayerCount(0);
            roomButton.JoinStarted += OnJoinStarted;
            roomButtons.Add(roomButton);
        }

        GameObject statusObject = new GameObject("LobbyStatus", typeof(RectTransform),
            typeof(Text), typeof(Outline));
        statusObject.transform.SetParent(transform, false);
        status = statusObject.GetComponent<Text>();
        status.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        status.alignment = TextAnchor.MiddleCenter;
        status.fontStyle = FontStyle.Bold;
        status.color = Color.white;
        status.raycastTarget = false;
        status.resizeTextForBestFit = true;
        status.resizeTextMinSize = 12;
        status.resizeTextMaxSize = 28;
        statusObject.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.95f);

        SetStatus(PhotonNetwork.InLobby ? "SELECT A ROOM" : "CONNECTING…",
            PhotonNetwork.InLobby);
        Layout();
    }

    protected virtual string GetRoomName() => "Normal";
    protected virtual int RoomVersion => 3;

    private void OnRectTransformDimensionsChange()
    {
        if (status != null) Layout();
    }

    private void Update()
    {
        if (lastSafeArea != Screen.safeArea) Layout();
    }

    private void Layout()
    {
        Vector2 size = listRect.rect.size;
        if (size.x <= 0f || size.y <= 0f || roomButtons.Count == 0) return;
        lastSafeArea = Screen.safeArea;
        Vector4 safe = ResponsiveGameUiController.CalculateSafeInsets(size,
            new Vector2(Screen.width, Screen.height), lastSafeArea);
        Rect safeArea = Rect.MinMaxRect(safe.x, safe.w, size.x - safe.y, size.y - safe.z);
        int count = selectedRoom == null ? roomButtons.Count : 1;
        SetRect(status.rectTransform, CalculateControlRect(safeArea, -1, count));
        int slot = 0;
        foreach (RoomButton roomButton in roomButtons)
        {
            if (roomButton.gameObject.activeSelf)
                SetRect((RectTransform)roomButton.transform,
                    CalculateControlRect(safeArea, slot++, count));
        }
    }

    public static Rect CalculateControlRect(Rect safeArea, int slot, int count)
    {
        bool row = safeArea.width >= 610f || safeArea.height < 500f;
        int columns = row ? count : 1;
        int rows = row ? 1 : count;
        float width = Mathf.Min(columns == 1 ? 300f : 210f,
            (safeArea.width - 2f * Margin - (columns - 1) * Gap) / columns);
        float top = safeArea.yMax - Mathf.Min(HeaderClearance, safeArea.height * 0.45f);
        float roomHeight = Mathf.Min(104f,
            (top - safeArea.yMin - Margin - StatusHeight - rows * Gap) / rows);
        float groupHeight = StatusHeight + rows * (roomHeight + Gap);
        float groupTop = (top + safeArea.yMin + Margin + groupHeight) * 0.5f;
        if (slot < 0)
            return new Rect(safeArea.xMin + Margin, groupTop - StatusHeight,
                safeArea.width - 2f * Margin, StatusHeight);

        float groupWidth = columns * width + (columns - 1) * Gap;
        float x = safeArea.center.x - groupWidth * 0.5f + (row ? slot * (width + Gap) : 0f);
        float y = groupTop - StatusHeight - (row ? 1 : slot + 1) * (roomHeight + Gap);
        return new Rect(x, y, width, roomHeight);
    }

    private static void SetRect(RectTransform control, Rect bounds)
    {
        control.anchorMin = control.anchorMax = Vector2.zero;
        control.pivot = Vector2.zero;
        control.anchoredPosition = bounds.position;
        control.sizeDelta = bounds.size;
    }

    private void SetStatus(string message, bool canJoin)
    {
        if (status == null) return;
        status.text = message;
        canvasGroup.interactable = canJoin;
    }

    public override void OnJoinedLobby()
    {
        roomList.Clear();
        foreach (RoomButton roomButton in roomButtons) roomButton.SetPlayerCount(0);
        SetStatus("SELECT A ROOM", true);
    }

    public override void OnRoomListUpdate(List<RoomInfo> changedRooms)
    {
        roomList.Update(changedRooms);
        foreach (RoomButton roomButton in roomButtons)
        {
            if (roomList.TryGetRoomInfo(roomButton.RoomName, out RoomInfo roomInfo))
                roomButton.SetPlayerCount(roomInfo.PlayerCount, roomInfo.IsOpen);
            else
                roomButton.SetPlayerCount(0);
        }
    }

    private void OnJoinStarted() => SetStatus("JOINING ROOM…", false);

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        SetStatus("COULD NOT JOIN. SELECT A ROOM TO RETRY.", true);
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        OnJoinRoomFailed(returnCode, message);
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        selectedRoom = null;
        foreach (RoomButton roomButton in roomButtons)
            roomButton.gameObject.SetActive(true);
        SetStatus("CONNECTION LOST", false);
        if (status != null) Layout();
    }

    public void ShowWaitingRoom(string roomName, int playerCount)
    {
        selectedRoom = roomName;
        foreach (RoomButton roomButton in roomButtons)
        {
            bool selected = roomButton.RoomName == roomName;
            roomButton.gameObject.SetActive(selected);
            if (selected) roomButton.SetPlayerCount(playerCount);
        }
        SetStatus("WAITING FOR PLAYERS", false);
        Layout();
    }
}
