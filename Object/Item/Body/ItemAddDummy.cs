using UnityEngine;
using Photon.Pun;

public class ItemAddDummy : Item{
    public override void Reflection(GameObject gObj){
        //objnameと同じ種類のリソースを生成する
        //tagとコンポーネントはCPUMODEに変更
        //座標はアイテム取得者と同じ座標を設定する
        PlayerSpawnManager cField = GameObject.Find("Field").GetComponent<PlayerSpawnManager>();
        if (cField is PlayerSpawnManager_Online_Tower &&
            (!gObj.TryGetComponent(out PhotonView view) || !view.IsMine))
            return;
        int playercnt = Library_Base.ExtractNumberFromString(gObj.name);
        cField.SpawnDummyPlayer(playercnt, gObj.transform.position);
    }
}
