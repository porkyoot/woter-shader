using UnityEngine;

/// <summary>
/// WoterRippleManager — Feeds ripple sources to WoterShoder V4.
///
/// Attach to the water plane's GameObject (must have a trigger BoxCollider).
/// When objects enter the water, their contact points are registered as
/// ripple sources via global shader properties.
///
/// Ring buffer overwrites oldest ripple when full — no allocations at runtime.
///
/// ┌─────────────────────────────────────────────────────────────────┐
/// │  VRChat / Udon Conversion Notes:                               │
/// │                                                                 │
/// │  1. Replace OnTriggerStay with Udon's OnPlayerTriggerStay      │
/// │  2. Use VRCPlayerApi.GetPosition() for player water contact    │
/// │  3. Use Shader.SetGlobalVectorArray from UdonSharp             │
/// │  4. For non-player objects: use OnTriggerStay with Rigidbody   │
/// └─────────────────────────────────────────────────────────────────┘
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class WoterRippleManager : MonoBehaviour
{
    [Header("Ripple Settings")]
    [Tooltip("Max simultaneous ripples (must match WOTER_MAX_RIPPLES in shader)")]
    [SerializeField] int maxRipples = 8;

    [Tooltip("Base amplitude of spawned ripples")]
    [SerializeField] float rippleAmplitude = 0.15f;

    [Tooltip("Global ripple intensity multiplier")]
    [SerializeField] float rippleStrength = 0.5f;

    [Tooltip("Minimum seconds between ripple spawns per source")]
    [SerializeField] float cooldown = 0.3f;

    // Ring buffer — O(1) insert, no GC, fixed memory
    Vector4[] buffer;
    int head;
    float lastSpawnTime;

    // Cached property IDs — avoid string hashing every frame
    static readonly int ID_Sources  = Shader.PropertyToID("_RippleSources");
    static readonly int ID_Count    = Shader.PropertyToID("_RippleCount");
    static readonly int ID_Strength = Shader.PropertyToID("_RippleStrength");

    void Start()
    {
        buffer = new Vector4[maxRipples];
        GetComponent<BoxCollider>().isTrigger = true;

        // Initialize with expired ripples (time far in the past)
        for (int i = 0; i < maxRipples; i++)
            buffer[i] = new Vector4(0, 0, -100, 0);

        Shader.SetGlobalFloat(ID_Strength, rippleStrength);
        PushToGPU();
    }

    void OnTriggerStay(Collider other)
    {
        if (Time.time - lastSpawnTime < cooldown) return;

        // Use closest point on the collider to the water center
        Vector3 contact = other.ClosestPoint(transform.position);

        // Scale amplitude by object velocity if it has a rigidbody
        float amp = rippleAmplitude;
        Rigidbody rb = other.attachedRigidbody;
        if (rb != null)
            amp *= Mathf.Clamp(rb.velocity.magnitude * 0.5f, 0.3f, 3.0f);

        AddRipple(new Vector2(contact.x, contact.z), amp);
        lastSpawnTime = Time.time;
    }

    /// <summary>
    /// Manually spawn a ripple at a world position.
    /// Call from Udon, animation events, or other scripts.
    /// </summary>
    public void SpawnRipple(Vector3 worldPos, float amplitude = -1f)
    {
        AddRipple(
            new Vector2(worldPos.x, worldPos.z),
            amplitude > 0 ? amplitude : rippleAmplitude
        );
    }

    void AddRipple(Vector2 pos, float amp)
    {
        buffer[head] = new Vector4(pos.x, pos.y, Time.time, amp);
        head = (head + 1) % maxRipples;
        PushToGPU();
    }

    void PushToGPU()
    {
        Shader.SetGlobalVectorArray(ID_Sources, buffer);
        Shader.SetGlobalInt(ID_Count, maxRipples);
    }

    // Keep the global strength synced if changed at runtime
    void OnValidate()
    {
        Shader.SetGlobalFloat(ID_Strength, rippleStrength);
    }
}
