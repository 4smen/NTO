using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.InputSystem;

public class Base : MonoBehaviour
{
    public List<PillarSO> pillars = new List<PillarSO>();

    public NavMeshSurface surface;

    public enum PillarType { None, Target, Elevator, ElevatorUp, ElevatorDown, Controller, Button, LaserSender, LaserReceiver }
    //None - Плитка без особенностей
    //Target - Целевая плитка
    //Elevator - Плитка-лифт
    //ElevatorUp - Плитка-лифт вверх
    //ElevatorDown - Плитка-лифт вниз
    //Controller - Управляемая плитка
    //Button - Плитка-кнопка
    //LaserSender - Плитка-лазер
    //LaserReceiver - Плитка, принимающая лазер

    public static Base Singletone;

    void OnEnable()
    {
        Pillar.OnMovedCallback += surface.BuildNavMesh;
    }

    void OnDestroy()
    {
        Pillar.OnMovedCallback -= surface.BuildNavMesh;
    }

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);

        DontDestroyOnLoad(Singletone);
    }

    void Update()
    {
        //для теста
        if (Keyboard.current.gKey.wasPressedThisFrame)
        {
            surface.BuildNavMesh();
        }
    }
}
