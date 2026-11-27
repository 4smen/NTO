using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

public class NavMeshManager : MonoBehaviour
{
    public NavMeshSurface surface;
    bool navOld;

    public static NavMeshManager Singletone;

    void OnEnable() => GameEvents.OnNavMeshExpiredCallback += MarkNavOld;

    void OnDestroy() => GameEvents.OnNavMeshExpiredCallback -= MarkNavOld;

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);

        DontDestroyOnLoad(Singletone);
    }

    void LateUpdate() => UpdateNavMesh();

    public void UpdateNavMesh()
    {
        if (!navOld) return;
        navOld = false;
        surface.BuildNavMesh();
    }

    void MarkNavOld() => navOld = true;
}
