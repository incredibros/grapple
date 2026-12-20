using UnityEngine;

// A wall you can smash through with enough speed (from a pull, a fling or a big swing).
// Needs a non-trigger Collider2D on a layer the player collides with (Platform).
public class BreakableWall : MonoBehaviour
{
    [Tooltip("Speed into the wall needed to break it. Running speed is 9, a pull is about 14")]
    public float requiredSpeed = 12f;
    [Tooltip("How much of your speed you keep after breaking through (0..1)")]
    [Range(0f, 1f)] public float speedKept = 0.85f;
    [Tooltip("Comes back when the player respawns")]
    public bool restoreOnRespawn = true;
    [Tooltip("Optional effect spawned when it breaks")]
    public GameObject breakEffect;
    [Tooltip("Freeze frames on break, seconds")]
    public float freeze = 0.06f;

    Collider2D[] colliders;
    Renderer[] renderers;
    Player player;
    public bool IsBroken { get; private set; }

    void Awake()
    {
        colliders = GetComponentsInChildren<Collider2D>();
        renderers = GetComponentsInChildren<Renderer>();
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) player = p.GetComponent<Player>();
    }

    void OnEnable()
    {
        if (player != null) player.events.OnRespawn += OnRespawn;
    }

    void OnDisable()
    {
        if (player != null) player.events.OnRespawn -= OnRespawn;
    }

    public void Break()
    {
        if (IsBroken) return;
        IsBroken = true;
        SetSolid(false);
        if (breakEffect != null)
            Destroy(Instantiate(breakEffect, transform.position, Quaternion.identity), 2f);
        HitStop.Freeze(freeze);
    }

    void OnRespawn()
    {
        if (!restoreOnRespawn || !IsBroken) return;
        IsBroken = false;
        SetSolid(true);
    }

    void SetSolid(bool solid)
    {
        foreach (Collider2D c in colliders) c.enabled = solid;
        foreach (Renderer r in renderers) r.enabled = solid;
    }
}
