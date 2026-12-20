using UnityEngine;

// Optional settings for a spring. Put it on the spring object (on the Spring layer), or on its parent.
// Springs without this component (the Spring prefab) launch straight up with PlayerData.springForce and give the grapple back.
// Rotate nothing: set the launch direction here. (0,1) = up, (1,0.4) = sideways spring that also lifts a bit.
public class Spring : MonoBehaviour
{
    [Tooltip("Launch direction (normalized automatically)")]
    public Vector2 direction = Vector2.up;
    [Tooltip("Launch speed. 0 = use PlayerData.springForce")]
    public float force = 0f;
    [Tooltip("Keep the player's speed sideways to the launch (e.g. keep running speed on an up spring)")]
    public bool keepPerpendicularSpeed = true;
    [Tooltip("Gives back the grapple, like landing does")]
    public bool refillGrapple = true;
    [Tooltip("Seconds before this spring can fire again (it is checked every frame you overlap it)")]
    public float cooldown = 0.15f;

    float lastFired = -999f;

    public bool TryFire()
    {
        if (Time.time - lastFired < cooldown) return false;
        lastFired = Time.time;
        return true;
    }

    public Vector2 Direction => direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;

    void OnDrawGizmos()
    {
        Gizmos.color = Color.white;
        Gizmos.DrawLine(transform.position, (Vector2) transform.position + Direction * 1.5f);
    }
}
