using System.Collections.Generic;
using UnityEngine;

public class ObjectPooler_Base : MonoBehaviour
{
    [System.Serializable]
    public class Pool
    {
        public string tag;
        public GameObject prefab;
        public int size;
    }

    private static readonly Vector3 DormantPosition = new Vector3(0f, -100f, 0f);

    [SerializeField] public List<Pool> pools = new List<Pool>();
    protected Dictionary<string, GameObject> prefabByTag;
    protected Dictionary<string, Queue<GameObject>> objectPoolByTag;
    private readonly Dictionary<GameObject, string> leasedObjects = new Dictionary<GameObject, string>();

    protected GameObject CreateObject(GameObject prefab)
    {
        GameObject instance = Instantiate(prefab, DormantPosition, Quaternion.identity, transform);
        AddExplostionComponent(instance);
        return instance;
    }

    protected virtual void AddExplostionComponent(GameObject instance) { }

    public Dictionary<string, Queue<GameObject>> GetObjectPoolByTag()
    {
        return objectPoolByTag;
    }

    public void SetObjectActive_RPC(GameObject obj, bool isActive)
    {
        obj.SetActive(isActive);
    }

    public void InitializePool()
    {
        objectPoolByTag = new Dictionary<string, Queue<GameObject>>();
        prefabByTag = new Dictionary<string, GameObject>();

        foreach (Pool pool in pools)
        {
            prefabByTag.Add(pool.tag, pool.prefab);
            var available = new Queue<GameObject>();
            objectPoolByTag.Add(pool.tag, available);
            for (int i = 0; i < pool.size && pool.prefab != null; i++)
            {
                GameObject instance = CreateObject(pool.prefab);
                SetObjectActive_RPC(instance, false);
                available.Enqueue(instance);
            }
        }
    }

    public GameObject GetObjectByTagAndPosition(string tag, Vector3 position)
    {
        if (tag != null && objectPoolByTag.TryGetValue(tag, out Queue<GameObject> available))
        {
            foreach (GameObject obj in available)
            {
                if (obj != null && obj.transform.position == position)
                    return obj;
            }
        }

        Debug.LogWarning($"No GameObject found with tag: {tag} at position: {position}");
        return null;
    }

    public void EnqueueObject(string tag, GameObject obj)
    {
        if (obj == null || !leasedObjects.TryGetValue(obj, out string leasedTag) || leasedTag != tag)
            return;

        leasedObjects.Remove(obj);
        if (obj.TryGetComponent(out Explosion_Base explosion))
            explosion.ReqCancel();
        SetObjectActive_RPC(obj, false);
        obj.transform.position = DormantPosition;
        objectPoolByTag[leasedTag].Enqueue(obj);
    }

    public GameObject DequeueObject(string tag)
    {
        if (tag == null || !prefabByTag.TryGetValue(tag, out GameObject prefab) || prefab == null)
        {
            Debug.LogWarning($"No explosion prefab registered for tag: {tag}");
            return null;
        }

        Queue<GameObject> available = objectPoolByTag[tag];
        GameObject instance = null;
        while (instance == null && available.Count > 0)
            instance = available.Dequeue();

        // The configured size is the warm-up capacity. Allocate for a peak and
        // keep the instance for reuse rather than interrupting an existing flame.
        if (instance == null) instance = CreateObject(prefab);
        leasedObjects.Add(instance, tag);
        SetObjectActive_RPC(instance, true);
        return instance;
    }
}
