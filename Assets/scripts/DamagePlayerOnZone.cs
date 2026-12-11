using UnityEngine;

public class DamagePlayerOnZone : MonoBehaviour
{
    private GameObject player;

    [SerializeField]
    private float playerDamage = 1f;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        player = GameObject.FindWithTag("Player");
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject == player)
        {
            player.GetComponent<PlayerHealth>()?.TakeDamage(playerDamage);
        }
    }
}
