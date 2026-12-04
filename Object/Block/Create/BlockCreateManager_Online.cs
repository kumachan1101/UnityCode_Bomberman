using UnityEngine;
using Photon.Pun;

public class BlockCreateManager_Online : BlockCreateManager {
    public const int OnlineHalfFieldSize = 12;

    void Start()
    {
		CreateFixedBlock();
        // Conveyor layouts are deterministic from stage number and field size, so
        // every client can create the same local trigger tiles without extra RPCs.
        stageDirector = gameObject.GetComponent<StageVariationDirector>();
        if (stageDirector == null) stageDirector = gameObject.AddComponent<StageVariationDirector>();
        stageDirector.Apply(GetStageProfile(), GameManager.xmax, GameManager.zmax);
        foreach (Vector3 spawn in PlayerPositionManager_Online.CalculateStartPositions(
            GameManager.xmax, GameManager.zmax))
            stageDirector.ReserveSpawnExit(spawn, GameManager.xmax, GameManager.zmax);
    }

    protected override void CreateBrokenBlockManager()
    {
        brokenBlockManager = CreateBlockManager<BrokenBlockManager_Online>();
    }

    public override void StartBlockCreation()
    {
        // 全クライアントが同じ順序でブロックRPCと完了RPCを受信する。
        if (!PhotonNetwork.IsMasterClient || !TryBeginBlockCreation())
        {
            return;
        }

        AddBrokenBlock(GetStageProfile().BrokenBlockRandomRange, () =>
            photonView.RPC(nameof(CompleteBlockCreateForAll), RpcTarget.AllViaServer));
    }

    [PunRPC]
    private void CompleteBlockCreateForAll()
    {
        CompleteBlockCreate();
    }

	protected override void SetFieldRange(){
		GameManager.SetFieldRange(OnlineHalfFieldSize, OnlineHalfFieldSize);
	}

    protected override void InsObjMove_RPC(int x, int y, int z, Library_Base.Direction randomDirection){
		if(false == GetComponent<PhotonView>().IsMine){
			return;
		}
        photonView.RPC(nameof(InsObjMove), RpcTarget.All, x, y, z, randomDirection);
    }

    protected override void CreateExplosionManager()
    {
        GameObject gExplosionManager = GameObject.Find("ExplosionManager");
        var manager = gExplosionManager.AddComponent<ExplosionManager_Online>();

        PoolerType type = (GetComponent<TowerSpawnManager>() != null) ? PoolerType.Tower : PoolerType.Local;
        manager.Initialize(type);

        return;
    }

}

public class BrokenBlockManager_Online : BrokenBlockManager
{
    protected override void InsBrokenBlock_RPC(int x, int y, int z){
		photonView.RPC(nameof(InsBrokenBlock), RpcTarget.AllViaServer, x, y, z);
    }
 

}
