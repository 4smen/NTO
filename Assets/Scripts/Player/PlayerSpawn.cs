using UnityEngine;

public class PlayerSpawn : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private CapsuleCollider collider;
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private GameObject spawnVfxPrefab;

    Renderer[] cachedRenderers;

    public void Hide()
    {
        if (spawnVfxPrefab != null)
        {
            ParticleSystem spawnVfx = Instantiate(spawnVfxPrefab, player.position, Quaternion.identity).GetComponent<ParticleSystem>();
            spawnVfx.Play();
        }
        player.gameObject.SetActive(false);
    }

    public void ShowSilently()
    {
        player.gameObject.SetActive(true);
        playerAnimator.SetTrigger("spawn");
    }

    public void Spawn()
    {
        player.gameObject.SetActive(true);
        SetModelVisible(true);

        if (spawnVfxPrefab != null)
        {
            ParticleSystem spawnVfx = Instantiate(spawnVfxPrefab, player.position, Quaternion.identity).GetComponent<ParticleSystem>();
            spawnVfx.Play();
        }

        AudioManager.Play(Sfx.PlayerSpawn);
        playerAnimator.SetTrigger("spawn");
    }

    public void HideModel() => SetModelVisible(false);

    public void Respawn()
    {
        SetModelVisible(true);

        if (spawnVfxPrefab != null)
        {
            ParticleSystem spawnVfx = Instantiate(spawnVfxPrefab, player.position, Quaternion.identity).GetComponent<ParticleSystem>();
            spawnVfx.Play();
        }

        AudioManager.Play(Sfx.PlayerSpawn);
        playerAnimator.SetTrigger("spawn");
    }

    void SetModelVisible(bool visible)
    {
        collider.enabled = visible;
        cachedRenderers = player.GetComponentsInChildren<Renderer>(true);
        foreach (var r in cachedRenderers)
        {
            if (r is ParticleSystemRenderer) continue;
            r.enabled = visible;
        }
    }
}