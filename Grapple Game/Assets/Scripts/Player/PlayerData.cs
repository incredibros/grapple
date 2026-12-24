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

	[Header("Run")]
	[Tooltip("How fast you reach top speed and stop, in speed per second")]
	public float runAccel = 100f;
	[Tooltip("How fast you slow down to top speed while over it and holding that way")]
	public float runReduce = 40f;
	[Tooltip("Used instead of Run Accel when you turn around")]
	public float turnAccel = 150f;
	[Tooltip("Run Accel, Run Reduce and Turn Accel are multiplied by this in the air")]
	public float airMult = 1f;
	[Tooltip("Sideways speed added by a jump in the direction you hold. Wall jumps leave at moveSpeed + this")]
	public float jumpHBoost = 4f;
	[Tooltip("Fixed frames after a wall jump in which you keep moving away from the wall (50 = 1 second)")]
	public int wallJumpForceTime = 8;

	[Header("Momentum (after pulls and letting go of a swing)")]
	[Tooltip("How much of your speed in the pull's direction is added on top of the pull. 1 = all of it")]
	public float pullCarry = 1f;
	[Tooltip("How much of your sideways speed (across the pull) you keep")]
	public float pullPerpKeep = 0.5f;
	[Tooltip("Pulls can't make you faster than this")]
	public float maxCarrySpeed = 40f;
	[Tooltip("How much of the pull's speed is added, by how fast you already go the way you pull (1 = all of it)")]
	public AnimationCurve pullBoostBySpeed = new AnimationCurve(new Keyframe(0f, 1f, 0f, -0.04f), new Keyframe(40f, 0.25f, 0f, 0f));
	[Tooltip("How fast the extra speed fades in the air, in speed per second. With no direction held you slowly come to a stop")]
	public float carryAirDecel = 12f;
	[Tooltip("How fast it fades on the ground")]
	public float carryGroundDecel = 40f;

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
	[Tooltip("If your head clips the edge of a ceiling by up to this much, you are nudged around it. 0 = off")]
	public float cornerCorrection = 0.3f;
	[Space(5)]
	public float gravityScale;
	public float fallGravityMultiplier;
	[Tooltip("Gravity is multiplied by this at the top of a jump while you hold jump. 1 = off")]
	public float peakGravityMultiplier = 1f;
	[Tooltip("The top of a jump is when your up or down speed is below this")]
	public float peakSpeed = 4f;
	[Tooltip("Fastest normal fall")]
	public float maxFallSpeed;
	[Tooltip("Fastest fall while holding down")]
	public float maxFastFallSpeed = 25f;
	[Tooltip("How fast the limit moves between the two speeds above, in speed per second")]
	public float fastFallLimitChange = 30f;
	public float fastFallMultiplier;
	[Space(5)]
	public float wallSlideGravityMultiplier;
	[Tooltip("Slide speed limit when you grab a wall. It rises to the max below over Wall Slide Time")]
	public float startWallSlideSpeed;
	public float maxWallSlideSpeed;
	[Tooltip("Seconds of sliding until the limit reaches the max")]
	public float wallSlideTime = 1.2f;
	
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
	[Tooltip("Fixed frames after a missed grapple before you can grapple again")]
	public int grappleCooldownTime = 6;
	[Tooltip("Fixed frames after a grapple or pull that connected before you can grapple again (50 = 1 second)")]
	public int successCooldownTime = 15;
	[Tooltip("If true, a grapple that misses does not use up your grapple charge")]
	public bool keepGrappleOnMiss = true;

	[Header("Aim")]
	[Tooltip("If the aim misses, rays this many degrees to each side are tried too (closest to your aim wins)")]
	public float[] aimAssistAngles = { 2f, 4f, 6f };
	[Tooltip("A thick ray of this radius is also tried, so aiming just past a corner or edge still catches it")]
	public float aimAssistRadius = 0.4f;
	[Tooltip("Pegs, pitons and flingers within this many degrees of your aim are locked on to, before walls")]
	public float pegLockAngle = 10f;
	[Tooltip("Size of the white circle that shows where the grapple will go")]
	public float aimIndicatorSize = 0.22f;
	[Tooltip("Seconds for the player's edge to fade between its normal color and black (can't grapple)")]
	public float noGrappleFadeTime = 0.08f;

	[Header("Freeze Frames (seconds, real time)")]
	public float grappleStartFreeze = 0.033f;
	public float grappleEndFreeze = 0.017f;
	public float pullStartFreeze = 0.05f;

	[Header("Grapple Jump")]
	[Tooltip("Extra speed multiplier when you press jump to let go of the grapple")]
	public float grappleJumpBoost = 0.2f;
	[Tooltip("Upward velocity added by a grapple jump")]
	public float grappleJumpLift = 4f;
	[Tooltip("Fixed frames after letting go in which a jump still counts as a grapple jump")]
	public int grappleJumpWindow = 6;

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
	[Tooltip("Seconds between dash trail copies at run speed")]
	public float ghostDuplicateDelay;
	[Tooltip("Seconds between copies at Max Carry Speed. Between the two speeds it blends")]
	public float ghostFastDelay = 0.02f;
	[Tooltip("Most trail copies on screen at once")]
	public int ghostMaxCount = 30;
	public GameObject ghostPrefab;
	public GameObject groundEffectPrefab;
	public GameObject gunShotEffectPrefab;

	[Header("Accelerations and Decelerations")]
	[Tooltip("Running uses Run above. Only Swing, and the Pull curve for the dash trail, are still used here")]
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