using UnityEngine;

// A temporary movement bonus, e.g. the momentum you keep after a pull or after letting go of a swing.
// Strength fades exponentially: strength * e^(-decay * t), and ends after duration.
// While active, it reduces how hard the normal run acceleration drags you back down to moveSpeed,
// so the extra speed bleeds off smoothly instead of being cut instantly.
// Many modifiers can be active at once; PlayerMovement adds their current strengths together (capped at 1).
[System.Serializable]
public class MovementModifier
{
    public string name;
    public float strength;          // 0..1, 1 = keep all extra speed
    public float duration;          // seconds
    public float decay;             // exponential decay rate per second
    public bool cancelOnCollision;  // hitting something head-on ends it early
    public float elapsed;

    public MovementModifier(string name, float strength, float duration, float decay, bool cancelOnCollision = true)
    {
        this.name = name;
        this.strength = strength;
        this.duration = duration;
        this.decay = decay;
        this.cancelOnCollision = cancelOnCollision;
        elapsed = 0f;
    }

    public float Current => elapsed >= duration ? 0f : strength * Mathf.Exp(-decay * elapsed);
    public bool Finished => elapsed >= duration;
}
