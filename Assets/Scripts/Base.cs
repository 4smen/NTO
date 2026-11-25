using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.InputSystem;

public class Base : MonoBehaviour
{
    public List<PillarSO> pillars = new List<PillarSO>();

    public NavMeshSurface surface;
    bool navOld;

    public enum PillarType { None, Target, Elevator, Controller, Button, LaserReceiver, LaserSender }
    //None - Плитка без особенностей
    //Target - Целевая плитка
    //Elevator - Плитка-лифт
    //Controller - Управляемая плитка
    //Button - Плитка-кнопка
    //LaserSender - Плитка-лазер
    //LaserReceiver - Плитка, принимающая лазер

    public static Base Singletone;

    void OnEnable() => Pillar.OnMovedCallback += MarkNavOld;

    void OnDestroy() => Pillar.OnMovedCallback -= MarkNavOld;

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
