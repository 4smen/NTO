using System.Collections;
using UnityEngine;

public class PlayerSpawn : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private ParticleSystem spawnVfx;

    public void Hide()
    {
        if (spawnVfx != null)
        {
            spawnVfx.transform.position = player.position;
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

        if (spawnVfx != null)
        {
            spawnVfx.transform.position = player.position;
            spawnVfx.Play();
        }

        playerAnimator.SetTrigger("spawn");
    }
}