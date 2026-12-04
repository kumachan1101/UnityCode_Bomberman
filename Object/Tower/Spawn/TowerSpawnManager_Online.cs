using Photon.Pun;
public class TowerSpawnManager_Online : TowerSpawnManager
{
    protected override void Start()
    {
        // Matchmaking initializes the same set of towers once on each client.
    }

    public override bool TrySpendRevivalPower(int playerNo, int powerCost)
    {
        if (!CanSpendRevivalPower(playerNo, powerCost)) return false;
        photonView.RPC(nameof(SpendRevivalPowerForAll), RpcTarget.All,
            playerNo, powerCost);
        return true;
    }

    [PunRPC]
    private void SpendRevivalPowerForAll(int playerNo, int powerCost)
    {
        base.TrySpendRevivalPower(playerNo, powerCost);
    }
    
    

}
