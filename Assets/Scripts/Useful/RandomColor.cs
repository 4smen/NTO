using UnityEngine;

public class RandomColor : MonoBehaviour
{
    void Start()
    {
        var renderer = GetComponent<Renderer>();
        var props = new MaterialPropertyBlock();
        props.SetFloat("_Seed", Random.Range(0f, 1000f));
        renderer.SetPropertyBlock(props);
    }
}

