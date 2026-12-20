using System.Collections;
using System.Collections.Generic;
using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(fileName = "Data", menuName = "ScriptableObjects/PlayerData", order = 1)]
public class PlayerData : ScriptableObject
{
    // This script contains all the info to control the player
	// This script is a child of scriptable object, which is a premade unity script that basically allows this script to keep all of its info
	// in its own file location outside of the player
	
	[Header("Run")]
	public float moveSpeed;
	public float velPower;

	[Header("Jump")]
	public float jumpForce;
	public Vector2 wallJumpForce;
	[Range(0f, 1)] public float jumpCutMultiplier;
	[Space(5)]
	public int coyoteTime;
	public int wallCoyoteTime;
	public int jumpBufferTime;
	public int lateralBufferTime;
	public int jumpDelayTime;
	[Space(5)]
	public float gravityScale;
	public float fallGravityMultiplier;
	public float maxFallSpeed;
	public float fastFallMultiplier;
	[Space(5)]
	public float wallSlideGravityMultiplier;
	public float startWallSlideSpeed;
	public float maxWallSlideSpeed;
	
	[Header("Checks")]
	public Vector2 groundCheckPoint;
	public Vector2 groundCheckSize;
	public LayerMask groundLayer;
	[Space(5)]
	public List<Vector2> leftCheckPoints;
	public List<Vector2> rightCheckPoints;
	public Vector2 wallCheckSize;
	public LayerMask wallLayer;
	[Space(5)]
	public Vector2 ceilingCheckPoint;
	public Vector2 ceilingCheckSize;
	public LayerMask ceilingLayer;

	[Header("Grapple")]
	public GameObject grapplePrefab;
	public float grappleRange;
	public float minLineLength;
	[Space(5)]
	public float pullSpeed;
	public float pullFreezeDuration;
	public AnimationCurve pullFreezeVelocity;
	public float reelSpeed;
	public float reelVelocityChangeDuration;
	public AnimationCurve reelVelocityChangeLerp;
	[Space(5)]
	public int releaseDelayTime;
	[Tooltip("Fixed frames after a grapple or pull before you can grapple or pull again")]
	public int grappleCooldownTime = 6;
	[Tooltip("If true, a grapple that misses does not use up your grapple charge")]
	public bool keepGrappleOnMiss = true;

	[Header("Freeze Frames (seconds, real time)")]
	public float grappleStartFreeze = 0.033f;
	public float grappleEndFreeze = 0.017f;
	public float pullStartFreeze = 0.05f;

	[Header("Momentum Modifiers")]
	[Tooltip("Off = the original accelerations. On = speed from pulls, releases, grapple jumps and springs fades more slowly")]
	public bool useMomentumModifiers = false;
	[Tooltip("How long the pull momentum lasts unless you hit something")]
	public float pullMomentumDuration = 2f;
	[Tooltip("Exponential decay rate of the pull momentum. Higher = fades faster")]
	public float pullMomentumDecay = 2.5f;
	[Tooltip("Speed multiplier added when letting go of a swing at speed. 0 = original feel (was 0.1)")]
	public float grappleReleaseBoost = 0f;
	public float grappleReleaseMomentumDuration = 0.6f;
	public float grappleReleaseMomentumDecay = 4f;
	[Tooltip("Extra speed multiplier when you press jump to let go of the grapple")]
	public float grappleJumpBoost = 0.2f;
	[Tooltip("Upward velocity added by a grapple jump")]
	public float grappleJumpLift = 4f;
	[Tooltip("Fixed frames after letting go in which a jump still counts as a grapple jump")]
	public int grappleJumpWindow = 6;
	[Tooltip("Collisions whose normal faces against your velocity by more than this (0..1) cancel momentum")]
	public float momentumCancelDot = 0.5f;

	[Header("Swing Feel")]
	[Tooltip("Extra push along the swing direction when holding the way you are swinging. 0 = original feel (was 6)")]
	public float swingPumpForce = 0f;
	[Tooltip("Swing pump is scaled by this curve over how fast you swing relative to moveSpeed (0..2)")]
	public AnimationCurve swingPumpBySpeed = AnimationCurve.Linear(0f, 1f, 2f, 0.3f);

	[Header("Steering During Pull/Reel")]
	[Tooltip("How much you can steer sideways while being pulled or reeled")]
	public float pullSteerSpeed = 3f;
	[Tooltip("Max seconds a reel can last before it gives up (stops getting stuck on walls)")]
	public float maxReelTime = 2f;
	[Space(5)]
	public LayerMask grappleLayers;
	public LayerMask nonGrappleLayer;
	public LayerMask platformLayer;
	public LayerMask semiSolidLayer;
	public LayerMask crumblingPlatformLayer;
	public LayerMask pitonLayer;
	public LayerMask flingerLayer;
	public LayerMask spinnerLayer;
	public LayerMask bouncerLayer;
	
	[Header("Checkpoint")]
	public Vector2 checkpointCheckSize;
	public LayerMask checkpointLayer;

	[Header("Hazards")]
	public Vector2 hazardCheckSize;
	public LayerMask hazardLayer;

	[Header("Orbs")]
	public Vector2 orbCheckSize;
	public LayerMask orbLayer;

	[Header("Springs")]
	public Vector2 crystalCheckSize;
	public LayerMask crystalLayer;

	[Header("Springs")]
	public Vector2 springCheckSize;
	public LayerMask springLayer;
	public int springForce;

	[Header("Piton")]
	public float hangTime;
	
	[Header("Flinger")]
	public float flingerLaunchForce;

	[Header("Effects")]
	public float ghostDuplicateDelay;
	public GameObject ghostPrefab;
	public GameObject groundEffectPrefab;
	public GameObject gunShotEffectPrefab;

	[Header("Accelerations and Decelerations")]
	public List<AccelInfo> accels;
}

[System.Serializable]
public class AccelInfo
{
	public string type;
	public bool constant;
	public float accel;
	[HideIf("constant")] [AllowNesting] public AnimationCurve accelCurve;
	public float decel;
	[HideIf("constant")] [AllowNesting] public AnimationCurve decelCurve;
	[HideIf("constant")] [AllowNesting] public float time;
}