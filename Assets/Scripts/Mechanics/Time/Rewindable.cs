using System.Collections.Generic;
using UnityEngine;

public struct RewindState
{
    public float time;
    public Vector3 position;
    public Quaternion rotation;
    public bool active;
    public int height;
    public bool elevatorAtTop;
    public object payload;
}

public abstract class Rewindable : MonoBehaviour
{
    public const float RecordInterval = 0.1f;
    public static float HistorySeconds = 20f;

    readonly List<RewindState> history = new List<RewindState>();
    float lastRecord = float.NegativeInfinity;

    public virtual bool CanRewind => true;
    protected virtual bool HasChanged(RewindState last) => true;

    protected abstract RewindState Capture();
    public abstract bool Differs(RewindState past);
    public abstract Pose GetGhostPose(RewindState past);
    public abstract bool Restore(RewindState past);

    public virtual string DebugState() => name;

    void Update()
    {
        if (Time.time - lastRecord < RecordInterval || (history.Count > 0 && !HasChanged(history[history.Count - 1]))) return;
        lastRecord = Time.time;

        RewindState s = Capture();
        s.time = Time.time;
        history.Add(s);

        float cutoff = Time.time - HistorySeconds - 1f;
        int remove = 0;
        while (remove < history.Count - 1 && history[remove + 1].time <= cutoff) remove++;
        if (remove > 0) history.RemoveRange(0, remove);
    }

    public bool TryGetPast(float secondsAgo, out RewindState state)
    {
        float t = Time.time - secondsAgo;
        for (int i = history.Count - 1; i >= 0; i--)
        {
            if (history[i].time <= t) { state = history[i]; return true; }
        }

        if (history.Count > 0) { state = history[0]; return true; }
        state = default;
        return false;
    }

    public void ClearHistory()
    {
        history.Clear();
        lastRecord = float.NegativeInfinity;
    }
}