using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class Rope : MonoBehaviour
{
    LineRenderer lineRenderer;

    public Player player;
    
    public List<Point> points = new List<Point>();
    public List<Line> lines = new List<Line>();
    public List<WrapPoint> wrapPoints = new List<WrapPoint>();

    static readonly Collider2D[] collisionResults = new Collider2D[8];
    readonly List<RaycastHit2D> cornerHits = new List<RaycastHit2D>(2);
    Vector3[] renderPositions;

    [HideInInspector] public float maxLength;
    float wrappedLength;
    bool isDetached;
    float timeAfterDetached;
    public bool stopCollisions;
    
    [Header("Swing")]
    [SerializeField] float gravityScale;
    [SerializeField] AnimationCurve tensionCurve;
    [SerializeField] AnimationCurve adjustmentCurve;
    [SerializeField] float adjustmentLength;
    [SerializeField] float bendingStiffness;
    
    [Header("Collision")]
    [SerializeField] float collisionRadius;
    [SerializeField] LayerMask collisionLayer;
    [SerializeField] float bounceFactor;
    [Tooltip("How far to look for the way out when a rope point ends up inside a wall")]
    [SerializeField] float exitProbeDistance = 1f;
    
    [Header("Optimizations")]
    [SerializeField] int subSteps;
    [SerializeField] int iterationsPerSubStep;
    [SerializeField] int collisionIntervals;
    [Tooltip("Sub steps used once the rope is let go. Lower = cheaper")]
    [SerializeField] int detachedSubSteps = 3;
    [Tooltip("Seconds after letting go before the loose rope stops colliding with the level")]
    [SerializeField] float detachedCollisionTime = 999f;
    [Tooltip("When the rope is at least this tight (0..1 from the adjustment curve), skip the simulation and draw it straight")]
    [SerializeField] float tightThreshold = 0.98f;

    [Header("Look")]
    [Tooltip("Turn off to keep the colors set on the Line Renderer instead")]
    [SerializeField] bool useTetherColor = true;
    [Tooltip("HDR white. Values above 1 glow when Bloom is turned on in the scene's post processing Volume")]
    [ColorUsage(true, true)] [SerializeField] Color tetherColor = new Color(2f, 2f, 2f, 1f);

    [Header("Wrap")]
    [SerializeField] float wrapResolution;
    [SerializeField] int maxWrapChecks;
    
    [Header("Timers")]
    [SerializeField] float fullTime;
    [SerializeField] float invisTime;
    
    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
    }

    void Start()
    {
        lineRenderer.startWidth = collisionRadius * 2;
        lineRenderer.endWidth = collisionRadius * 2;
        if (useTetherColor)
        {
            lineRenderer.startColor = tetherColor;
            lineRenderer.endColor = tetherColor;
        }
        timeAfterDetached = 0.0f;

        lineRenderer.positionCount = points.Count;
        wrappedLength = maxLength;

        renderPositions = new Vector3[points.Count];
    }

    void Update()
    {
        #region Update Renderer
        for (int i = 0; i < renderPositions.Length; i++)
        {
            renderPositions[i] = points[i].currentPos;
        }

        lineRenderer.SetPositions(renderPositions);
        #endregion
        
        if (!isDetached) return;
        
        timeAfterDetached += Time.deltaTime;
        if (timeAfterDetached > fullTime)
        {
            Destroy(this.gameObject);
        }
    }

    void FixedUpdate()
    {
        // Detached ropes are just falling scraps: simulate them more cheaply, and stop colliding after a while
        if (isDetached && timeAfterDetached > detachedCollisionTime)
            stopCollisions = true;

        CheckForWrapping();
        FindValuesForRope(out float distance, out float tension, out float adjustment);
        // Tight rope: no need to simulate, it is a straight line through the wrap points.
        // This skips the solver for most of a swing, which is where the rope spent its CPU
        if (!isDetached && adjustment >= tightThreshold)
        {
            AdjustRope(distance, 1f, true);
            return;
        }

        int steps = isDetached ? Mathf.Min(subSteps, detachedSubSteps) : subSteps;
        for (int i = 0; i < steps; i++)
        {
            ChangeVelocities(adjustment, steps);
            SolveConstraints(tension);
        }
        AdjustRope(distance, adjustment);
    }

    #region Check Wrapping
    void CheckForWrapping()
    {
        if (isDetached)
            return;
        
        // WrapPoints go from grapplePoint through wrapPoints to player
        // Start: Player (wrapPoints[^1]), End: last wrapPoint (wrapPoints[^2])
        
        RaycastHit2D hit;
        cornerHits.Clear();
        float distance = Vector2.Distance(points[^1].pastPos, points[^1].currentPos);
        int steps = Mathf.Min(Mathf.CeilToInt(distance / wrapResolution), maxWrapChecks);
        Vector2 end = wrapPoints[^2].pos;
        
        for (int i = 0; i < steps + 1; i++)
        {
            Vector2 start = i != steps ? Vector2.Lerp(points[^1].pastPos, points[^1].currentPos, wrapResolution * i / distance) : points[^1].currentPos;

            hit = Physics2D.Linecast(start, end, collisionLayer);
            if (hit.collider == null || Vector2.Distance(hit.point, end) < 0.1f)
                continue;
            cornerHits.Clear();
            cornerHits.Add(hit);
            
            hit = Physics2D.Linecast(end, start, collisionLayer);
            if (hit.collider == null || Vector2.Distance(cornerHits[0].point, hit.point) > 0.45f)
            {
                WrapPointFallback(end, cornerHits[0].point, (start - end).normalized);
                RopeLog("Fallback: no collision or too far collision");
                break;
            }
            cornerHits.Add(hit);

            Vector2 normal1 = cornerHits[0].normal;
            Vector2 normal2 = cornerHits[1].normal;
            Vector2 cornerNormal = normal1 + normal2;
            Vector2 offset = cornerNormal * collisionRadius;

            float distance1 = Vector2.Dot(normal1, cornerHits[0].point);
            float distance2 = Vector2.Dot(normal2, cornerHits[1].point);
            float determinate = normal1.x * normal2.y - normal1.y * normal2.x;
            if (Mathf.Abs(determinate) < 1e-6f)
            {
                WrapPointFallback(end, cornerHits[0].point, (start - end).normalized);
                RopeLog("Fallback: raycast within collider");
                break;
            }
            
            float x = (distance1 * normal2.y - distance2 * normal1.y) / determinate;
            float y = (normal1.x * distance2 - normal2.x * distance1) / determinate;
            Vector2 corner = new Vector2(x, y);

            Vector2 newPos = corner + offset;
            FindValuesForWrapPoint(end, newPos, out int index, out float remainder);
            wrapPoints.Insert(wrapPoints.Count - 1, new WrapPoint(newPos, index, remainder));
            RecordWrapSide();
            player.events.OnChangeAnchorPoint?.Invoke(newPos, true);
            wrappedLength -= Vector2.Distance(end, newPos);
            RopeLog(corner + ", " + offset);
            break;
        }

        if (wrapPoints.Count == 2) return;
        
        // Unwrap only once the rope has swung back past the corner (the bend flipped sides) AND the player can
        // see the previous point again. Checking line of sight alone unwrapped too early and let the rope cut
        // through corners
        float currentSide = BendSide(wrapPoints[^3].pos, wrapPoints[^2].pos, wrapPoints[^1].pos);
        bool swungBack = wrapPoints[^2].side == 0f || currentSide != wrapPoints[^2].side;
        if (!swungBack) return;

        hit = Physics2D.Linecast(wrapPoints[^1].pos, wrapPoints[^3].pos, collisionLayer);
        if (hit.collider == null || Vector2.Distance(hit.point, wrapPoints[^3].pos) <= 0.1f)
        {
            wrappedLength += Vector2.Distance(wrapPoints[^2].pos, wrapPoints[^3].pos);
            player.events.OnChangeAnchorPoint?.Invoke(wrapPoints[^3].pos, false);
            wrapPoints.RemoveAt(wrapPoints.Count - 2);
        }
    }

    void WrapPointFallback(Vector2 wrapPos, Vector2 hitPos, Vector2 direction)
    {
        Vector2 partialOffset = direction * collisionRadius;
        Vector2 newPos = hitPos + partialOffset;
        FindValuesForWrapPoint(wrapPos, newPos, out int index, out float remainder);
        wrapPoints.Insert(wrapPoints.Count - 1, new WrapPoint(newPos, index, remainder));
        RecordWrapSide();
        player.events.OnChangeAnchorPoint?.Invoke(newPos, true);
        wrappedLength -= Vector2.Distance(wrapPos, newPos);
    }

    // Which way the rope bends around the newest wrap point (+1 or -1)
    static float BendSide(Vector2 previous, Vector2 corner, Vector2 player)
    {
        Vector2 a = corner - previous;
        Vector2 b = player - corner;
        return Mathf.Sign(a.x * b.y - a.y * b.x);
    }

    void RecordWrapSide()
    {
        wrapPoints[^2].side = BendSide(wrapPoints[^3].pos, wrapPoints[^2].pos, wrapPoints[^1].pos);
    }

    void FindValuesForWrapPoint(Vector2 wrapPos, Vector2 newPos, out int index, out float remainder)
    {
        float lineLength = maxLength / lines.Count;
        float accumulatedLength = wrapPoints[^2].index * lineLength + wrapPoints[^2].remainder;
        accumulatedLength += Vector2.Distance(wrapPos, newPos);
        
        // A rope stretched past its length would count past the last point (errors while wrapped and when letting go)
        index = Mathf.Min(Mathf.FloorToInt(accumulatedLength / lineLength), points.Count - 1);
        remainder = accumulatedLength % lineLength;

        RopeLog("Max length: " + maxLength + ", Line Length: " + lineLength + ", Lines: " + lines.Count + ", Index: " + index + ", Remainder: " + remainder);
    }
    #endregion

    void FindValuesForRope(out float distance, out float tension, out float adjustment)
    {
        distance = Vector2.Distance(wrapPoints[^2].pos, wrapPoints[^1].pos);
        tension = !isDetached ? tensionCurve.Evaluate(Mathf.Clamp01(distance / wrappedLength)) : 0.97f;
        adjustment = !isDetached ? adjustmentCurve.Evaluate(Mathf.Clamp01((wrappedLength - distance) / adjustmentLength)) : 0;
    }

    // steps = how many sub steps run this FixedUpdate. Velocity and gravity are split by the steps that actually run.
    // (Bug fix: a let-go rope ran 3 sub steps but divided by 10, so it moved at 30% speed: "slow motion")
    void ChangeVelocities(float adjustment, int steps)
    {
        #region Change Velocity
        foreach (Point point in points)
        {
            if (point.isLocked) continue;
            
            Vector2 velocity = (point.currentPos - point.pastPos) / steps;
            Vector2 gravity = gravityScale * Mathf.Pow(Time.fixedDeltaTime / steps, 2) * (1 - adjustment) * Physics.gravity;
            
            point.pastPos += velocity;
            
            velocity += gravity;
            
            point.currentPos += velocity;
        }
        #endregion
    }

    void SolveConstraints(float tension)
    {
        for (int i = 0; i < iterationsPerSubStep; i++)
        {
            #region Distance Constraints
            foreach (Line line in lines)
            {
                int2 index = line.pointIndexes;
                if (points[index[0]].isLocked && points[index[1]].isLocked) continue;
                
                Vector2 distance = points[index[0]].currentPos - points[index[1]].currentPos;
                float difference = distance.magnitude - (line.length * tension);
                Vector2 direction = distance.normalized;

                if (!points[index[0]].isLocked && !points[index[1]].isLocked)
                {
                    points[index[0]].currentPos -= 0.5f * difference * direction;
                    points[index[1]].currentPos += 0.5f * difference * direction;
                }
                else
                {
                    if (!points[index[0]].isLocked)
                    {
                        points[index[0]].currentPos -= difference * direction;
                    }
                    
                    if (!points[index[1]].isLocked)
                    {
                        points[index[1]].currentPos += difference * direction;
                    }
                }
            }
            #endregion

            #region Bending Constraints
            /*
            for (int j = 1; j < points.Count - 1; j++)
            {
                Vector2 v1 = points[j - 1].currentPos - points[j].currentPos;
                Vector2 v2 = points[j + 1].currentPos - points[j].currentPos;

                float distance1 = v1.magnitude;
                float distance2 = v2.magnitude;
                if (distance1 == 0 || distance2 == 0) continue;
                
                Vector2 direction1 = v1.normalized;
                Vector2 direction2 = v2.normalized;
                
                float cosTheta = Vector2.Dot(direction1, direction2);
                cosTheta = Mathf.Clamp(cosTheta, -1f, 1f); // -1 <= cosTheta <= 1
                float error = (cosTheta + 1f) / 2; // 0 <= error <= 1
                float stiffness = bendingStiffness * (1 - adjustment);
                
                Vector2 gradient1 = direction1 - (cosTheta * direction2);
                Vector2 gradient2 = direction2 - (cosTheta * direction1);
                Vector2 correction1 = error * stiffness * gradient1;
                Vector2 correction2 = error * stiffness * gradient2;

                if (!points[j - 1].isLocked)
                {
                    points[j- 1].currentPos += correction1;
                }
                if (!points[j + 1].isLocked)
                {
                    points[j + 1].currentPos += correction2;
                }
                if (!points[j].isLocked)
                {
                    points[j].currentPos -= correction1 + correction2;
                }
            }
            */
            #endregion

            #region Collisions
            if (i % collisionIntervals != 0 || stopCollisions) continue;

            foreach (Point point in points)
            {
                if (point.isLocked) continue;
                
                Vector2 velocity = point.currentPos - point.pastPos;

                // Fast points can skip through a thin wall between checks: sweep from last position first
                if (velocity.sqrMagnitude > collisionRadius * collisionRadius)
                {
                    RaycastHit2D sweep = Physics2D.Linecast(point.pastPos, point.currentPos, collisionLayer);
                    if (sweep.collider != null && sweep.fraction > 0f)
                    {
                        point.currentPos = sweep.point + sweep.normal * collisionRadius;
                        velocity = Vector2.Reflect(velocity, sweep.normal) * bounceFactor;
                    }
                }

                int count = Physics2D.OverlapCircleNonAlloc(point.currentPos, collisionRadius, collisionResults, collisionLayer);

                for (int c = 0; c < count; c++)
                {
                    Collider2D collider = collisionResults[c];

                    Vector2 closestPoint = collider.ClosestPoint(point.currentPos);
                    float distance = Vector2.Distance(point.currentPos, closestPoint);
                    if (distance < collisionRadius)
                    {
                        Vector2 normal = (point.currentPos - closestPoint).normalized;
                        if (normal == Vector2.zero)
                        {
                            // The point is fully inside the collider (this is what got ropes stuck in walls).
                            // The old fallback pushed away from the collider's pivot, which for a tilemap is the
                            // map's origin, so points were shoved deeper. Find the nearest real surface instead
                            if (TryFindExit(collider, point.pastPos, point.currentPos, out Vector2 exitPoint, out Vector2 exitNormal))
                            {
                                point.currentPos = exitPoint + exitNormal * collisionRadius;
                                velocity = Vector2.Reflect(velocity, exitNormal) * bounceFactor;
                            }
                            continue;
                        }
                        
                        float depth = collisionRadius - distance;
                        point.currentPos += depth * normal;

                        velocity = Vector2.Reflect(velocity, normal) * bounceFactor;
                    }
                }

                point.pastPos = point.currentPos - velocity;
            }
            #endregion
        }
    }
    
    // snap = true: place points exactly on the line and give them the velocity of that movement,
    // so the rope moves naturally if it goes slack or is let go
    static readonly Vector2[] exitDirections =
    {
        Vector2.up, Vector2.down, Vector2.left, Vector2.right,
        new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f)
    };

    // Finds the closest surface point to escape a collider the point is stuck inside
    bool TryFindExit(Collider2D collider, Vector2 pastPos, Vector2 pos, out Vector2 exitPoint, out Vector2 exitNormal)
    {
        // 1. Came in from outside this step: go back to where it entered
        if ((pastPos - pos).sqrMagnitude > 0.000001f && !collider.OverlapPoint(pastPos))
        {
            RaycastHit2D entry = Physics2D.Linecast(pastPos, pos, collisionLayer);
            if (entry.collider != null)
            {
                exitPoint = entry.point;
                exitNormal = entry.normal;
                return true;
            }
        }

        // 2. Probe from outside back toward the point in 8 directions; the nearest surface wins
        float best = float.MaxValue;
        exitPoint = pos;
        exitNormal = Vector2.up;
        foreach (Vector2 dir in exitDirections)
        {
            Vector2 start = pos + dir * exitProbeDistance;
            RaycastHit2D hit = Physics2D.Raycast(start, -dir, exitProbeDistance, collisionLayer);
            if (hit.collider == null || hit.fraction <= 0f) continue;
            float d = (hit.point - pos).sqrMagnitude;
            if (d < best)
            {
                best = d;
                exitPoint = hit.point;
                exitNormal = hit.normal;
            }
        }
        return best < float.MaxValue;
    }

    void AdjustRope(float distance, float adjustment, bool snap = false)
    {
        #region Adjustements
        if (isDetached || wrappedLength - distance > adjustmentLength)
            return;

        int totalPoints = points.Count - 1;
        float lineLength = maxLength / totalPoints;
        for (int i = 0; i < wrapPoints.Count - 1; i++)
        {
            int totalBoundedPoints = wrapPoints[i + 1].index - wrapPoints[i].index;
            int startIndex = wrapPoints[i].index + 1;
            Vector2 startPos = wrapPoints[i].pos;
            Vector2 endPos = wrapPoints[i + 1].pos;

            float boundedDistance = Vector2.Distance(startPos, endPos);
            if (boundedDistance < 0.0001f) continue;   // avoid dividing by zero when two wrap points overlap
            float offset = lineLength - wrapPoints[i].remainder;
            
            for (int j = 0; j < totalBoundedPoints; j++)
            {
                int index = startIndex + j;
                Vector2 setPos = Vector2.Lerp(startPos, endPos, ((float) (j * lineLength) + offset) / boundedDistance);
                if (points[index].isLocked) continue;
                if (snap)
                {
                    points[index].pastPos = points[index].currentPos;
                    points[index].currentPos = setPos;
                    continue;
                }

                Vector2 displacement = setPos - points[index].currentPos;

                points[index].currentPos += displacement * adjustment;
                points[index].pastPos += displacement * adjustment;
            }
        }
        
        /* for (int i = 1; i < points.Count - 1; i++)
        {
            Vector2 setPos = Vector2.Lerp(points[0].currentPos, points[^1].currentPos, (float) i / totalPoints);
            Vector2 displacement = setPos - points[i].currentPos;
            
            points[i].currentPos += displacement * adjustment;
            points[i].pastPos += displacement * adjustment;
        } */
        #endregion
    }

    // Logging every physics step is slow and allocates memory. Add ROPE_DEBUG to
    // Project Settings > Player > Scripting Define Symbols to see these logs again.
    [System.Diagnostics.Conditional("ROPE_DEBUG")]
    static void RopeLog(string message) => Debug.Log(message);

    public void DetachRope()
    {
        FindValuesForRope(out _, out _, out float adjustment);
        isDetached = true;
        timeAfterDetached = 0.0f;
        
        if (adjustment == 0)
            return;
        
        for (int i = 0; i < wrapPoints.Count - 1; i++)
        {
            Vector2 direction = Vector2.Perpendicular((wrapPoints[i].pos - wrapPoints[i + 1].pos).normalized);
            for (int j = wrapPoints[i].index + 1; j < wrapPoints[i + 1].index + 1; j++)
            {
                Vector2 velocity = points[j].currentPos - points[j].pastPos;
                Vector2 projected = Vector2.Dot(direction, velocity) * direction;
                Vector2 finalVelocity = Vector2.Lerp(velocity, projected, adjustment);
                points[j].pastPos = points[j].currentPos - finalVelocity;
            }
        }
        
        /*Vector2 direction = Vector2.Perpendicular((points[0].currentPos - points[^1].currentPos).normalized);
        foreach (Point point in points)
        {
            Vector2 velocity = point.currentPos - point.pastPos;
            Vector2 projected = Vector2.Dot(direction, velocity) * direction;
            Vector2 finalVelocity = Vector2.Lerp(velocity, projected, adjustment);
            point.pastPos = point.currentPos - finalVelocity;
        }*/
    }
}

[System.Serializable]
public class Point
{
    public Vector2 currentPos;
    public Vector2 pastPos;
    public bool isLocked;

    public Point(Vector2 c, bool i)
    {
        currentPos = c;
        pastPos = c;
        isLocked = i;
    }
}

[System.Serializable]
public class Line
{
    public int2 pointIndexes;
    public float length;

    public Line(int2 p, float l)
    {
        pointIndexes = p;
        length = l;
    }
}

[System.Serializable]
public class WrapPoint
{
    public Vector2 pos;
    public int index;
    public float remainder;
    public float side;   // which way the rope bends around this point when it was created (0 = unknown)

    public WrapPoint(Vector2 p, int i, float r)
    {
        pos = p;
        index = i;
        remainder = r;
    }
}
