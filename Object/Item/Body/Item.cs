using UnityEngine;
public abstract class Item : MonoBehaviour {
    private SoundManager soundManager;
    private ItemControl_Online_TowerMode towerPickups;
    private int pickupId;
    private bool collected;

    void Awake(){
        soundManager = SoundManager.Instance;
        if (soundManager == null)
        {
            GameObject soundObject = GameObject.Find("SoundManager");
            if (soundObject != null) soundManager = soundObject.GetComponent<SoundManager>();
        }
        ModernVisualStyle.ApplyItem(gameObject);
    }
    void Start(){
    }

    public abstract void Reflection(GameObject gObj);

    internal void RegisterTowerPickup(ItemControl_Online_TowerMode controller, int id)
    {
        towerPickups = controller;
        pickupId = id;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected || !other.transform.name.StartsWith("Player")) return;
        if (towerPickups != null)
            towerPickups.RequestPickup(pickupId, other.gameObject);
        else
            Collect(other.gameObject);
    }

    internal void Collect(GameObject player)
    {
        if (collected) return;
        collected = true;
        Reflection(player);
        Destroy(gameObject);
        if (soundManager != null) soundManager.PlaySoundEffect("GETITEM");
    }



}
