using UnityEngine;

public class HazardSpikes : MonoBehaviour
{
    public int damage = 10; // Amount of damage the spikes deal

    public float raiseAmt = 5.0f; // Amount the spikes raise
    public float raiseSpeed = 11f; // Speed at which the spikes raise
    public float lowerSpeed = 3.0f;
    public float timeRaised = 1.5f; // Time the spikes stay raised
    public int interval = 6; // Interval between spike raises in seconds
    public float yOffset = 1.2f; // only applies to lowered position
    public float timeOffset = 0f; // Time offset for the spike raising schedule

    public enum SpikeState
    {
        Lowered,
        Raising,
        Raised,
        Lowering,
    }

    public SpikeState currentState = SpikeState.Lowered; // Initial state of the spikes
    public float timeLastRaised;
    public LayerMask playerLayer; // Layer mask to identify the player

    void Start()
    {
        timeOffset = Random.Range(0f, interval);
        timeLastRaised = Time.time + timeOffset;
        float curY = transform.position.y;
        transform.position = new Vector3(
            transform.position.x,
            curY - yOffset,
            transform.position.z
        );
    }

    // Update is called once per frame
    void Update()
    {
        switch (currentState)
        {
            case SpikeState.Lowered:
                // Check if it's time to raise the spikes
                if (Time.time - timeLastRaised >= interval)
                {
                    currentState = SpikeState.Raising;
                }
                break;
            case SpikeState.Raising:
                // Logic for raising state
                transform.Translate(Vector3.up * raiseSpeed * Time.deltaTime);
                if (transform.position.y >= raiseAmt)
                {
                    transform.position = new Vector3(
                        transform.position.x,
                        raiseAmt,
                        transform.position.z
                    );
                    currentState = SpikeState.Raised;
                    timeLastRaised = Time.time;
                }
                break;
            case SpikeState.Raised:
                // Logic for raised state
                if (Time.time - timeLastRaised >= timeRaised)
                {
                    currentState = SpikeState.Lowering;
                }
                break;
            case SpikeState.Lowering:
                // Logic for lowering state
                transform.Translate(Vector3.down * lowerSpeed * Time.deltaTime);
                if (transform.position.y <= -yOffset)
                {
                    transform.position = new Vector3(
                        transform.position.x,
                        -yOffset,
                        transform.position.z
                    );
                    currentState = SpikeState.Lowered;
                }
                break;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (((1 << other.gameObject.layer) & playerLayer) != 0)
        {
            // Apply damage to the player
            var playerHealth = other.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damage);
            }
        }
    }
}
