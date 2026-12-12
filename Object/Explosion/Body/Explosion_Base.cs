using UnityEngine;

public class Explosion_Base : MonoBehaviour
{
    public const float ActiveDurationSeconds = 1f;

    protected ExplosionManager cExplosionManager;
    protected BlockCreateManager cField;
    protected bool bField = false;
    public void ReqActive()
    {
        if (cExplosionManager == null)
            cExplosionManager = GameObject.Find("ExplosionManager").GetComponent<ExplosionManager>();
        ReqActive(cExplosionManager);
    }

    internal void ReqActive(ExplosionManager manager)
    {
        ReqCancel();
        cExplosionManager = manager;
        if (Library_Base.IsPositionOutOfBounds(transform.position))
        {
            DestroySync(gameObject);
            return;
        }

        cField = manager.Field;
        manager.PlayExplosionEffects(gameObject);
        Invoke(nameof(hide), ActiveDurationSeconds);
    }

    public void ReqCancel () {
        CancelInvoke(nameof(hide));
    }

    protected virtual void hide()
    {
        if (!gameObject.activeInHierarchy) return;
        cExplosionManager.EndLiveExplosion(gameObject);
        SetPosition(transform.position - Vector3.up);
        if (cField.IsMatchObjMove(transform.position))
            DestroySync(gameObject);
        else
            cExplosionManager.UpdateGroundExplosion(gameObject);
    }

	protected virtual void DestroySync(GameObject g){
		if (g == null)
		{
			Debug.LogWarning("Instance is null, cannot enqueue.");
			return;
		}
		if(null == cExplosionManager){
            //Debug.Log(g.transform.position);
			cExplosionManager = GameObject.Find("ExplosionManager").GetComponent<ExplosionManager>();
		}
		cExplosionManager.EnqueueObject(g);
	}



	protected bool IsSync(){
		return true;
	}

    public int GetDamage(){
        return 1;
    }

    private void OnTriggerEnter(Collider other)
    {
        if(!gameObject.activeInHierarchy || !IsSync()){
            return;
        }
        switch (other.transform.name)
        {
            case "FixedWall(Clone)":
                //Debug.Log(gameObject.transform.position);
                DestroySync(gameObject);
                break;
            default:
                return;
        }
    }


	public void SetPosition(Vector3 position)
	{
		transform.position = position;
	}

}
