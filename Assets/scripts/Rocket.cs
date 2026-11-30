using System.Collections.Generic;
using UnityEngine;

public class Rocket : MonoBehaviour
{
    public ShopItem parentWeapon;
    public LayerMask enemyMask;
    public LayerMask colliderMask;
    public GameObject explosionEffect;
    private bool exploded;

    void OnCollisionEnter(Collision collision)
    {
        if (!exploded && ((1 << collision.gameObject.layer) & colliderMask) != 0)
        {
            exploded = true;
            Vector3 origin = transform.position;
            float attackRadius = 5f;
            Collider[] closeTargets = Physics.OverlapSphere(
                origin,
                attackRadius,
                enemyMask,
                QueryTriggerInteraction.Ignore
            );
            DamageTargets(closeTargets);

            if (explosionEffect != null)
                Instantiate(explosionEffect, transform.position, Quaternion.identity);
            // freeze ourselves so effect doesnt move
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
                rb.isKinematic = true;

            GetComponent<MeshRenderer>().enabled = false;
            Destroy(gameObject, 1);
        }
    }

    private void DamageTargets(Collider[] targets)
    {
        float damage = parentWeapon != null ? parentWeapon.weaponDamage : 10f;
        var damagedEnemies = new HashSet<EnemyAI>();
        var damagedBosses = new HashSet<RobotBossAI>();
        foreach (Collider target in targets)
        {
            EnemyAI enemy = target.GetComponentInParent<EnemyAI>();
            if (enemy != null)
            {
                if (damagedEnemies.Add(enemy))
                    enemy.TakeDamage(damage);
                continue;
            }

            RobotBossAI boss = target.GetComponentInParent<RobotBossAI>();
            if (boss != null && damagedBosses.Add(boss))
                boss.TakeDamage(damage);
        }
    }
}
