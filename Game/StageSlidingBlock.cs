using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class StageSlidingBlock : MonoBehaviour
{
    private const float Speed = 1.85f;
    private const float EndPause = 0.65f;
    private const float CellProbeRadius = 0.24f;
    private static readonly Vector3 HalfExtents = new Vector3(0.42f, 0.42f, 0.42f);

    private readonly Collider[] obstacles = new Collider[24];
    private Rigidbody body;
    private BoxCollider box;
    private Vector3 start;
    private Vector3 end;
    private Vector3 destination;
    private float pauseRemaining;

    public void Configure(Vector3 startPoint, Vector3 endPoint)
    {
        start = startPoint;
        end = destination = endPoint;
        transform.position = start;
        box = GetComponent<BoxCollider>();
        box.size = HalfExtents * 2f;
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.position = start;
        enabled = false;
    }

    public bool BlocksCell(Vector3 cell)
    {
        Vector3 offset = body.position - cell;
        return Mathf.Abs(offset.x) <= HalfExtents.x + CellProbeRadius &&
            Mathf.Abs(offset.z) <= HalfExtents.z + CellProbeRadius;
    }

    private void FixedUpdate()
    {
        if (pauseRemaining > 0f)
        {
            pauseRemaining -= Time.fixedDeltaTime;
            return;
        }

        Vector3 next = Vector3.MoveTowards(body.position, destination,
            Speed * Time.fixedDeltaTime);
        if (HasObstacle(next)) return;

        body.MovePosition(next);
        if (next == destination)
        {
            destination = destination == end ? start : end;
            pauseRemaining = EndPause;
        }
    }

    private bool HasObstacle(Vector3 next)
    {
        // Stay clear of characters and bombs, including bombs whose collider
        // still acts as a trigger immediately after placement.
        int count = Physics.OverlapBoxNonAlloc(next, HalfExtents + Vector3.one * 0.025f,
            obstacles, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider obstacle = obstacles[i];
            if (obstacle == box) continue;
            if (obstacle.GetComponentInParent<Player_Base>() != null ||
                Bom_Base_CollisionManager.IsBlockingObject(obstacle.gameObject))
                return true;
        }
        return count == obstacles.Length;
    }
}
