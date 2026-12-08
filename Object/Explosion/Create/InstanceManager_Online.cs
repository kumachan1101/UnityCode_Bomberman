using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class InstanceManager_Online : InstanceManager_Base
{
    private readonly List<Vector3> blastCells = new List<Vector3>();
    private PhotonView bombView;

    private void Awake()
    {
        bombView = GetComponent<PhotonView>();
    }

    public override void InstantiateInstancePool(Vector3 position)
    {
        if (!CanSendExplosion()) return;
        blastCells.Add(position);
        InstantiateInstancePool_Base(position);
    }

    public override void DestroyInstancePool(GameObject instance)
    {
        if (!CanSendExplosion()) return;
        instanceQueue.Enqueue(instance);
        DestroyInstancePool_Base();
    }

    public override void DestroyInstance(GameObject instance)
    {
        if (instance == null) return;
        if (CanSendExplosion())
        {
            // The reliable RPC must be sent before the bomb's network view is removed.
            if (blastCells.Count > 0)
                bombView.RPC(nameof(Bom_Online.InstantiateExplosionBatch_RPC),
                    RpcTarget.Others, blastCells.ToArray());
            blastCells.Clear();
            PhotonNetwork.Destroy(instance);
        }
        else if (bombView == null || !PhotonNetwork.InRoom)
        {
            Destroy(instance);
        }
    }

    private bool CanSendExplosion()
    {
        return bombView != null && bombView.IsMine &&
               PhotonNetwork.IsConnectedAndReady && PhotonNetwork.InRoom;
    }
}
