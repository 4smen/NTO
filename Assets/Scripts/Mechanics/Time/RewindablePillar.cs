using UnityEngine;

public class RewindablePillar : Rewindable
{
    Pillar pillar;

    void Awake() => pillar = GetComponent<Pillar>();

    public override bool CanRewind
    {
        get
        {
            var t = pillar.currentType;
            return t == Base.PillarType.Controller
                || t == Base.PillarType.Elevator;
        }
    }

    protected override bool HasChanged(RewindState last) => last.height != pillar.currentHeightCells || last.elevatorAtTop != pillar.elevatorAtTop;

    protected override RewindState Capture() => new RewindState
    {
        height = pillar.currentHeightCells,
        elevatorAtTop = pillar.elevatorAtTop
    };

    public override bool Differs(RewindState past) => past.height != pillar.currentHeightCells;

    public override Pose GetGhostPose(RewindState past)
    {
        Vector3 local = pillar.LocalPosForHeight(past.height);
        Transform parent = transform.parent;
        Vector3 world = parent != null ? parent.TransformPoint(local) : local;
        return new Pose(world, transform.rotation);
    }

    public override bool Restore(RewindState past)
    {
        pillar.RestoreFromRewind(past.height, past.elevatorAtTop);
        pillar.UpdateTypeAnimations(pillar.currentType);
        return true;
    }
}