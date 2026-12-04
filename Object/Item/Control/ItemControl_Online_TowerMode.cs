using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class ItemControl_Online_TowerMode : ItemControl_Online
{
    private readonly Dictionary<int, Item> towerPickups = new Dictionary<int, Item>();
    private readonly HashSet<int> requestedPickups = new HashSet<int>();
    private int nextPickupId;

    protected override IItemPathProvider CreateItemPathProvider()
    {
        return new ItemPathProvider_Tower();
    }

    protected override void ConfigureItem(GameObject itemInstance)
    {
        Item item = itemInstance.GetComponent<Item>();
        if (!(item is ItemHeartUp) && !(item is ItemAddDummy)) return;

        // The single item spawner sends every item in the same order.
        int id = ++nextPickupId;
        towerPickups.Add(id, item);
        item.RegisterTowerPickup(this, id);
    }

    internal void RequestPickup(int id, GameObject player)
    {
        if (!PhotonNetwork.InRoom || !player.TryGetComponent(out PhotonView collector) ||
            !collector.IsMine || !requestedPickups.Add(id))
            return;

        photonView.RPC(nameof(CollectTowerPickup), RpcTarget.AllViaServer, id, collector.ViewID);
    }

    [PunRPC]
    private void CollectTowerPickup(int id, int collectorId, PhotonMessageInfo info)
    {
        if (!towerPickups.TryGetValue(id, out Item item) || item == null) return;
        PhotonView collector = PhotonView.Find(collectorId);
        if (collector == null || collector.Owner != info.Sender) return;

        // All clients accept the same first pickup even when two players overlap it.
        towerPickups.Remove(id);
        requestedPickups.Remove(id);
        item.Collect(collector.gameObject);
    }
}
