using UnityEngine;

// A solid block that launches the player away from whichever side they hit, like a big spring.
// Needs a non-trigger Collider2D on a layer the player collides with (Platform).
public class BounceBlock : MonoBehaviour
{
    [Tooltip("Speed the player is launched away from the face they hit")]
    public float force = 22f;
    [Tooltip("How much of the player's speed along the face is kept (0..1)")]
    [Range(0f, 1f)] public float keepAlongFace = 0.8f;
    [Tooltip("Hitting at least this fast is needed to bounce (stops it firing when you just stand next to it)")]
    public float minImpactSpeed = 1f;
    public bool refillGrapple = true;
    [Tooltip("Freeze frames on bounce, seconds")]
    public float freeze = 0.03f;
}
