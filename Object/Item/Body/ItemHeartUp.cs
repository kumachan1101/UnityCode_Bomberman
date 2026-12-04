using UnityEngine;

public class ItemHeartUp : Item
{
    private const int TowerRecovery = 1;

    public override void Reflection(GameObject player)
    {
        GameObject field = GameObject.Find("Field");
        if (field != null && field.TryGetComponent(out TowerSpawnManager towers))
        {
            int playerNo = Library_Base.ExtractNumberFromString(player.name);
            towers.TryRestorePower(playerNo, TowerRecovery);
            return;
        }

        player.GetComponent<PowerGageIF>()?.HeartUp(5);
    }
}
