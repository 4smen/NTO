using UnityEngine;

public class Laser : MonoBehaviour
{
    [SerializeField] private LineRenderer laserRenderer;
    [SerializeField] private Transform laserOrigin;
    [SerializeField] private float maxLaserDistance = 100f;
    [SerializeField] private LayerMask laserHitLayers;

    void Update()
    {
        Vector3 origin = laserOrigin.position;
        Vector3 direction = -laserOrigin.up;
        Vector3 endWorldPoint;

        if (Physics.Raycast(origin, direction, out RaycastHit hit, maxLaserDistance, laserHitLayers))
        {
            endWorldPoint = hit.point;

            if (hit.collider.CompareTag("Player")) Base.Singletone.GetComponent<RoomManager>().RestartLevel();
        }
        else
        {
            endWorldPoint = (origin + direction * maxLaserDistance);
        }

        laserRenderer.SetPosition(0, laserRenderer.transform.InverseTransformPoint(origin));
        laserRenderer.SetPosition(1, laserRenderer.transform.InverseTransformPoint(endWorldPoint));
    }
}
