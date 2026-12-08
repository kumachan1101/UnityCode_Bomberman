using UnityEngine;

public class PlayerAnimation : MonoBehaviour
{
    private static readonly int MoveParameter = Animator.StringToHash("Move");
    private Animator animator;
    private bool? walking;

    public void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void OnDisable()
    {
        walking = null;
    }

    public void SetWalking(bool isWalking)
    {
        if (animator == null || walking == isWalking) return;
        walking = isWalking;
        animator.SetBool(MoveParameter, isWalking);
    }
}
