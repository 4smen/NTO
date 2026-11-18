using UnityEngine;

[CreateAssetMenu(fileName = "PillarSO", menuName = "Scriptable Objects/PillarSO")]
public class PillarSO : ScriptableObject
{
    public Base.PillarType type;
    public Material[] markersMaterials;
}
