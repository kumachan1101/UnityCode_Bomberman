using UnityEngine;

public class DropBomBtn : LongPressButton {

    private Player_Base localPlayer;
    public override void PushButton()
    {
        if (localPlayer == null || !localPlayer.IsLocallyControlled)
        {
            localPlayer = null;
            foreach (Player_Base player in FindObjectsOfType<Player_Base>())
            {
                if (!player.IsLocallyControlled) continue;
                localPlayer = player;
                break;
            }
        }
        if (localPlayer != null) localPlayer.GetComponent<PlayerAction>()?.DropBom();
    }
}
