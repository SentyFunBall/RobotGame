using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using static SpawnUtility;

public enum BossType
{
    Robot,
    Spider,
}

[RequireComponent(typeof(NavMeshAgent))]
public class RobotBossAI : MonoBehaviour
{
    [Header("Boss Stats")]
    [SerializeField]
    private BossType bossType = BossType.Robot;

    [SerializeField]
    private float maxHealth = 300f;
    private float currentHealth;
    public float Health => currentHealth;
    public float MaxHealth => maxHealth;
    private bool isDead = false;

    [Header("Detection & Movement")]
    [SerializeField]
    private float detectionRadius = 35f;

    [SerializeField]
    private float attackRange = 18f;

    [SerializeField]
    private float slamTriggerDistance = 6f;

    [Header("Ground Slam")]
    [SerializeField]
    private float slamRadius = 7f;

    [SerializeField]
    private float slamDamage = 40f;

    [SerializeField]
    private float slamCooldown = 6f;

    [SerializeField]
    private GameObject slamVfxPrefab;

    [Header("Terrain Throw")]
    [SerializeField]
    private GameObject rockPrefab;

    [SerializeField]
    private Transform throwSocket;

    [SerializeField]
    private float throwCooldown = 8f;

    [SerializeField]
    private float throwForce = 22f;

    [SerializeField]
    private float upwardArc = 4f;

    [Header("Spider Boss Bite")]
    [SerializeField]
    private float spiderBiteRange = 2f;

    [SerializeField]
    private float spiderBiteDamage = 15f;

    [SerializeField]
    private float spiderBiteDelay = 0.25f;

    [SerializeField]
    private float spiderBiteCooldown = 1.25f;

    [Header("Spider Boss Retreat & Regen")]
    [SerializeField]
    private GameObject swarmEnemyPrefab;

    [SerializeField]
    private int swarmSummonBaseCount = 3;

    [SerializeField]
    private float swarmSummonRadius = 3f;

    [SerializeField]
    [Range(0f, 1f)]
    private float retreatHealthThreshold = 0.5f;

    [SerializeField]
    [Range(0f, 1f)]
    private float regenTargetHealthFraction = 0.75f;

    [SerializeField]
    private float regenRatePerSecond = 12f;

    [SerializeField]
    private float retreatSpeedMultiplier = 1.35f;

    [SerializeField]
    private float cornerInset = 2.5f;

    [SerializeField]
    private float cornerArrivalDistance = 1f;

    [SerializeField]
    private float maxRetreatDuration = 6f;

        [Header("Loot")]
    [SerializeField]
    private GameObject lootPrefab;

    [SerializeField]
    [Min(1)]
    private int baseLootDropCount = 2;


    private enum SpiderState
    {
        None,
        Biting,
        Summoning,
        Retreating,
        Regenerating,
    }

    private Transform player;
    private NavMeshAgent agent;
    private CharacterAnimation characterAnimation;
    private bool isAttacking = false;
    private float nextSlamTime = 0f;
    private float nextThrowTime = 0f;
    private Rigidbody dropBody;
    private bool waitingForDrop;
    private bool dropping;
    private float freezeEndTime;

    private SpiderState spiderState = SpiderState.None;
    private float nextSpiderBiteTime = 0f;
    private float spiderBiteEndTime = 0f;
    private bool spiderBiteHit = false;
    private bool hasTriggeredRegenPhase = false;
    private float baseAgentSpeed = 0f;
    private float retreatEndTime = 0f;
    private Vector3 retreatTarget;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        baseAgentSpeed = agent.speed;
        currentHealth = maxHealth;

        characterAnimation = GetComponent<CharacterAnimation>();
        if (characterAnimation != null)
            characterAnimation.FindAndSetAnimator();
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
            player = playerObj.transform;
    }

        private void Update()
    {
        if (Time.time < freezeEndTime)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = true;
            return;
        }

        if (isDead || player == null || waitingForDrop)
            return;

        if (bossType == BossType.Spider)
        {
            UpdateSpiderBoss();
            if (characterAnimation != null && agent.isActiveAndEnabled)
                characterAnimation.SetMovementSpeed(agent.velocity.magnitude);
            return;
        }

        if (isAttacking)
            return;


        float distance = Vector3.Distance(transform.position, player.position);

        if (distance > detectionRadius)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = true;
            return;
        }

        // Face player while engaging
        Vector3 targetDir = (player.position - transform.position).normalized;
        targetDir.y = 0;
        if (targetDir != Vector3.zero)
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(targetDir),
                Time.deltaTime * 5f
            );

        // Attack selection based on proximity and cooldowns
        if (distance <= slamTriggerDistance && Time.time >= nextSlamTime)
        {
            StartCoroutine(PerformGroundSlam());
        }
        else if (distance <= attackRange && Time.time >= nextThrowTime)
        {
            StartCoroutine(PerformTerrainThrow());
        }
        else
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(player.position);
            }
        }
    }

    private void UpdateSpiderBoss()
    {
        if(spiderState == SpiderState.Summoning)
        {
            if(agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = true;
                return;
        }

        if (spiderState == SpiderState.Retreating)
        {
            if (player != null)
            {
                Vector3 faceDir = (player.position - transform.position).normalized;
                faceDir.y = 0f;
                if (faceDir != Vector3.zero)
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(faceDir),
                        Time.deltaTime * 8f
                    );
            }

            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                Vector3 flatPos = new Vector3(transform.position.x, 0f, transform.position.z);
                Vector3 flatTarget = new Vector3(retreatTarget.x, 0f, retreatTarget.z);
                bool arrived =
                    Vector3.Distance(flatPos, flatTarget) <= cornerArrivalDistance
                    || (
                        !agent.pathPending
                        && agent.hasPath
                        && agent.remainingDistance <= cornerArrivalDistance
                    );

                if (arrived || Time.time >= retreatEndTime)
                {
                    agent.isStopped = true;
                    agent.speed = baseAgentSpeed;
                    agent.updateRotation = true;
                    if (characterAnimation != null)
                        characterAnimation.SetBool("IsRetreating", false);
                    spiderState = SpiderState.Regenerating;
                }
            }
            return;
        }


        if (spiderState == SpiderState.Regenerating)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = true;

            float targetHealth = maxHealth * regenTargetHealthFraction;
            currentHealth = Mathf.Min(
                targetHealth,
                currentHealth + regenRatePerSecond * Time.deltaTime
            );

            if (currentHealth >= targetHealth)
            {
                spiderState = SpiderState.None;
            }
            return;
        }

        if (spiderState == SpiderState.Biting)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = true;

            if (Time.time >= spiderBiteEndTime)
            {
                if (!spiderBiteHit)
                {
                    spiderBiteHit = true;
                    float dist = Vector3.Distance(transform.position, player.position);
                    if (dist <= spiderBiteRange + 0.35f)
                    {
                        PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
                        if (playerHealth != null)
                        {
                            float strength =
                                DungeonGenerator.Instance != null
                                    ? DungeonGenerator.Instance.Difficulty.EnemyStrength
                                    : 1f;
                            playerHealth.TakeDamage(spiderBiteDamage * strength);
                        }
                    }
                }
                spiderState = SpiderState.None;
            }
            return;
        }

        float distance = Vector3.Distance(transform.position, player.position);
        if (distance > detectionRadius)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = true;
            return;
        }

        Vector3 targetDir = (player.position - transform.position).normalized;
        targetDir.y = 0f;
        if (targetDir != Vector3.zero)
        {
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(targetDir),
                Time.deltaTime * 8f
            );
        }

        if (distance > spiderBiteRange)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.SetDestination(player.position);
            }
        }
        else
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                agent.isStopped = true;

            if (Time.time >= nextSpiderBiteTime)
            {
                StartSpiderBite();
            }
        }
    }

    private void StartSpiderBite()
    {
        nextSpiderBiteTime = Time.time + spiderBiteCooldown;
        spiderBiteEndTime = Time.time + spiderBiteDelay;
        spiderBiteHit = false;
        spiderState = SpiderState.Biting;

        if (characterAnimation != null)
            characterAnimation.Attack();
    }

    private void TriggerSpiderRetreat()
    {
        hasTriggeredRegenPhase = true;
        StartCoroutine(SpiderSummonAndRetreat());
    }

        private IEnumerator SpiderSummonAndRetreat()
    {
        spiderState = SpiderState.Summoning;

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            agent.isStopped = true;

        if (characterAnimation != null)
            characterAnimation.SetTrigger("Summon");

        SummonSwarmMinions();

        // Wait for the Summon animation before backing away
        yield return new WaitForSeconds(0.8f);

        if (isDead)
            yield break;

        retreatTarget = FindFarthestBossCorner();
        retreatEndTime = Time.time + maxRetreatDuration;
        spiderState = SpiderState.Retreating;

        if (characterAnimation != null)
            characterAnimation.SetBool("IsRetreating", true);

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.updateRotation = false;
            agent.speed = baseAgentSpeed * retreatSpeedMultiplier;
            agent.isStopped = false;
            agent.SetDestination(retreatTarget);
        }
    }



    private void SummonSwarmMinions()
    {
        if (swarmEnemyPrefab == null)
            return;

        float difficultyScale =
            DungeonGenerator.Instance != null
                ? DungeonGenerator.Instance.Difficulty.EnemyStrength
                : 1f;
        int summonCount = Mathf.Max(1, Mathf.RoundToInt(swarmSummonBaseCount * difficultyScale));

        for (int i = 0; i < summonCount; i++)
        {
            Vector3 spawnPos = transform.position;
            if (TryGetRandomNavMeshPosition(transform.position, swarmSummonRadius, out Vector3 pos))
            {
                spawnPos = pos;
            }
            Instantiate(swarmEnemyPrefab, spawnPos, Quaternion.identity);
        }
    }

    private Vector3 FindFarthestBossCorner()
    {
        DungeonRoom endRoom = DungeonGenerator.EndRoom;
        if (endRoom == null || DungeonGenerator.Instance == null)
            return transform.position;

        float half = Mathf.Max(1f, DungeonGenerator.Instance.Difficulty.Size * 0.5f - cornerInset);
        Vector3 center = new Vector3(endRoom.GridPosition.x, transform.position.y, endRoom.GridPosition.z);

        Vector3[] corners =
        {
            center + new Vector3(half, 0f, half),
            center + new Vector3(half, 0f, -half),
            center + new Vector3(-half, 0f, half),
            center + new Vector3(-half, 0f, -half),
        };

        Vector3 bestCorner = transform.position;
        float bestSqrDist = -1f;
        Vector3 comparePos = player != null ? player.position : transform.position;

        foreach (Vector3 corner in corners)
        {
            if (!NavMesh.SamplePosition(corner, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                continue;

            float sqrDist = (hit.position - comparePos).sqrMagnitude;
            if (sqrDist > bestSqrDist)
            {
                bestSqrDist = sqrDist;
                bestCorner = hit.position;
            }
        }

        return bestCorner;
    }

    public void PrepareDrop()
    {
        waitingForDrop = true;
        agent.enabled = false;
        dropBody = GetComponent<Rigidbody>();
        if (dropBody == null)
            dropBody = gameObject.AddComponent<Rigidbody>();
        dropBody.isKinematic = true;
        dropBody.useGravity = true;
        dropBody.constraints = RigidbodyConstraints.FreezeRotation;
    }

    public void Drop()
    {
        if (isDead)
            return;
        if (dropBody == null)
        {
            Debug.LogError("Boss drop was not prepared.", this);
            return;
        }

        dropping = true;
        dropBody.isKinematic = false;
        dropBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!dropping || collision.gameObject.CompareTag("Player"))
            return;

        foreach (ContactPoint contact in collision.contacts)
        {
            if (contact.normal.y <= 0.5f)
                continue;

            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                Debug.LogError("Boss landed without a nearby NavMesh.", this);
                return;
            }

            dropping = false;
            dropBody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            dropBody.isKinematic = true;
            agent.enabled = true;
            if (!agent.Warp(hit.position))
            {
                Debug.LogError("Could not place the boss on the NavMesh after landing.", this);
                return;
            }
            waitingForDrop = false;
            if (bossType == BossType.Spider && characterAnimation != null)
                characterAnimation.SetTrigger("Land");

            return;
        }
    }

    private IEnumerator PerformGroundSlam()
    {
        isAttacking = true;
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            agent.isStopped = true;

        yield return new WaitForSeconds(0.8f);

        Vector3 impactPos = transform.position + transform.forward * 1.5f;

        if (slamVfxPrefab != null)
            Instantiate(slamVfxPrefab, impactPos, Quaternion.identity);

        Collider[] hits = Physics.OverlapSphere(impactPos, slamRadius);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                PlayerHealth playerHealth = hit.GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    playerHealth.TakeDamage(slamDamage);
                }
            }
        }

        nextSlamTime = Time.time + slamCooldown;
        yield return new WaitForSeconds(0.5f);
        isAttacking = false;
    }

    private IEnumerator PerformTerrainThrow()
    {
        isAttacking = true;
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            agent.isStopped = true;

        yield return new WaitForSeconds(0.6f);

        Vector3 spawnPoint =
            throwSocket != null
                ? throwSocket.position
                : (transform.position + Vector3.up * 2f + transform.forward);
        GameObject rock = Instantiate(rockPrefab, spawnPoint, Quaternion.identity);

        Rigidbody rb = rock.GetComponent<Rigidbody>();
        if (rb != null)
        {
            Vector3 aimDir = (player.position - spawnPoint).normalized;
            Vector3 velocity = (aimDir * throwForce) + (Vector3.up * upwardArc);
            rb.linearVelocity = velocity;
        }

        nextThrowTime = Time.time + throwCooldown;
        yield return new WaitForSeconds(0.4f);
        isAttacking = false;
    }

    public void Freeze(float duration)
    {
        if (isDead || duration <= 0f)
            return;

        freezeEndTime = Time.time + duration;
        if (isAttacking)
        {
            StopAllCoroutines();
            isAttacking = false;
        }
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            agent.isStopped = true;
    }

    public void TakeDamage(float damage)
    {
        if (isDead)
            return;

        currentHealth -= damage;

        if (bossType == BossType.Spider)
        {
            if (spiderState == SpiderState.Regenerating)
            {
                spiderState = SpiderState.None;
            }

            if (
                !hasTriggeredRegenPhase
                && currentHealth > 0f
                && currentHealth <= maxHealth * retreatHealthThreshold
            )
            {
                TriggerSpiderRetreat();
            }
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        isDead = true;
        spiderState = SpiderState.None;
        StopAllCoroutines();
        SpawnLoot();

        if (characterAnimation != null)
        {
            characterAnimation.SetBool("IsRetreating", false);
            characterAnimation.SetDead(true);
        }

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.updateRotation = true;
            agent.speed = baseAgentSpeed;
            agent.isStopped = true;
        }


        // Win is triggered by reaching the win zone, which requires the boss to be defeated
        if (DungeonGenerator.Instance != null)
            DungeonGenerator.Instance.BossDefeated = true;

        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        StartCoroutine(ShrinkAndDisable());
    }

    private void SpawnLoot()
    {
        if (lootPrefab == null)
            return;

        int levelMult =
            DungeonGenerator.Instance != null
                ? Mathf.Max(1, DungeonGenerator.Instance.Difficulty.level)
                : 1;
        int dropCount = baseLootDropCount * levelMult;

        for (int i = 0; i < dropCount; i++)
        {
            Vector3 spawnPosition = transform.position;
            if (TryGetRandomNavMeshPosition(transform.position, 3f, out Vector3 navPos))
                spawnPosition = navPos;

            Instantiate(lootPrefab, spawnPosition, Quaternion.identity);
        }
    }


    private IEnumerator ShrinkAndDisable()
    {
        yield return new WaitForSeconds(1f);

        const float shrinkDuration = 0.5f;
        Vector3 startScale = transform.localScale;
        for (float t = 0f; t < shrinkDuration; t += Time.deltaTime)
        {
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t / shrinkDuration);
            yield return null;
        }

        transform.localScale = Vector3.zero;
        gameObject.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        if (bossType == BossType.Spider)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, spiderBiteRange);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);
            return;
        }

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + transform.forward * 1.5f, slamRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
