using UnityEngine;

public class ObjMove : MonoBehaviour
{
    public float moveSpeed = 2f;
    [SerializeField] private Vector3 moveDirection = Vector3.right;

    public void SetMoveDirection(Vector3 direction)
    {
        moveDirection = direction;
    }

    private void OnTriggerStay(Collider other)
    {
        Rigidbody body = other.attachedRigidbody;
        if (body == null || !body.TryGetComponent(out PlayerMovement movement)) return;
        movement.QueueFloorVelocity(this, moveDirection * moveSpeed);
    }
}
