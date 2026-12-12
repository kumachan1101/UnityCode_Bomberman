using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;

public enum PoolerType
{
    Local,
    Tower
}

public static class ObjectPoolerFactory
{
    public static ObjectPooler_Base Create(GameObject obj, PoolerType type)
    {
        switch (type)
        {
            case PoolerType.Local:
                return obj.AddComponent<ObjectPooler_Local>();
            case PoolerType.Tower:
                return obj.AddComponent<ObjectPooler_Tower>();
            default:
                throw new System.ArgumentException("Invalid PoolerType");
        }
    }
}

public class ExplosionManager : MonoBehaviourPunCallbacks
{
    private readonly Dictionary<Vector3, GameObject> liveExplosions =
        new Dictionary<Vector3, GameObject>();
    private readonly Dictionary<Vector3, GameObject> groundExplosions =
        new Dictionary<Vector3, GameObject>();
    private ExplosionPoolManager explosionPoolManager;
    private ExplosionEffects effects;
    private SoundManager soundManager;
    private BlockCreateManager field;

    internal BlockCreateManager Field
    {
        get
        {
            if (field == null)
                field = GameObject.Find("Field").GetComponent<BlockCreateManager>();
            return field;
        }
    }

    internal void PlayExplosionEffects(GameObject explosion)
    {
        Vector3 position = explosion.transform.position;
        if (liveExplosions.TryGetValue(position, out GameObject previous) && previous != explosion)
            EnqueueObject(previous);
        liveExplosions[position] = explosion;

        if (soundManager == null)
        {
            GameObject soundObject = GameObject.Find("SoundManager");
            if (soundObject != null) soundManager = soundObject.GetComponent<SoundManager>();
        }
        if (soundManager != null) soundManager.PlaySoundEffect("EXPLOISON");

        ModernExplosionBody visual = ModernVisualStyle.ApplyExplosion(explosion);
        effects.Play(position, visual.TeamColor);
    }

    internal void EndLiveExplosion(GameObject explosion)
    {
        Vector3 position = explosion.transform.position;
        if (liveExplosions.TryGetValue(position, out GameObject active) && active == explosion)
            liveExplosions.Remove(position);
    }

    public void Initialize(PoolerType type)
    {
        ObjectPooler_Base pooler = ObjectPoolerFactory.Create(gameObject, type);
        explosionPoolManager = new ExplosionPoolManager(pooler);
        effects = new ExplosionEffects(transform);
    }

    public virtual void Rainbow_RPC(string materialType) { }
    public virtual void UpdateGroundExplosion(GameObject explosion) { }

    public void UpdateGroundExplosion(string name, Vector3 position)
    {
        string tag = GetExplosionType(name);
        if (tag == null) return;
        if (groundExplosions.TryGetValue(position, out GameObject current) &&
            current != null && current.activeSelf && GetExplosionType(current.name) == tag)
            return;

        GameObject replacement = DequeueObject(tag);
        if (replacement == null) return;

        replacement.transform.position = position;
        KeepGroundExplosion(replacement);
    }

    protected void KeepGroundExplosion(GameObject explosion)
    {
        Vector3 position = explosion.transform.position;
        if (groundExplosions.TryGetValue(position, out GameObject current) && current != null &&
            current != explosion)
        {
            if (current.activeSelf && GetExplosionType(current.name) == GetExplosionType(explosion.name))
            {
                EnqueueObject(explosion);
                return;
            }

            EnqueueObject(current);
        }

        ModernVisualStyle.ApplyGroundInlay(explosion);
        groundExplosions[position] = explosion;
    }

    public void Rainbow(string name)
    {
        foreach (Vector3 position in GetRecolorPositions(name))
            UpdateGroundExplosion(name, position);
    }

    protected Vector3[] GetRecolorPositions(string name)
    {
        string tag = GetExplosionType(name);
        return groundExplosions.Where(pair => pair.Value != null && pair.Value.activeSelf &&
                GetExplosionType(pair.Value.name) != tag)
            .Select(pair => pair.Key).ToArray();
    }

    public GameObject DequeueObject(string tag)
    {
        return explosionPoolManager.DequeueObject(tag);
    }

    public void EnqueueObject(GameObject obj)
    {
        if (obj == null) return;
        EndLiveExplosion(obj);
        Vector3 position = obj.transform.position;
        if (groundExplosions.TryGetValue(position, out GameObject ground) && ground == obj)
            groundExplosions.Remove(position);

        explosionPoolManager.EnqueueObject(obj);
    }

    public string GetExplosionType(string input)
    {
        return explosionPoolManager.GetExplosionType(input);
    }

    public IEnumerable<GameObject> GetExplosionList()
    {
        return groundExplosions.Values;
    }
}

public class ExplosionManager_CpuMode : ExplosionManager
{
    public override void Rainbow_RPC(string materialType)
    {
        Rainbow(materialType);
    }

    public override void UpdateGroundExplosion(GameObject explosion)
    {
        KeepGroundExplosion(explosion);
    }
}

public class ExplosionManager_Online : ExplosionManager
{
    public override void Rainbow_RPC(string materialType)
    {
        if (PhotonNetwork.IsMasterClient)
            NotifyExplosionData(materialType);
    }

    public void NotifyExplosionData(string name)
    {
        photonView.RPC(nameof(UpdateExplosionObjects), RpcTarget.All, name, GetRecolorPositions(name));
    }

    [PunRPC]
    public void UpdateExplosionObjects(string name, Vector3[] positions)
    {
        foreach (Vector3 position in positions)
            UpdateGroundExplosion(name, position);
    }

    public override void UpdateGroundExplosion(GameObject explosion)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            EnqueueObject(explosion);
            return;
        }

        Vector3 position = explosion.transform.position;
        string name = explosion.name;
        KeepGroundExplosion(explosion);
        photonView.RPC(nameof(UpdateGroundExplosion_RPC), RpcTarget.Others, name, position);
    }

    [PunRPC]
    public void UpdateGroundExplosion_RPC(string materialName, Vector3 position)
    {
        UpdateGroundExplosion(materialName, position);
    }
}

public class ExplosionPoolManager
{
    private readonly ObjectPooler_Base objectPooler;

    public ExplosionPoolManager(ObjectPooler_Base pooler)
    {
        objectPooler = pooler;
        SetupPools();
    }

    public void SetupPools()
    {
        objectPooler.pools.Clear();
        AddPool(ExplosionTypes.Explosion1, 1000);
        AddPool(ExplosionTypes.Explosion2, 1000);
        AddPool(ExplosionTypes.Explosion3, 1000);
        AddPool(ExplosionTypes.Explosion4, 1000);
        objectPooler.InitializePool();
    }

    public void AddPool(string tag, int size)
    {
        GameObject prefab = Resources.Load<GameObject>(tag);
        objectPooler.pools.Add(new ObjectPooler_Base.Pool { tag = tag, prefab = prefab, size = size });
    }

    public GameObject DequeueObject(string tag)
    {
        return objectPooler.DequeueObject(GetExplosionType(tag));
    }

    public void EnqueueObject(GameObject obj)
    {
        objectPooler.EnqueueObject(GetExplosionType(obj.name), obj);
    }

    public string GetExplosionType(string input)
    {
        if (input == null) return null;
        if (input.Contains(ExplosionTypes.Explosion1)) return ExplosionTypes.Explosion1;
        if (input.Contains(ExplosionTypes.Explosion2)) return ExplosionTypes.Explosion2;
        if (input.Contains(ExplosionTypes.Explosion3)) return ExplosionTypes.Explosion3;
        if (input.Contains(ExplosionTypes.Explosion4)) return ExplosionTypes.Explosion4;
        return null;
    }
}
