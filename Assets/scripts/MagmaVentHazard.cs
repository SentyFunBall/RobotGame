using System.Collections.Generic;
using UnityEngine;

public class MagmaVentHazard : MonoBehaviour
{
    [Header("Cycle Timing")]
    [SerializeField]
    [Tooltip("Seconds the vent stays cool and safe between eruptions.")]
    private float dormantDuration = 3.5f;

    [SerializeField]
    [Tooltip("Seconds of glowing warning telegraph before erupting.")]
    private float warningDuration = 1.5f;

    [SerializeField]
    [Tooltip("Seconds the magma eruption stays active.")]
    private float eruptionDuration = 1.5f;

    [SerializeField]
    [Tooltip("Randomizes the initial cycle timer so vents in the same room don't sync up.")]
    private bool randomizeStartPhase = true;

    [Header("Eruption Damage")]
    [SerializeField]
    private float eruptionRadius = 2.5f;

    [SerializeField]
    [Tooltip("Damage dealt to the player per tick while standing in the eruption.")]
    private float playerDamagePerTick = 1f;

    [SerializeField]
    private bool damageEnemies = true;

    [SerializeField]
    private float enemyDamagePerTick = 2f;

    [SerializeField]
    [Tooltip("Seconds between damage ticks while erupting.")]
    private float damageTickInterval = 0.4f;

    [SerializeField]
    private float knockbackForce = 6f;

    [Header("Visuals & Audio")]
    [SerializeField]
    private Color dormantColor = new Color(0.22f, 0.18f, 0.18f, 1f);

    [SerializeField]
    private Color warningColor = new Color(1f, 0.45f, 0f, 1f);

    [SerializeField]
    private Color eruptingColor = new Color(1f, 0.2f, 0f, 1f);

    [SerializeField]
    private float minPulseSpeed = 4f;

    [SerializeField]
    private float maxPulseSpeed = 14f;

    [SerializeField]
    [Tooltip("Optional ground warning ring shown during the warning phase.")]
    private GameObject warningIndicator;

    [SerializeField]
    [Tooltip("Optional child VFX/mesh (e.g., particle system or lava plume) enabled while erupting.")]
    private GameObject eruptionVisual;

    [SerializeField]
    private Light ventLight;

    [SerializeField]
    private float maxLightIntensity = 6f;

    [SerializeField]
    private AudioSource warningAudio;

    [SerializeField]
    private AudioSource eruptionAudio;

    private enum VentState
    {
        Dormant,
        Warning,
        Erupting,
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private MaterialPropertyBlock propBlock;
    private VentState state = VentState.Dormant;
    private float stateElapsed;
    private float nextDamageTickTime;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        propBlock = new MaterialPropertyBlock();
    }

    private void Start()
    {
        if (randomizeStartPhase)
        {
            float totalCycle = dormantDuration + warningDuration + eruptionDuration;
            float offset = Random.Range(0f, totalCycle);
            if (offset < dormantDuration)
            {
                EnterDormant();
                stateElapsed = offset;
            }
            else if (offset < dormantDuration + warningDuration)
            {
                EnterWarning();
                stateElapsed = offset - dormantDuration;
            }
            else
            {
                EnterErupting();
                stateElapsed = offset - dormantDuration - warningDuration;
            }
        }
        else
        {
            EnterDormant();
        }
    }

    private void Update()
    {
        stateElapsed += Time.deltaTime;

        switch (state)
        {
            case VentState.Dormant:
                if (stateElapsed >= dormantDuration)
                    EnterWarning();
                break;

            case VentState.Warning:
                float progress = Mathf.Clamp01(stateElapsed / Mathf.Max(0.01f, warningDuration));
                UpdateWarningVisuals(progress);
                if (stateElapsed >= warningDuration)
                    EnterErupting();
                break;

            case VentState.Erupting:
                if (Time.time >= nextDamageTickTime)
                {
                    nextDamageTickTime = Time.time + damageTickInterval;
                    ApplyEruptionDamage();
                }
                if (stateElapsed >= eruptionDuration)
                    EnterDormant();
                break;
        }
    }

    private void EnterDormant()
    {
        state = VentState.Dormant;
        stateElapsed = 0f;
        ApplyColor(dormantColor, Color.black);

        if (warningIndicator != null)
            warningIndicator.SetActive(false);
        if (eruptionVisual != null)
            eruptionVisual.SetActive(false);
        if (ventLight != null)
            ventLight.enabled = false;
    }

    private void EnterWarning()
    {
        state = VentState.Warning;
        stateElapsed = 0f;

        if (warningIndicator != null)
            warningIndicator.SetActive(true);
        if (eruptionVisual != null)
            eruptionVisual.SetActive(false);
        if (ventLight != null)
            ventLight.enabled = true;
        if (warningAudio != null)
            warningAudio.Play();
    }

    private void EnterErupting()
    {
        state = VentState.Erupting;
        stateElapsed = 0f;
        nextDamageTickTime = Time.time;

        ApplyColor(eruptingColor, eruptingColor * 3f);

        if (warningIndicator != null)
            warningIndicator.SetActive(false);
        if (eruptionVisual != null)
            eruptionVisual.SetActive(true);
        if (ventLight != null)
        {
            ventLight.enabled = true;
            ventLight.color = eruptingColor;
            ventLight.intensity = maxLightIntensity;
        }
        if (eruptionAudio != null)
            eruptionAudio.Play();
    }

    private void UpdateWarningVisuals(float progress)
    {
        float pulseFrequency = Mathf.Lerp(minPulseSpeed, maxPulseSpeed, progress * progress);
        float pulse = 0.5f + 0.5f * Mathf.Sin(stateElapsed * pulseFrequency * Mathf.PI);

        Color currentColor = Color.Lerp(dormantColor, warningColor, pulse);
        Color emission = warningColor * (pulse * Mathf.Lerp(0.8f, 2.5f, progress));
        ApplyColor(currentColor, emission);

        if (ventLight != null)
        {
            ventLight.color = warningColor;
            ventLight.intensity = pulse * Mathf.Lerp(1f, maxLightIntensity * 0.7f, progress);
        }
    }

    private void ApplyEruptionDamage()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, eruptionRadius);
        HashSet<GameObject> damagedRoots = new HashSet<GameObject>();

        foreach (Collider hit in hits)
        {
            PlayerHealth playerHealth = hit.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null && damagedRoots.Add(playerHealth.gameObject))
            {
                playerHealth.TakeDamage(playerDamagePerTick);
                ApplyKnockback(
                    playerHealth.GetComponent<Rigidbody>(),
                    playerHealth.transform.position
                );
                continue;
            }

            if (!damageEnemies)
                continue;

            EnemyAI enemy = hit.GetComponentInParent<EnemyAI>();
            if (enemy != null && enemy.IsAlive && damagedRoots.Add(enemy.gameObject))
            {
                enemy.TakeDamage(enemyDamagePerTick);
                continue;
            }

            RobotBossAI boss = hit.GetComponentInParent<RobotBossAI>();
            if (boss != null && damagedRoots.Add(boss.gameObject))
            {
                boss.TakeDamage(enemyDamagePerTick);
            }
        }
    }

    private void ApplyKnockback(Rigidbody targetRb, Vector3 targetPos)
    {
        if (targetRb == null || knockbackForce <= 0f)
            return;

        Vector3 pushDir = targetPos - transform.position;
        pushDir.y = 0f;
        pushDir = pushDir.sqrMagnitude > 0.0001f ? pushDir.normalized : Vector3.forward;
        targetRb.AddForce(pushDir * knockbackForce, ForceMode.Impulse);
    }

    private void ApplyColor(Color baseCol, Color emissionCol)
    {
        if (renderers == null || propBlock == null)
            return;

        foreach (Renderer r in renderers)
        {
            if (r == null)
                continue;
            r.GetPropertyBlock(propBlock);
            propBlock.SetColor(BaseColorId, baseCol);
            propBlock.SetColor(EmissionColorId, emissionCol);
            r.SetPropertyBlock(propBlock);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.45f, 0f, 0.85f);
        Gizmos.DrawWireSphere(transform.position, eruptionRadius);
    }
}
