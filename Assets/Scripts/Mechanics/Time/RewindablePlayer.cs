using UnityEngine;
using UnityEngine.AI;

public class RewindablePlayer : Rewindable
{
    [SerializeField] private float minDistance = 0.3f;
    [SerializeField] private float snapRadius = 1.5f;

    private NavMeshAgent agent;

    void Awake() => agent = GetComponent<NavMeshAgent>();

    protected override RewindState Capture() => new RewindState
    {
        position = transform.position,
        rotation = transform.rotation
    };

    public override bool Differs(RewindState past) =>
        Vector3.Distance(past.position, transform.position) > minDistance;

    public override Pose GetGhostPose(RewindState past) => new Pose(past.position, past.rotation);

    public override bool Restore(RewindState past)
    {
        if (!NavMesh.SamplePosition(past.position, out NavMeshHit hit, snapRadius, NavMesh.AllAreas))
            return false;

        agent.ResetPath();
        agent.velocity = Vector3.zero;
        VFXManager.PlayRewind(agent.transform.position, hit.position);
        agent.Warp(hit.position);
        transform.rotation = past.rotation;
        return true;
    }
}