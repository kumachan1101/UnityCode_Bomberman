using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ButtonClickScript_Online : ButtonClickScript, IOnEventCallback
{
    public const byte ReturnTitleEventCode = 199;
    private const string ReturnTitleProperty = "returnToTitle";
    private bool loadRequested;
    private bool commitSent;

    private void OnEnable()
    {
        PhotonNetwork.AddCallbackTarget(this);
    }

    private void OnDisable()
    {
        PhotonNetwork.RemoveCallbackTarget(this);
    }

    public void OnEvent(EventData photonEvent)
    {
        if (photonEvent.Code == ReturnTitleEventCode && PhotonNetwork.IsMasterClient)
            BroadcastReturnToTitle();
    }

    private void Update()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (!loadRequested && PhotonNetwork.InRoom && room != null &&
            room.CustomProperties.TryGetValue(ReturnTitleProperty, out object value) &&
            value is bool returning && returning)
            BeginGracefulReturn();
    }

    override public void LoadGameScene()
    {
        PrepareGameManagerForTitle();
        if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom ||
            FindObjectOfType<RoomListUI>() != null)
        {
            BeginGracefulReturn();
            return;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            BroadcastReturnToTitle();
            return;
        }

        if (PhotonNetwork.MasterClient == null)
        {
            BeginGracefulReturn();
            return;
        }

        RaiseEventOptions options = new RaiseEventOptions
        {
            TargetActors = new[] { PhotonNetwork.MasterClient.ActorNumber }
        };
        if (!PhotonNetwork.RaiseEvent(
            ReturnTitleEventCode, null, options, SendOptions.SendReliable))
        {
            BeginGracefulReturn();
            return;
        }

        PhotonNetwork.SendAllOutgoingCommands();
        StartCoroutine(ReturnToTitleIfRoomDoesNotRespond());
    }

    private void BroadcastReturnToTitle()
    {
        if (commitSent) return;
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.IsConnected || !PhotonNetwork.InRoom)
        {
            Debug.LogError("Cannot load title: master client is not connected to a room.");
            BeginGracefulReturn();
            return;
        }

        commitSent = true;
        PrepareGameManagerForTitle();
        var properties = new ExitGames.Client.Photon.Hashtable
        {
            [ReturnTitleProperty] = true
        };
        if (!PhotonNetwork.CurrentRoom.SetCustomProperties(properties))
        {
            BeginGracefulReturn();
            return;
        }
        // The property becomes visible to each client when the server confirms
        // the update. Stay in the room until then so the master cannot leave first.
        PhotonNetwork.SendAllOutgoingCommands();
        StartCoroutine(ReturnToTitleIfRoomDoesNotRespond());
    }

    private IEnumerator ReturnToTitleIfRoomDoesNotRespond()
    {
        yield return new WaitForSecondsRealtime(3f);
        BeginGracefulReturn();
    }

    private void BeginGracefulReturn()
    {
        if (loadRequested) return;
        loadRequested = true;
        PrepareGameManagerForTitle();
        // PUN's scene-loaded callback writes the current scene to the room when
        // automatic synchronization is enabled.  Loading the local title while
        // LeaveRoom is completing otherwise attempts SetProperties in Leaving.
        // RoomButton enables synchronization again before the next room join.
        PhotonNetwork.AutomaticallySyncScene = false;
        StartCoroutine(LeaveRoomThenLoadTitle());
    }

    private IEnumerator LeaveRoomThenLoadTitle()
    {
        if (PhotonNetwork.CurrentRoom != null)
        {
            bool leaveStarted = PhotonNetwork.InRoom && PhotonNetwork.LeaveRoom(false);
            float timeoutAt = Time.realtimeSinceStartup + 5f;
            // PUN switches from Joined to Leaving as soon as it queues the
            // request, but still owns CurrentRoom until the server processes it.
            while (leaveStarted && PhotonNetwork.CurrentRoom != null &&
                   Time.realtimeSinceStartup < timeoutAt)
                yield return null;

            if (PhotonNetwork.CurrentRoom != null)
                PhotonNetwork.Disconnect();
        }

        SceneManager.LoadScene("GameTitle");
    }

    private static void PrepareGameManagerForTitle()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.PrepareReturnToTitle();
    }
}
