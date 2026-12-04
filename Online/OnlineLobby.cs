using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using System.Collections;

public class OnlineLobby : MonoBehaviourPunCallbacks
{
    private Coroutine connectRoutine;
    private bool connectionWanted;

    protected virtual void Start()
    {
        connectionWanted = true;
        StartConnectRoutine();
    }

    public override void OnConnectedToMaster()
    {
        if (connectionWanted && !PhotonNetwork.InLobby)
            ReqJoinLobby();
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        // タイトルへ戻った直後は前の切断処理が残る場合がある。
        // このシーンがまだ有効なら、切断完了後に接続をやり直す。
        if (connectionWanted && isActiveAndEnabled && IsRetryable(cause))
            StartConnectRoutine(1f);
    }

    public override void OnDisable()
    {
        connectionWanted = false;
        if (connectRoutine != null)
        {
            StopCoroutine(connectRoutine);
            connectRoutine = null;
        }
        base.OnDisable();
    }

    private static bool IsRetryable(DisconnectCause cause)
    {
        return cause == DisconnectCause.DisconnectByClientLogic ||
            cause == DisconnectCause.ExceptionOnConnect ||
            cause == DisconnectCause.DnsExceptionOnConnect ||
            cause == DisconnectCause.Exception ||
            cause == DisconnectCause.SendException ||
            cause == DisconnectCause.ReceiveException ||
            cause == DisconnectCause.ServerTimeout ||
            cause == DisconnectCause.ClientTimeout;
    }

    private void StartConnectRoutine(float delay = 0f)
    {
        if (!isActiveAndEnabled || connectRoutine != null) return;
        connectRoutine = StartCoroutine(ConnectWhenPreviousSessionIsClosed(delay));
    }

    private IEnumerator ConnectWhenPreviousSessionIsClosed(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);
        else
            yield return null;
        while (connectionWanted &&
               PhotonNetwork.NetworkClientState == ClientState.Disconnecting)
            yield return null;

        connectRoutine = null;
        if (!connectionWanted || !isActiveAndEnabled) yield break;

        if (PhotonNetwork.IsConnectedAndReady)
        {
            if (!PhotonNetwork.InLobby) ReqJoinLobby();
            yield break;
        }

        if (!PhotonNetwork.IsConnected && !PhotonNetwork.ConnectUsingSettings())
            Debug.LogError("Photon connection could not be started.");
    }

    public virtual void ReqJoinLobby(){}

    protected void BaseJoinLobby(TypedLobby lobby)
    {
        PhotonNetwork.JoinLobby(lobby);
    }

    public void DestroyAllPhotonViews()
    {
        foreach (PhotonView view in FindObjectsOfType<PhotonView>())
        {
            if (view.IsMine)
            {
                PhotonNetwork.Destroy(view.gameObject);
            }
        }
    }
}
