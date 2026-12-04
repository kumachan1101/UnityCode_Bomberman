using UnityEngine;
using Photon.Pun;
public class TowerSpawnManager : MonoBehaviourPunCallbacks
{
    //private int playercnt = 4;
    // GameManager.xmax と GameManager.zmax を使用して初期化
    protected Vector3[] v3TowerPos;
    public GameObject towerPrefab; // タワーのPrefab（Inspectorで設定）
    private bool initialized;
    //protected MaterialManager materialManager;

    protected virtual void Start()
    {
        init(4);
    }

    public void init(int playercnt){
        if (initialized) return;
        initialized = true;
        SetPositions();
        for (int i = 0; i < playercnt; i++)
        {
            SpawnTowerObjects(i);
        }
        CreateButtonCanvas();
    }

    public void SetPositions()
    {
        int xmax = GameManager.xmax;
        int zmax = GameManager.zmax;

        v3TowerPos = new Vector3[]
        {
            new Vector3(2, 0.5f, 2),
            new Vector3(xmax - 3, 0.5f, zmax - 3),
            new Vector3(2, 0.5f, zmax - 3),
            new Vector3(xmax - 3, 0.5f, 2)
        };
    }

    public virtual int GetPower(){
        return 3;
    }

    public virtual void SpawnTowerObjects(int index)
    {
        if (!IsValidTowerIndex(index))
        {
            Debug.LogError("Invalid index for tower position: " + index);
            return;
        }
        SetpUpSpawnTowerObjects(index);
    }
    [PunRPC]
    public void SetpUpSpawnTowerObjects(int index){
        GameObject newTower = CreateTower(index);
        GameObject gCanvas = CreateCanvas(index);
        SetupTowerCanvasIntegration(newTower, gCanvas, index);
        ConfigureTowerMaterial(newTower);
    }

    protected bool IsValidTowerIndex(int index)
    {
        return index >= 0 && index < v3TowerPos.Length;
    }

    public virtual GameObject CreateTower_RPC(int index){
        return CreateTower(index);
    }

    [PunRPC]
    protected virtual GameObject CreateTower(int index)
    {
        GameObject newTower = Instantiate(towerPrefab, v3TowerPos[index], Quaternion.identity);
        newTower.name = "Tower" + (index + 1);
        return newTower;
    }

    private GameObject CreateCanvas(int index)
    {
        GameObject playerPrefab = Resources.Load<GameObject>("CanvasPowerGageTower");
        GameObject gCanvas = Instantiate(playerPrefab);
        gCanvas.name = "CanvasPowerGageTower" + (index + 1);
        gCanvas.transform.position = new Vector3(0, 0, 0);

        PowerGage_Slider powerGage = gCanvas.GetComponent<PowerGage_Slider>();
        powerGage.SetPlayerCnt(index + 1);
        powerGage.SetPlayerNo(index + 1);

        return gCanvas;
    }
    public void CreateButtonCanvas()
    {
        GameObject playerPrefab = Resources.Load<GameObject>("CanvasButtonTower");
        GameObject gCanvas = Instantiate(playerPrefab);
        gCanvas.transform.position = new Vector3(0, 0, 0);
    }

    public virtual bool CanSpendRevivalPower(int playerNo, int powerCost)
    {
        PowerGageIF power = FindTowerPower(playerNo);
        return power != null && power.CanSpendPower(powerCost);
    }

    public virtual float GetCurrentRevivalPower(int playerNo)
    {
        PowerGageIF power = FindTowerPower(playerNo);
        return power != null && power.IsPowerGageReady() ? power.GetCurrentPower() : -1f;
    }

    public virtual bool TrySpendRevivalPower(int playerNo, int powerCost)
    {
        PowerGageIF power = FindTowerPower(playerNo);
        return power != null && power.TrySpendPower(powerCost);
    }

    public bool TryRestorePower(int playerNo, int amount)
    {
        PowerGageIF power = FindTowerPower(playerNo);
        if (amount <= 0 || power == null || !power.TryGetPower(out float current, out float maximum) ||
            current <= 0f || current >= maximum)
            return false;

        power.HeartUp(amount);
        return true;
    }

    private static PowerGageIF FindTowerPower(int playerNo)
    {
        if (playerNo <= 0) return null;
        GameObject tower = GameObject.Find("Tower" + playerNo);
        return tower != null ? tower.GetComponent<PowerGageIF>() : null;
    }


    protected virtual void SetupTowerCanvasIntegration(GameObject tower, GameObject canvas, int index)
    {
        PowerGageIF cPowerGageIF = tower.AddComponent<PowerGageIF_Tower>();
        cPowerGageIF.SetCanvasInsID(canvas.GetInstanceID());
    }

    protected void ConfigureTowerMaterial(GameObject tower)
    {
        string materialType = MaterialResolver.GetBomMaterialByPlayerName(tower.name);
        Tower cTower = tower.GetComponent<Tower>();
        cTower.SetMaterialType(materialType);
    }

}
