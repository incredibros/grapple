using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(DistanceJoint2D))]
public class PlayerMovement : PlayerSystem
{
    // This system script controls all the physics of the player, including swinging, but doesn't render the rope here
	
	Rigidbody2D rb;
	DistanceJoint2D joint;

    PlayerStates state = new PlayerStates();
	Timers timer = new Timers();

	Vector2 moveInput;
	Vector2 mouseDirection;

	[HideInInspector] public Vector2 grapplePoint;
	[HideInInspector] public float grappleRadius;

	int grapples;
	Grappleable grappledObject;

	CrumblingPlatform grappledCrumbling;   // set when grappled to a crumbling platform so we can let go when it breaks

	// Pointer is stored raw so the aim direction is recalculated at the moment you click,
	// instead of using a direction that was calculated before the player moved
	Vector2 pointerScreenPos;
	bool pointerIsDirectional;
	Camera cam;

	// Momentum modifiers (pull, grapple release, grapple jump). See MovementModifier.cs
	readonly List<MovementModifier> modifiers = new List<MovementModifier>();
	Vector2 lastVelocity;
	bool pendingRelease;   // grapple button was let go during the release delay; release as soon as it ends

	Vector2 pitonStartPos;
	float pitonZipTimer;
	float pitonZipDuration;

	// Override calls this awake function instead of the awake function from the parent
	// base.Awake still makes sure to call the parent's awake function
	protected override void Awake()
	{
		base.Awake();

        rb = GetComponent<Rigidbody2D>();
		joint = GetComponent<DistanceJoint2D>();
	}

	void Start()
	{
		cam = Camera.main;
	}

	void FixedUpdate()
	{
		// Recorded even while frozen in a pull, so breakable walls and bounce blocks know the impact speed
		lastVelocity = rb.velocity;
		if (state.isDead || state.isFrozen || MainMenu.GameIsPaused) return;

		Timers();
		UpdateModifiers();
		if (pendingRelease && timer.grappleReleaseDelay <= 0)
			ReleaseGrapple();
		LateralMovement();
		SwingPump();
		Gravity();
	}
	
	void Update()
	{
		if (state.isDead || state.isFrozen || MainMenu.GameIsPaused) return;

		Checks();

		if (timer.jumpBuffer > 0 && timer.jumpDelay <= 0 && !state.isJumping)
		 	OnJumpInput();

		if (state.isGrappled)
			OnGrapple();
	}

	#region Timers
	void Timers()
	{
		// coyote keeps state active for a time after leaving it
		// buffer keeps input active for a time after pressing it
		// delay prevents action for a time after activating it
		// time is just a normal timer for animation purposes
		
		timer.coyote--;
		timer.wallCoyote[0]--;
		timer.wallCoyote[1]--;
		timer.jumpBuffer--;
		timer.lateralBuffer[0]--;
		timer.lateralBuffer[1]--;
		timer.jumpDelay--;
		timer.grappleReleaseDelay--;
		timer.grappleCooldown--;
		timer.grappleJumpWindow--;
		timer.accelTime += Time.fixedDeltaTime;
	}

	void ResetTimers(bool coyotes = true, bool buffers = true, bool delays = true, bool times = true)
	{
		if (coyotes)
		{
			timer.coyote = 0;
			timer.wallCoyote[0] = 0;
			timer.wallCoyote[1] = 0;
		}
		if (buffers)
		{
			timer.jumpBuffer = 0;
			timer.lateralBuffer[0] = 0;
			timer.lateralBuffer[1] = 0;
		}
		if (delays)
		{
			timer.jumpDelay = 0;
			timer.grappleReleaseDelay = 0;
			timer.grappleCooldown = 0;
			timer.grappleJumpWindow = 0;
		}
		if (times)
		{
			timer.accelTime = 0f;
		}
	}
	#endregion

	#region Checks
	void Checks()
	{
		if (Physics2D.OverlapBox(player.data.groundCheckPoint + (Vector2) transform.position, player.data.groundCheckSize, 0f, player.data.groundLayer) && Mathf.Abs(rb.velocity.y) <= 0.001f)
		{
			timer.coyote = player.data.coyoteTime;
			state.onGround = player.tempData.OnGround = true;
			if (grapples == 0 && !state.isGrappled)
				grapples++;
			
			RaycastHit2D hit;
			if(hit = Physics2D.Raycast(transform.position, Vector2.down, 0.6f, player.data.crumblingPlatformLayer))
			{
				CrumblingPlatform crumblingPlatform = hit.collider.GetComponent<CrumblingPlatform>();
				crumblingPlatform.player = player;
				crumblingPlatform.ActivateCrumbling();
			}
		}
		else
			state.onGround = player.tempData.OnGround = false;
		
		if (rb.velocity.y < -0.001f && !state.isHanging)
		{
			state.isFalling = true;
			if (moveInput.y == -1)
			 	state.isFastFalling = true;
		}
		else
		{
			state.isFalling = false;
			state.isFastFalling = false;
		}

		if (moveInput.x <= -1)
			timer.lateralBuffer[0] = player.data.lateralBufferTime;
		if (moveInput.x >= 1)
			timer.lateralBuffer[1] = player.data.lateralBufferTime;
		
		state.onWall = new bool2(CheckForWalls(-1), CheckForWalls(1));
		state.isClinging = (state.onWall[0] && timer.lateralBuffer[0] > 0f) || (state.onWall[1] && timer.lateralBuffer[1] > 0f);

		if (state.onWall[0])
			timer.wallCoyote[0] = player.data.wallCoyoteTime;
		if (state.onWall[1])
			timer.wallCoyote[1] = player.data.wallCoyoteTime;
		
		if (state.isClinging && state.isFalling && !state.isHanging)
		{
			if (!state.isSliding)
				rb.velocity = new Vector2(rb.velocity.x, Mathf.Max(rb.velocity.y, -player.data.maxWallSlideSpeed));
			state.isSliding = true;
		}
		else
			state.isSliding = false;
	}

	bool CheckForWalls(int dir)
	{
		//if (Mathf.Abs(rb.velocity.x) > 0.001f) return false;
		
		int wallsDetected = 0;
		bool2 outerWalls = false;
		int index = 0;
		foreach (Vector2 pos in dir == 1 ? player.data.rightCheckPoints : player.data.leftCheckPoints)
		{
			bool detected = Physics2D.OverlapBox(pos + (Vector2) transform.position, player.data.wallCheckSize, 0f, player.data.wallLayer);
			wallsDetected += detected ? 1 : 0;
			outerWalls = new bool2(index == 0 && detected || outerWalls.x, index == 3 && detected || outerWalls.y);
			index++;
		}
		return wallsDetected >= 3 || outerWalls.Equals(true);
	}
	#endregion

	#region Lateral Movement
	void OnXYInput(Vector2 input)
    {
        moveInput = Vector2Int.RoundToInt(input);
    }

	void LateralMovement()
	{
		float targetSpeed = moveInput.x * player.data.moveSpeed;
		float speedDif = targetSpeed - rb.velocity.x;
		float accelRate = FindAcceleration(Mathf.Abs(targetSpeed) > 0.01f);

		// Momentum: while a modifier is active and you are going faster than your run speed
		// (and not steering against it), the run acceleration pulls you back down more gently
		float momentum = MomentumStrength();
		bool overSpeed = Mathf.Abs(rb.velocity.x) > Mathf.Abs(targetSpeed);
		bool steeringAgainst = Mathf.Abs(targetSpeed) > 0.01f && Mathf.Sign(targetSpeed) != Mathf.Sign(rb.velocity.x);
		if (momentum > 0f && overSpeed && !steeringAgainst)
			accelRate *= 1f - momentum;

		float movement = Mathf.Pow(Mathf.Abs(speedDif) * accelRate, player.data.velPower) * Mathf.Sign(speedDif);
		rb.AddForce(movement * Vector2.right);
	}

	float FindAcceleration(bool accel)
	{
		// Swing(2) -> WallJump(3) -> Pull(4) -> Ground(0) -> Air(1)

		if ((state.isWallJumping.x || state.isWallJumping.y) && timer.accelTime >= player.data.accels[3].time)
        	state.isWallJumping = false;
		if (state.isPulling && timer.accelTime >= player.data.accels[4].time)
			state.isPulling = false;
		
		int type = state.isHanging ? 2 : !state.isWallJumping.Equals(false) ? 3 : state.isPulling ? 4 : state.onGround ? 0 : 1;
		float value = accel ? player.data.accels[type].accel : player.data.accels[type].decel;
		if (!player.data.accels[type].constant)
			value *= accel ? player.data.accels[type].accelCurve.Evaluate(timer.accelTime / player.data.accels[type].time)
				: player.data.accels[type].decelCurve.Evaluate(timer.accelTime / player.data.accels[type].time);
		return value;
	}
	#endregion

	#region Momentum Modifiers
	public void AddModifier(MovementModifier modifier)
	{
		if (!player.data.useMomentumModifiers) return;

		// Only one of each kind at a time: a new one replaces the old one
		modifiers.RemoveAll(m => m.name == modifier.name);
		modifiers.Add(modifier);
	}

	void UpdateModifiers()
	{
		for (int i = modifiers.Count - 1; i >= 0; i--)
		{
			modifiers[i].elapsed += Time.fixedDeltaTime;
			if (modifiers[i].Finished)
				modifiers.RemoveAt(i);
		}
	}

	float MomentumStrength()
	{
		if (!player.data.useMomentumModifiers) return 0f;

		float total = 0f;
		foreach (MovementModifier m in modifiers)
			total += m.Current;
		return Mathf.Clamp01(total);
	}

	void CancelModifiersOnCollision()
	{
		modifiers.RemoveAll(m => m.cancelOnCollision);
	}

	void OnCollisionEnter2D(Collision2D collision)
	{
		if (state.isDead) return;
		if (HandleBreakableWall(collision)) return;
		if (HandleBounceBlock(collision)) return;

		if (modifiers.Count == 0) return;

		// Only a head-on hit cancels momentum. Landing while moving sideways keeps it
		Vector2 velocity = lastVelocity;   // velocity before the physics step resolved this hit
		if (velocity.sqrMagnitude < 0.0001f) return;
		Vector2 normal = collision.GetContact(0).normal;
		if (Vector2.Dot(normal, velocity.normalized) < -player.data.momentumCancelDot)
			CancelModifiersOnCollision();
	}
	#endregion

	#region Bounce Blocks and Breakable Walls
	bool HandleBreakableWall(Collision2D collision)
	{
		BreakableWall wall = collision.collider.GetComponentInParent<BreakableWall>();
		if (wall == null || wall.IsBroken) return false;

		Vector2 normal = collision.GetContact(0).normal;           // points from the wall to the player
		float impactSpeed = Vector2.Dot(lastVelocity, -normal);    // speed going into the wall
		if (impactSpeed < wall.requiredSpeed) return false;

		wall.Break();
		rb.velocity = lastVelocity * wall.speedKept;                // keep going through the hole
		return true;
	}

	bool HandleBounceBlock(Collision2D collision)
	{
		BounceBlock block = collision.collider.GetComponentInParent<BounceBlock>();
		if (block == null) return false;

		Vector2 normal = collision.GetContact(0).normal;
		float impactSpeed = Vector2.Dot(lastVelocity, -normal);
		if (impactSpeed < block.minImpactSpeed) return false;

		if (state.isGrappled)
			ReleaseGrapple(true);
		if (state.isFrozen || state.isReeling)
			OnPullButtonUp();

		Vector2 along = (lastVelocity - Vector2.Dot(lastVelocity, normal) * normal) * block.keepAlongFace;
		rb.velocity = normal * block.force + along;

		state.isJumping = false;
		state.isWallJumping = false;
		timer.accelTime = 0f;
		if (block.refillGrapple && grapples == 0)
			grapples = 1;
		if (Mathf.Abs(normal.x) > 0.1f)
			AddModifier(new MovementModifier("Bounce", 1f, player.data.pullMomentumDuration, player.data.pullMomentumDecay));
		HitStop.Freeze(block.freeze);
		return true;
	}
	#endregion

	#region Swing
	void SwingPump()
	{
		// Makes swinging feel fluid: holding the direction you are already swinging adds a push along the swing,
		// strongest at low speed and fading at high speed so it never runs away
		if (!state.isHanging || Mathf.Abs(moveInput.x) < 0.01f) return;

		Vector2 toAnchor = (grapplePoint - (Vector2) transform.position).normalized;
		Vector2 tangent = new Vector2(toAnchor.y, -toAnchor.x);           // perpendicular to the rope
		if (Vector2.Dot(tangent, Vector2.right * moveInput.x) < 0f)
			tangent = -tangent;

		float speedRatio = rb.velocity.magnitude / Mathf.Max(player.data.moveSpeed, 0.01f);
		float force = player.data.swingPumpForce * player.data.swingPumpBySpeed.Evaluate(speedRatio);
		rb.AddForce(tangent * force);
	}
	#endregion

	#region Gravity
	void Gravity()
	{
		if (state.isFalling && !state.isHanging)
		{
			rb.gravityScale = player.data.gravityScale * (!state.isSliding ? player.data.fallGravityMultiplier : player.data.wallSlideGravityMultiplier);
			rb.gravityScale *= state.isFastFalling ? player.data.fastFallMultiplier : 1;
			rb.velocity = new Vector2(rb.velocity.x, Mathf.Max(rb.velocity.y, !state.isSliding ? -player.data.maxFallSpeed : -player.data.maxWallSlideSpeed));
			state.isJumping = false;
		}
		else
			rb.gravityScale = player.data.gravityScale;
	}
	#endregion

    #region Jump
	void OnJumpButtonDown()
    {
		// Grapple jump: pressing jump while swinging lets go with a speed boost
		if (state.isGrappled && !state.isFrozen && !state.onGround)
		{
			ReleaseGrapple(true);
			ApplyGrappleJump();
			return;
		}
		// Pressing jump just after letting go still counts
		if (timer.grappleJumpWindow > 0 && !state.onGround && timer.coyote <= 0)
		{
			timer.grappleJumpWindow = 0;
			ApplyGrappleJump();
			return;
		}

        timer.jumpBuffer = player.data.jumpBufferTime;
    }

	void ApplyGrappleJump()
	{
		Vector2 v = rb.velocity * (1f + player.data.grappleJumpBoost);
		v.y = Mathf.Max(v.y, 0f) + player.data.grappleJumpLift;
		rb.velocity = v;
		state.isJumping = true;
		AddModifier(new MovementModifier("GrappleJump", 1f, player.data.pullMomentumDuration, player.data.pullMomentumDecay));
	}

	void OnJumpInput()
	{
		if (timer.coyote > 0)
			OnJump(0);
		else if (timer.wallCoyote[0] > 0 || timer.wallCoyote[1] > 0)
			OnJump(timer.wallCoyote[0] >= timer.wallCoyote[1] ? -1 : 1);
	}

	void OnJump(int dir)
	{
		if (dir == 0)
			rb.velocity = new Vector2(rb.velocity.x, player.data.jumpForce);
		else
			rb.velocity = new Vector2(player.data.wallJumpForce.x * -dir, player.data.wallJumpForce.y);

		ResetTimers(true, true, false, false);
		timer.jumpDelay = player.data.jumpDelayTime;
		timer.jumpBuffer = 0;
		
		state.isJumping = true;
		state.isWallJumping = new bool2(dir == -1, dir == 1);
		
		timer.accelTime = dir != 0 ? 0f : timer.accelTime;
		state.isPulling = dir != 0 ? false : state.isPulling;
	}

	void OnJumpButtonUp()
	{
		if (state.isJumping && !state.isFalling)
		 	rb.AddForce(rb.velocity.y * (1 - player.data.jumpCutMultiplier) * Vector2.down, ForceMode2D.Impulse); 
		state.isJumping = false;
	}
	#endregion

	#region Grapple
	void OnPointerMove(Vector2 pos, bool directional)
	{
		if (directional && pos.sqrMagnitude < 0.01f) return;
		pointerScreenPos = pos;
		pointerIsDirectional = directional;
		UpdateAimDirection();
	}

	void UpdateAimDirection()
	{
		if (pointerIsDirectional)
		{
			if (pointerScreenPos.sqrMagnitude >= 0.01f)
				mouseDirection = pointerScreenPos.normalized;
			return;
		}
		if (cam == null) cam = Camera.main;
		if (cam == null) return;
		Vector2 mousePos = cam.ScreenToWorldPoint(pointerScreenPos);
		Vector2 dir = mousePos - (Vector2) transform.position;
		if (dir.sqrMagnitude > 0.0001f)
			mouseDirection = dir.normalized;
	}

	void OnGrappleButtonDown()
	{
		if (grapples == 0 || timer.grappleCooldown > 0 || state.isGrappled || state.isFrozen)
			return;

		// Recalculate aim now: the mouse may not have moved while the player did
		UpdateAimDirection();
		
		Vector2 nudge = mouseDirection * -0.01f;
		RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, mouseDirection, player.data.grappleRange, player.data.grappleLayers);
		
		int hitIndex = -1;
		Vector2 hitPoint = Vector2.zero;
		grappledObject = null;
		for (int i = 0; i < hits.Length; i++)
		{
			// Ignore anything we start inside of (distance 0) so we don't hook onto a wall we are touching from inside
			if (hits[i].distance <= 0f) continue;

			Grappleable candidate = hits[i].collider.GetComponent<Grappleable>();
			if (candidate == null) candidate = hits[i].collider.GetComponentInParent<Grappleable>();
			if (candidate == null) continue;   // on a grapple layer but not set up as grappleable
			
			if (candidate.type == GrappleableTypes.SemiSolid && mouseDirection.y >= 0)
				continue;

			// Non grappleable surfaces block the grapple instead of being hooked
			if (candidate.type == GrappleableTypes.NonGrappleable || candidate.type == GrappleableTypes.None)
				break;
			
			grappledObject = candidate;
			hitIndex = i;
			hitPoint = hits[i].point;
			break;

			/* int layer = hits[i].collider.transform.gameObject.layer;

			if (OnLayer(layer, player.data.nonGrappleLayer))
			{
				grappledObject = GrappleableObjects.NonGrappleable;
				hitIndex = i;
				break;
			}
			else if (OnLayer(layer, player.data.platformLayer))
			{
				grappledObject = GrappleableObjects.Platform;
				hitIndex = i;
				break;
			}
			else if (OnLayer(layer, player.data.semiSolidLayer))
			{
				if (mouseDirection.y >= 0)
					continue;
				else
				{
					grappledObject = GrappleableObjects.SemiSolid;
					hitIndex = i;
					break;
				}
			}
			else
			{
				int parentLayer = hits[i].collider.transform.parent.gameObject.layer;
				
				if (OnLayer(parentLayer, player.data.crumblingPlatformLayer))
					grappledObject = GrappleableObjects.CrumblingPlatform;
				else if (OnLayer(parentLayer, player.data.pitonLayer))
					grappledObject = GrappleableObjects.Piton;
				else if (OnLayer(parentLayer, player.data.flingerLayer))
					grappledObject = GrappleableObjects.Flinger;
				else
					grappledObject = GrappleableObjects.Peg;
				
				hitIndex = i;
				break;
			} */
		}
		
		if (grappledObject == null)
		{
			// Shoot grapple and retract
			if (!player.data.keepGrappleOnMiss)
				grapples--;
			timer.grappleCooldown = player.data.grappleCooldownTime;
			return;
		}
		grapples--;

		grappledCrumbling = null;
		if (grappledObject.type == GrappleableTypes.CrumblingPlatform)
		{
			CrumblingPlatform crumblingPlatform = hits[hitIndex].collider.GetComponentInParent<CrumblingPlatform>();
			if (crumblingPlatform != null)
			{
				crumblingPlatform.player = player;
				crumblingPlatform.ActivateCrumbling();
				grappledCrumbling = crumblingPlatform;
			}
		}
		
		if (grappledObject.clampGrapple)
		{
			Vector2 center = grappledObject.transform.position;
			Vector2 min = grappledObject.minGrappleBounds;
			Vector2 max = grappledObject.maxGrappleBounds;
			hitPoint = new Vector2(
				Mathf.Clamp(hitPoint.x, center.x + min.x, center.x + max.x),
				Mathf.Clamp(hitPoint.y, center.y + min.y, center.y + max.y)
			);
		}

		state.isGrappled = true;
		pendingRelease = false;
		joint.enabled = true;
		timer.grappleReleaseDelay = player.data.releaseDelayTime;
		timer.grappleCooldown = player.data.grappleCooldownTime;
		HitStop.Freeze(player.data.grappleStartFreeze);

		joint.connectedAnchor = grapplePoint = nudge + hitPoint;
		joint.distance = grappleRadius = Vector2.Distance(transform.position, grapplePoint);

		player.events.OnGrapple?.Invoke(grapplePoint);
	}

	/* bool OnLayer(int layer, LayerMask comparedLayer)
	{
		return (comparedLayer.value & (1 << layer)) != 0;
	} */

	void OnGrapple()
	{
		if (Vector2.Distance(transform.position, grapplePoint) >= grappleRadius - 0.1f && !state.onGround)
			state.isHanging = true;
		else
			state.isHanging = false;
	}

	void OnGrappleButtonUp()
	{
		if (!state.isGrappled) return;

		// Released too early: remember it and release when the delay ends (see FixedUpdate).
		// Before, the rope was detached here but the joint stayed on, which made the player go crazy
		if (timer.grappleReleaseDelay > 0)
		{
			pendingRelease = true;
			return;
		}
		ReleaseGrapple();
	}

	void ReleaseGrapple(bool fromJump = false)
	{
		pendingRelease = false;
		if (!state.isGrappled) return;

		bool wasSwinging = state.isHanging;

		grappledObject = null;
		grappledCrumbling = null;
		state.isGrappled = false;
		state.isHanging = false;
		joint.enabled = false;
		timer.grappleCooldown = player.data.grappleCooldownTime;
		timer.grappleJumpWindow = fromJump ? 0 : player.data.grappleJumpWindow;

		// Letting go of a swing keeps (and slightly boosts) your speed for a moment
		if (wasSwinging && !fromJump)
		{
			rb.velocity *= 1f + player.data.grappleReleaseBoost;
			AddModifier(new MovementModifier("GrappleRelease", 1f, player.data.grappleReleaseMomentumDuration, player.data.grappleReleaseMomentumDecay));
		}
		if (wasSwinging)
			HitStop.Freeze(player.data.grappleEndFreeze);

		player.events.OnGrappleRelease?.Invoke();
	}

	// A grappled object (like a crumbling platform) disappeared
	void OnReleaseGrapplePoint(GameObject obj)
	{
		if (!state.isGrappled || grappledCrumbling == null || grappledCrumbling.gameObject != obj) return;
		ReleaseGrapple();
	}

	void OnChangeAnchorPoint(Vector2 point, bool shorten)
	{
		grappleRadius += Vector2.Distance(grapplePoint, point) * (shorten ? -1f : 1f);
		joint.connectedAnchor = grapplePoint = point;
		joint.distance = grappleRadius;
	}
	#endregion

	#region Pull/Reel
	void OnPullButtonDown()
	{
		if (state.isFrozen) return;
		if (!state.isGrappled)
		{
			player.events.OnGrappleButtonDown?.Invoke();
			if (!state.isGrappled) return;
		}
		
		state.isHanging = false;
		state.isJumping = false;
		state.isWallJumping = false;
		timer.accelTime = 0f;
		timer.grappleReleaseDelay = 0;
		pendingRelease = false;

		HitStop.Freeze(player.data.pullStartFreeze);
		
		if (grappledObject.pullType == PullTypes.Boost)
		{
			state.isPulling = true;
		}
		else if (grappledObject.pullType == PullTypes.Reel)
		{
			state.isReeling = true;
		}

		StartCoroutine(MovementForPulling());
		player.events.OnPull?.Invoke();
		
		/*if (activePiton != null)
		{
			state.isReeling = true;
			pitonStartPos = transform.position;
        	pitonZipTimer = 0f;
			float distance = Vector2.Distance(pitonStartPos, grapplePoint);
			pitonZipDuration = distance > 0.01f ? distance / activePiton.zipSpeed : 0.1f;
		}
		else
		{
			
		}*/
	}

	IEnumerator MovementForPulling()
	{
		state.isFrozen = true;
		
		state.isGrappled = false;
		state.isHanging = false;
		joint.enabled = false;
		
		ResetTimers(true, true, true, false);

		rb.gravityScale = 0;

		float freezeTimer = 0f;
		
		if (grappledObject.pullType == PullTypes.Boost)
		{
			rb.velocity = (grapplePoint - (Vector2) transform.position).normalized * player.data.pullSpeed;
			Vector2 startingVelocity = rb.velocity;
			
			while (freezeTimer < player.data.pullFreezeDuration)
			{
				rb.velocity = startingVelocity * player.data.pullFreezeVelocity.Evaluate(freezeTimer / player.data.pullFreezeDuration)
					+ PullSteer(startingVelocity);
				freezeTimer += Time.fixedDeltaTime;
				yield return new WaitForFixedUpdate();
			}

			rb.velocity = startingVelocity + PullSteer(startingVelocity);
			// Keep the pull's speed for a while (fading exponentially) unless you hit something
			AddModifier(new MovementModifier("Pull", 1f, player.data.pullMomentumDuration, player.data.pullMomentumDecay));
			timer.grappleCooldown = player.data.grappleCooldownTime;
		}
		else if (grappledObject.pullType == PullTypes.Reel)
		{
			Vector2 startingVelocity = rb.velocity;
			float distance = Vector2.Distance(transform.position, grapplePoint);
			while (distance > Mathf.Max(rb.velocity.magnitude * Time.fixedDeltaTime, 0.05f) && freezeTimer < player.data.maxReelTime)
			{
				Vector2 reelVelocity = (grapplePoint - (Vector2) transform.position).normalized * player.data.reelSpeed;
				if (freezeTimer <= player.data.reelVelocityChangeDuration)
					rb.velocity = Vector2.Lerp(startingVelocity, reelVelocity, player.data.reelVelocityChangeLerp.Evaluate(freezeTimer / player.data.reelVelocityChangeDuration));
				else
					rb.velocity = reelVelocity;
				rb.velocity += PullSteer(reelVelocity);
				distance = Vector2.Distance(transform.position, grapplePoint);
				freezeTimer += Time.fixedDeltaTime;
				yield return new WaitForFixedUpdate();
			}

			// Snap to the point only if we actually reached it (not if the reel timed out against a wall)
			if (distance <= 0.5f)
				rb.position = grapplePoint;

			if (grappledObject.boostDirection == Vector2.zero)
			{
				rb.velocity = Vector2.zero;
				freezeTimer = 0f;

				while (freezeTimer < player.data.hangTime)
				{
					freezeTimer += Time.deltaTime;
					yield return null;
				}
			}
			else
			{
				rb.velocity = grappledObject.boostDirection * player.data.flingerLaunchForce;
				AddModifier(new MovementModifier("Pull", 1f, player.data.pullMomentumDuration, player.data.pullMomentumDecay));
			}

			grapples++;
			state.isReeling = false;
		}

		grappledObject = null;
		state.isFrozen = false;
	}

	// Lets you nudge yourself sideways during a pull or reel. Only the part of your input that is
	// perpendicular to the pull direction is used, so you can't speed up or cancel the pull with it
	Vector2 PullSteer(Vector2 pullVelocity)
	{
		if (moveInput.sqrMagnitude < 0.01f || pullVelocity.sqrMagnitude < 0.0001f) return Vector2.zero;
		Vector2 dir = pullVelocity.normalized;
		Vector2 input = moveInput.normalized;
		Vector2 perpendicular = input - Vector2.Dot(input, dir) * dir;
		return perpendicular * player.data.pullSteerSpeed;
	}

	void OnPullButtonUp()
	{
		if (!state.isFrozen && !state.isReeling) return;
		StopAllCoroutines();
		state.isReeling = false;
		state.isFrozen = false;
		grappledObject = null;
		rb.gravityScale = player.data.gravityScale;
	}
	#endregion

	#region Death
	void OnDeath()
	{
		if (state.isDead) return;   // hazards fire every frame you touch them; only count one death
		state.isDead = player.tempData.IsDead = true;

		ResetTimers();
		rb.gravityScale = 0;

		StopAllCoroutines();

		modifiers.Clear();
		if (state.isGrappled)
		{
			ReleaseGrapple(true);
		}

		player.tempData.TotalDeaths++;

		rb.bodyType = RigidbodyType2D.Static;
	}

	void OnTeleport(Vector2 position)
	{
		StopAllCoroutines();
		if (state.isGrappled)
			ReleaseGrapple(true);
		state.isFrozen = false;
		state.isReeling = false;
		state.isPulling = false;
		state.isHanging = false;
		state.isJumping = false;
		modifiers.Clear();
		ResetTimers();
		grappledObject = null;

		rb.gravityScale = player.data.gravityScale;
		rb.velocity = Vector2.zero;
		rb.position = position;
		transform.position = position;
		grapples = 1;
		player.tempData.LastCheckpoint = position;
	}

	void OnRespawn()
	{
		state.isDead = player.tempData.IsDead = false;
		state.isFrozen = false;

		rb.bodyType = RigidbodyType2D.Dynamic;
	}
	#endregion

	#region Orbs
	void OnOrbPickUp(GameObject orb)
	{
		if (grapples != 0) return;
		grapples = 1;
		orb.GetComponent<Orb>().OnPickUp(this.transform);
	}
	#endregion

	#region Crystal
	void OnCrystalPickUp(GameObject crystal)
	{
		crystal.GetComponent<Crystal>().OnCrystalPickUp(this.gameObject);
	}
	#endregion

	#region Spring
	void OnSpringActivated(GameObject springObject)
	{
		Spring spring = springObject != null ? springObject.GetComponentInParent<Spring>() : null;
		if (spring != null && !spring.TryFire()) return;

		if (state.isGrappled)
			ReleaseGrapple(true);

		state.isHanging = false;
		state.isJumping = false;
		state.isWallJumping = false;
		state.isPulling = false;
		timer.accelTime = 0f;

		if (spring == null)
		{
			// Old behaviour: straight up
			rb.velocity = new Vector2(rb.velocity.x, player.data.springForce);
			if (grapples == 0)
				grapples = 1;	// floor springs give the grapple back, like landing
			return;
		}

		Vector2 dir = spring.Direction;
		float force = spring.force > 0f ? spring.force : player.data.springForce;
		Vector2 kept = spring.keepPerpendicularSpeed ? rb.velocity - Vector2.Dot(rb.velocity, dir) * dir : Vector2.zero;
		rb.velocity = dir * force + kept;

		if (spring.refillGrapple && grapples == 0)
			grapples = 1;
		// Sideways springs need momentum or run deceleration kills the launch instantly
		if (Mathf.Abs(dir.x) > 0.1f)
			AddModifier(new MovementModifier("Spring", 1f, player.data.pullMomentumDuration, player.data.pullMomentumDecay));
	}
	#endregion

    #region Events
	void OnEnable()
    {
        player.events.OnXYInput += OnXYInput;
        player.events.OnJumpButtonDown += OnJumpButtonDown;
        player.events.OnJumpButtonUp += OnJumpButtonUp;
		player.events.OnPointerMove += OnPointerMove;
        player.events.OnGrappleButtonDown += OnGrappleButtonDown;
        player.events.OnGrappleButtonUp += OnGrappleButtonUp;
		player.events.OnPullButtonDown += OnPullButtonDown;
		player.events.OnPullButtonUp += OnPullButtonUp;
		player.events.OnChangeAnchorPoint += OnChangeAnchorPoint;
		player.events.OnDeath += OnDeath;
		player.events.OnRespawn += OnRespawn;
		player.events.OnTeleport += OnTeleport;
		player.events.OnOrbPickUp += OnOrbPickUp;
		player.events.OnCrystalPickUp += OnCrystalPickUp;
		player.events.OnSpringActivated += OnSpringActivated;
		player.events.ReleaseGrapplePoint += OnReleaseGrapplePoint;
    }

    void OnDisable()
    {
        player.events.OnXYInput -= OnXYInput;
        player.events.OnJumpButtonDown -= OnJumpButtonDown;
        player.events.OnJumpButtonUp -= OnJumpButtonUp;
		player.events.OnPointerMove -= OnPointerMove;
        player.events.OnGrappleButtonDown -= OnGrappleButtonDown;
        player.events.OnGrappleButtonUp -= OnGrappleButtonUp;
		player.events.OnPullButtonDown -= OnPullButtonDown;
		player.events.OnPullButtonUp -= OnPullButtonUp;
		player.events.OnChangeAnchorPoint -= OnChangeAnchorPoint;
		player.events.OnDeath -= OnDeath;
		player.events.OnRespawn -= OnRespawn;
		player.events.OnTeleport -= OnTeleport;
		player.events.OnOrbPickUp -= OnOrbPickUp;
		player.events.OnCrystalPickUp -= OnCrystalPickUp;
		player.events.OnSpringActivated -= OnSpringActivated;
		player.events.ReleaseGrapplePoint -= OnReleaseGrapplePoint;
    }
	#endregion
}

[System.Serializable]
public class PlayerStates
{
	public bool onGround;
	public bool2 onWall;
	public bool isFalling;
	public bool isFastFalling;
	public bool isClinging;
	public bool isSliding;
	public bool isJumping;
	public bool2 isWallJumping;
	public bool isGrappled;
	public bool isHanging;
	public bool isPulling;
	public bool isReeling;
	public bool isFrozen;
	public bool isDead;
}

public class Timers
{
	public int coyote;
	public int2 wallCoyote;
	public int jumpBuffer;
	public int2 lateralBuffer;
	public int jumpDelay;
	public int grappleReleaseDelay;
	public int grappleCooldown;
	public int grappleJumpWindow;
	public float accelTime;
}