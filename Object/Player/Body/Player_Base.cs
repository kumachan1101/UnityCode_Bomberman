using UnityEngine;
using Photon.Pun;
using UnityEngine.Events;
public class Player_Base : MonoBehaviourPunCallbacks
{
    // プレイヤーの生成・削除イベント
    public static UnityEvent<Player_Base> onPlayerAdded = new UnityEvent<Player_Base>();
    public static UnityEvent<Player_Base> onPlayerRemoved = new UnityEvent<Player_Base>();

    void Awake(){
        if (GetComponent<PlayerInvincibility>() == null)
            gameObject.AddComponent<PlayerInvincibility>();
        if (GetComponent<PlayerItemMagnet>() == null)
            gameObject.AddComponent<PlayerItemMagnet>();
        ModernVisualStyle.ApplyPlayer(gameObject);
   }    
    void Start ()
    {
        ModernCharacterVisual visual = GetComponent<ModernCharacterVisual>();
        if (visual != null) visual.SetLocalFocus(IsLocallyControlledPlayer());
        onPlayerAdded.Invoke(this);  // 自分が追加されたことを通知
	}

    private bool IsLocallyControlledPlayer()
    {
        if (this is Player) return true;
        if (!(this is Player_Online) || this is Player_Online_Dummy) return false;
        PhotonView view = GetComponent<PhotonView>();
        return view != null && view.IsMine;
    }
    public virtual void AddPlayerComponent(){}

	public virtual void DestroySync(){
		Destroy(this.gameObject);
	}

    void OnDestroy()
    {
        onPlayerRemoved.Invoke(this);  // 自分が削除されたことを通知
    }
}
