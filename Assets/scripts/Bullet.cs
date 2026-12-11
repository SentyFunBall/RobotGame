using UnityEngine;

public class Bullet : MonoBehaviour
{
    public ShopItem parentWeapon;
    public LayerMask enemyMask;

    void OnCollisionEnter(Collision collision)
    {
        if (((1 << collision.gameObject.layer) & enemyMask) != 0)
        {
            DamageTarget(collision.collider);
            Destroy(gameObject);
        }
    }

    private void DamageTarget(Collider target)
    {
        float damage = parentWeapon != null ? parentWeapon.weaponDamage : 10f;
        EnemyAI enemy = target.GetComponentInParent<EnemyAI>();
        if (enemy != null)
            enemy.TakeDamage(damage);
        else
        {
            RobotBossAI boss = target.GetComponentInParent<RobotBossAI>();
            if (boss != null)
                boss.TakeDamage(damage);
        }
    }
}
