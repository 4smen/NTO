using System.Collections.Generic;
using UnityEngine;

public class RewindablePillar : Rewindable
{
    [SerializeField] private List<PillarType> excludedTypes = new List<PillarType>();

    [SerializeField] private float ghostLift = 0.25f;

    Pillar pillar;

    void Awake() => pillar = GetComponent<Pillar>();

    public override bool CanRewind
    {
        get
        {
            if (pillar.HasPassenger) return false;

            var t = pillar.currentType;
            if (t == PillarType.Target) return false;
            return !excludedTypes.Contains(t);
        }
    }

    protected override bool HasChanged(RewindState last) =>
        last.height != pillar.currentHeightCells
        || last.elevatorAtTop != pillar.elevatorAtTop
        || last.active != pillar.isActive
        || !(last.payload is Pillar.ConfigSnapshot c) || !c.SameAs(pillar.CurrentConfig);

    protected override RewindState Capture() => new RewindState
    {
        height = pillar.currentHeightCells,
        elevatorAtTop = pillar.elevatorAtTop,
        active = pillar.isActive,
        payload = pillar.CurrentConfig
    };

    public override bool Differs(RewindState past)
    {
        if (past.height != pillar.currentHeightCells || past.active != pillar.isActive) return true;
        return past.payload is Pillar.ConfigSnapshot c && !c.SameAs(pillar.CurrentConfig);
    }

    public override Pose GetGhostPose(RewindState past)
    {
        Vector3 local = pillar.LocalPosForHeight(past.height);
        Transform parent = transform.parent;
        Vector3 world = parent != null ? parent.TransformPoint(local) : local;

        if (past.height == pillar.currentHeightCells)
        {
            Vector3 dir = pillar.extendDirection.sqrMagnitude > 0.001f ? pillar.extendDirection.normalized : Vector3.up;
            if (parent != null) dir = parent.TransformDirection(dir);
            world += dir * ghostLift;
        }
        return new Pose(world, transform.rotation);
    }

    public override string DebugState() =>
        $"{name}: тип={pillar.currentType}, игрок на колонне={pillar.HasPassenger}, active={pillar.isActive}, высота={pillar.currentHeightCells}";

    public override bool Restore(RewindState past)
    {
        if (pillar.HasPassenger) return false;
        pillar.RestoreFromRewind(past.payload as Pillar.ConfigSnapshot, past.height, past.elevatorAtTop, past.active);
        return true;
    }
}