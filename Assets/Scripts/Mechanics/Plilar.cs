using UnityEditor;
using UnityEngine;
using UnityEngine.PlayerLoop;

public class Plilar : MonoBehaviour
{
    [SerializeField] private MeshRenderer[] markers;

    [SerializeField] private PillarSO pillarSO;

    void Start()
    {
        //для теста
        //var values = System.Enum.GetValues(typeof(Base.PillarType));
        //ChangeState((Base.PillarType)values.GetValue(Random.Range(0, 9)));
    }

    public void ChangeState(Base.PillarType newType)
    {
        pillarSO = Base.Singletone.pillars.Find(v => v.type == newType);
        UpdateMarkers();
    }

    public void UpdateMarkers()
    {
        for (int i = 0; i < markers.Length; i++) markers[i].material = pillarSO.markersMaterials[i];
    }
}
