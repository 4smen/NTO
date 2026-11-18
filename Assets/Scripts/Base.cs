using System.Collections.Generic;
using UnityEngine;

public class Base : MonoBehaviour
{
    public List<PillarSO> pillars = new List<PillarSO>();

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

    void Awake()
    {
        if (Singletone == null) Singletone = this;
        else Destroy(this);
    }
}
