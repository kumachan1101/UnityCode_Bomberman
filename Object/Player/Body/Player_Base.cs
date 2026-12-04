using UnityEngine;
using Photon.Pun;
using UnityEngine.Events;
public class Player_Base : MonoBehaviourPunCallbacks
{
    // プレイヤーの生成・削除イベント
    public static UnityEvent<Player_Base> onPlayerAdded = new UnityEvent<Player_Base>();
    public static UnityEvent<Player_Base> onPlayerRemoved = new UnityEvent<Player_Base>();

    public bool IsLocallyControlled
    {
        get
        {
            if (!isActiveAndEnabled) return false;
            if (this is Player) return true;
            if (this is Player_Online &&
                (!TryGetComponent(out PhotonView view) || !view.IsMine))
                return false;
            if (TryGetComponent(out PlayerAction_CpuMode cpu))
                return cpu.IsManuallyControlled;
            return this is Player_Online && !(this is Player_Online_Dummy);
        }
    }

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
        // The zoomed follow camera already keeps the local character centered.
        // An extra arrow now obscures bombs and items, so keep it disabled.
        if (visual != null) visual.SetLocalFocus(false);
        onPlayerAdded.Invoke(this);  // 自分が追加されたことを通知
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
