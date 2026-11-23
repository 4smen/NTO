using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class RandomColorSeed : MonoBehaviour
{
    public float minSeed = 0f;
    public float maxSeed = 100f;

    public bool useRotationAsSeed = false;

    public bool uniqueSeedPerInstance = false;

    private static int _instanceCounter = 0;

    void Start()
    {
        Renderer rend = GetComponent<Renderer>();
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);

        float seed;

        if (useRotationAsSeed)
        {
            seed = transform.eulerAngles.y;
        }
        else if (uniqueSeedPerInstance)
        {
            _instanceCounter++;
            float t = (_instanceCounter % 10000) / 10000f;
            seed = Mathf.Lerp(minSeed, maxSeed, t);
        }
        else
        {
            seed = Random.Range(minSeed, maxSeed);
        }

        block.SetFloat("_Seed", seed);
        rend.SetPropertyBlock(block);
    }
}