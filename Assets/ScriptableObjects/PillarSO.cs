using UnityEngine;

[CreateAssetMenu(fileName = "PillarSO", menuName = "Scriptable Objects/Pillar SO")]
public class PillarSO : ScriptableObject
{
    public PillarType type;
    public Material[] markersMaterials;
}
