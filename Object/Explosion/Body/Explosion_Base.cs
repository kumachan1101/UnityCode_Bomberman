using UnityEngine;

public class Explosion_Base : MonoBehaviour
{
    protected ExplosionManager cExplosionManager;
    protected BlockCreateManager cField;
    protected bool bField = false;
    private SoundManager soundManager;

    void update(){
        if (Library_Base.IsPositionOutOfBounds(transform.position)){
            DestroySync(this.gameObject);
        }

    }

    private bool Setup(){
		GameObject soundObject = GameObject.Find("SoundManager");
        soundManager = soundObject == null ? null : soundObject.GetComponent<SoundManager>();
		cExplosionManager = GameObject.Find("ExplosionManager").GetComponent<ExplosionManager>();
        cField = GameObject.Find("Field").GetComponent<BlockCreateManager>();
        if (soundManager != null) soundManager.PlaySoundEffect("EXPLOISON");
        ModernVisualStyle.ApplyExplosion(gameObject);
        ExplosionImpactFeedback feedback = GetComponent<ExplosionImpactFeedback>();
        if (feedback == null) feedback = gameObject.AddComponent<ExplosionImpactFeedback>();
        feedback.Play(transform.position);
        if (Library_Base.IsPositionOutOfBounds(transform.position)){
            DestroySync(this.gameObject);
            return false;
        }
        return true;
    }

	public void ReqActive(){
        ReqCancel();
        if(false == Setup()){
            return;
        }
		Invoke(nameof(hide), 1f);
	}

    public void ReqCancel () {
        CancelInvoke(nameof(hide));
    }

    protected virtual void hide()
    {
        if (!gameObject.activeInHierarchy) return;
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

    // Update is called once per frame
    void Update()
    {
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
