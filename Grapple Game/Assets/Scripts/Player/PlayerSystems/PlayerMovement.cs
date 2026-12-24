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
	BoxCollider2D box;

    PlayerStates state = new PlayerStates();
	Timers timer = new Timers();

	Vector2 moveInput;
	Vector2 mouseDirection;

	public bool CarryingSpeed => state.isPulling;   // still moving with the extra speed of a pull or swing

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

	Vector2 lastVelocity;
	bool jumpHeld;
	Vector2 velocityBeforePull;
	float fallLimit;       // current fall speed limit, moves between the normal and fast fall speeds
	float slideTime;       // how long you have been sliding down a wall
	bool pendingRelease;   // grapple button was let go during the release delay; release as soon as it ends
	GameObject aimIndicator;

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
		box = GetComponent<BoxCollider2D>();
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
		if (pendingRelease && timer.grappleReleaseDelay <= 0)
			ReleaseGrapple();
		LateralMovement();
		Gravity();
		CornerCorrection();
	}
	
	void Update()
	{
		UpdateAimIndicator();
		UpdateGrappleEdge();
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
		timer.wallJumpForce--;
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
			// Diagonal input is about 0.7, so don't compare with exactly -1
			state.isFastFalling = moveInput.y < -0.5f;
		}
		else
		{
			state.isFalling = false;
			state.isFastFalling = false;
		}

		if (InputX < 0f)
			timer.lateralBuffer[0] = player.data.lateralBufferTime;
		if (InputX > 0f)
			timer.lateralBuffer[1] = player.data.lateralBufferTime;
		
		state.onWall = new bool2(CheckForWalls(-1), CheckForWalls(1));
		state.isClinging = (state.onWall[0] && timer.lateralBuffer[0] > 0f) || (state.onWall[1] && timer.lateralBuffer[1] > 0f);

		if (state.onWall[0])
			timer.wallCoyote[0] = player.data.wallCoyoteTime;
		if (state.onWall[1])
			timer.wallCoyote[1] = player.data.wallCoyoteTime;
		
		// Holding down lets you drop past the wall instead of sliding
		state.isSliding = state.isClinging && state.isFalling && !state.isFastFalling && !state.isHanging;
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
		// isPulling = carrying extra speed from a pull or a swing (see RunMovement)
		if (state.isHanging)
			state.isPulling = false;
		if (timer.wallJumpForce < 0)
			state.isWallJumping = false;

		if (state.isHanging)
			SwingMovement();
		else
			RunMovement();
	}

	// Run: speed moves toward the top speed by a fixed amount each step.
	// Going over top speed while holding that way (after a pull or launch) only slows you gently
	void RunMovement()
	{
		float moveX = InputX;
		// Just after a wall jump you keep moving away from the wall, whatever you hold
		if (state.isWallJumping.x) moveX = 1f;
		else if (state.isWallJumping.y) moveX = -1f;

		float max = player.data.moveSpeed;
		float speed = rb.velocity.x;
		bool movingThatWay = moveX != 0f && Mathf.Sign(speed) == Mathf.Sign(moveX);
		float target = max * moveX;
		float rate = Mathf.Abs(speed) > max && movingThatWay ? player.data.runReduce : player.data.runAccel;
		// Turning around is quicker than starting from a stop, like the original movement
		if (moveX != 0f && speed != 0f && Mathf.Sign(speed) != Mathf.Sign(moveX))
			rate = player.data.turnAccel;
		float mult = state.onGround ? 1f : player.data.airMult;

		// After a pull or a swing you keep its speed: it fades slowly and you come to a stop if you hold nothing.
		// Steering against it, or slowing to run speed while holding a direction, ends that
		if (state.isPulling && ((moveX != 0f && !movingThatWay) || Mathf.Abs(speed) < 0.01f || (movingThatWay && Mathf.Abs(speed) <= max)))
			state.isPulling = false;
		if (state.isPulling)
		{
			target = movingThatWay ? max * moveX : 0f;
			rate = state.onGround ? player.data.carryGroundDecel : player.data.carryAirDecel;
			mult = 1f;
		}

		rb.velocity = new Vector2(Mathf.MoveTowards(speed, target, rate * mult * Time.fixedDeltaTime), rb.velocity.y);
	}

	// Left or right as -1, 0 or 1. The move input is normalized, so a diagonal (holding W or down too) is only 0.7
	float InputX => Mathf.Abs(moveInput.x) > 0.3f ? Mathf.Sign(moveInput.x) : 0f;

	// Swinging uses the original force based movement with the Swing acceleration
	void SwingMovement()
	{
		AccelInfo swing = player.data.accels[2];
		float targetSpeed = InputX * player.data.moveSpeed;
		float speedDif = targetSpeed - rb.velocity.x;
		float accelRate = Mathf.Abs(targetSpeed) > 0.01f ? swing.accel : swing.decel;
		float movement = Mathf.Pow(Mathf.Abs(speedDif) * accelRate, player.data.velPower) * Mathf.Sign(speedDif);
		rb.AddForce(movement * Vector2.right);
	}
	#endregion

	#region Bounce Blocks and Breakable Walls
	void OnCollisionEnter2D(Collision2D collision)
	{
		if (state.isDead) return;
		if (HandleBreakableWall(collision)) return;
		HandleBounceBlock(collision);
	}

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
		HitStop.Freeze(block.freeze);
		return true;
	}
	#endregion

	#region Gravity
	void Gravity()
	{
		slideTime = state.isSliding ? slideTime + Time.fixedDeltaTime : 0f;

		if (state.isFalling && !state.isHanging)
		{
			rb.gravityScale = player.data.gravityScale * (!state.isSliding ? player.data.fallGravityMultiplier : player.data.wallSlideGravityMultiplier);
			rb.gravityScale *= state.isFastFalling ? player.data.fastFallMultiplier : 1;
			rb.gravityScale *= AtJumpPeak() ? player.data.peakGravityMultiplier : 1;
			LimitFallSpeed();
			state.isJumping = false;
		}
		else
		{
			fallLimit = player.data.maxFallSpeed;
			rb.gravityScale = player.data.gravityScale * (AtJumpPeak() ? player.data.peakGravityMultiplier : 1);
		}
	}

	// Half gravity at the top of a jump while jump is held, so you hang there for a moment
	bool AtJumpPeak()
	{
		return jumpHeld && !state.onGround && !state.isGrappled && !state.isSliding && !state.isFastFalling
			&& Mathf.Abs(rb.velocity.y) < player.data.peakSpeed;
	}

	void LimitFallSpeed()
	{
		fallLimit = Mathf.MoveTowards(fallLimit, state.isFastFalling ? player.data.maxFastFallSpeed : player.data.maxFallSpeed,
			player.data.fastFallLimitChange * Time.fixedDeltaTime);
		float limit = state.isSliding
			? Mathf.Lerp(player.data.startWallSlideSpeed, player.data.maxWallSlideSpeed, slideTime / player.data.wallSlideTime)
			: fallLimit;

		float gravityStep = -Physics2D.gravity.y * Time.fixedDeltaTime;   // speed gained per step at gravity scale 1
		float room = limit + rb.velocity.y;
		if (room >= 0f)
			rb.gravityScale = Mathf.Min(rb.gravityScale, room / gravityStep);
		else
		{
			// Already faster than the limit (after a pull or grabbing a wall): brake to it quickly, not instantly
			float brake = player.data.gravityScale * player.data.fallGravityMultiplier * gravityStep;
			rb.gravityScale = 0f;
			rb.velocity = new Vector2(rb.velocity.x, Mathf.MoveTowards(rb.velocity.y, -limit, brake));
		}
	}
	#endregion

    #region Jump
	void OnJumpButtonDown()
    {
		jumpHeld = true;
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
		
		if (dir == 0)
			rb.velocity += InputX * player.data.jumpHBoost * Vector2.right;
		else
		{
			rb.velocity = new Vector2((player.data.moveSpeed + player.data.jumpHBoost) * -dir, rb.velocity.y);
			// The direction is only forced if you are holding one
			timer.wallJumpForce = InputX != 0f ? player.data.wallJumpForceTime : -1;
			if (InputX == 0f) state.isWallJumping = false;
		}

		timer.accelTime = dir != 0 ? 0f : timer.accelTime;
		state.isPulling = dir != 0 ? false : state.isPulling;
	}

	// Corner correction: when your head would clip the edge of a ceiling, move you sideways around it.
	// Only solid ground counts, so semi-solids and crumbling platforms can still be jumped through
	void CornerCorrection()
	{
		if (player.data.cornerCorrection <= 0f || rb.velocity.y <= 0.01f || state.isGrappled) return;

		float rise = rb.velocity.y * Time.fixedDeltaTime + 0.02f;
		if (!HeadBlocked(0f, rise)) return;

		// Try the way you are moving first, smallest nudge first
		float way = Mathf.Abs(rb.velocity.x) > 0.01f ? rb.velocity.x : moveInput.x;
		int first = way < 0f ? -1 : 1;
		const float step = 0.05f;
		foreach (int dir in new int[] { first, -first })
			for (float shift = step; shift <= player.data.cornerCorrection + 0.001f; shift += step)
				if (!HeadBlocked(shift * dir, rise))
				{
					rb.position += shift * dir * Vector2.right;
					return;
				}
	}

	// Is there solid ground in the player's space, or just above the head, when moved sideways by this much?
	bool HeadBlocked(float shift, float rise)
	{
		Vector2 size = box.size - new Vector2(0.02f, 0.1f);
		Vector2 center = rb.position + box.offset + new Vector2(shift, 0.05f + rise * 0.5f);
		return Physics2D.OverlapBox(center, size + rise * Vector2.up, 0f, player.data.ceilingLayer);
	}

	void OnJumpButtonUp()
	{
		jumpHeld = false;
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

	// The white circle where a grapple would go right now. Hidden when there is nothing in range
	// or you can't grapple. Uses the same search as the grapple itself
	void UpdateAimIndicator()
	{
		bool show = !state.isDead && !MainMenu.GameIsPaused && CanGrapple && player.data != null;
		Vector2 point = Vector2.zero;
		if (show)
		{
			UpdateAimDirection();
			show = FindGrappleTarget(mouseDirection, out point, out _) != null;
		}
		if (aimIndicator == null)
		{
			if (!show) return;
			aimIndicator = MakeAimIndicator();
		}
		aimIndicator.SetActive(show);
		if (show) aimIndicator.transform.position = new Vector3(point.x, point.y, 0f);
	}

	GameObject MakeAimIndicator()
	{
		GameObject g = new GameObject("Aim Indicator");
		SpriteRenderer body = GetComponentInChildren<SpriteRenderer>();
		float r = player.data.aimIndicatorSize;
		Vector2[] ring = new Vector2[24];
		Vector2[] dot = new Vector2[12];
		for (int i = 0; i < ring.Length; i++)
			ring[i] = new Vector2(Mathf.Cos(i * Mathf.PI * 2f / ring.Length), Mathf.Sin(i * Mathf.PI * 2f / ring.Length)) * r;
		for (int i = 0; i < dot.Length; i++)
			dot[i] = new Vector2(Mathf.Cos(i * Mathf.PI * 2f / dot.Length), Mathf.Sin(i * Mathf.PI * 2f / dot.Length)) * r * 0.3f;
		LineRenderer line = WireframeLevel.MakeLine("Ring", g.transform, ring, true, LevelPalette.aimIndicator, WireframeLevel.FindLineMaterial(), body);
		line.widthMultiplier = WireframeLevel.lineWidth * 1.3f;
		line.sortingOrder = 1000;   // on top of tiles and objects
		MeshRenderer fill = WireframeLevel.MakeFill("Dot", g.transform, dot, body);
		WireframeLevel.SetColor(fill, LevelPalette.aimIndicator);
		fill.sortingOrder = 1000;
		return g;
	}

	// The player's edge turns black while you can't grapple or pull, and back when you can
	float edgeBlend;
	void UpdateGrappleEdge()
	{
		bool canAct = !state.isDead && !state.isFrozen && (state.isGrappled || (grapples != 0 && timer.grappleCooldown <= 0));
		float step = player.data.noGrappleFadeTime > 0f ? Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime) / player.data.noGrappleFadeTime : 1f;
		float target = canAct ? 0f : 1f;
		float blend = Mathf.MoveTowards(edgeBlend, target, step);
		if (blend == edgeBlend && blend == target && edgeSet) return;
		edgeBlend = blend;
		edgeSet = true;
		WireframeObjects.SetPlayerEdge(Color.Lerp(LevelPalette.playerEdge, LevelPalette.playerEdgeNoGrapple, edgeBlend));
	}
	bool edgeSet;

	void OnDestroy()
	{
		if (aimIndicator != null) Destroy(aimIndicator);
	}

	// True when a grapple or pull could start right now
	bool CanGrapple => grapples != 0 && timer.grappleCooldown <= 0 && !state.isGrappled && !state.isFrozen;

	void OnGrappleButtonDown()
	{
		if (!CanGrapple)
			return;

		// Recalculate aim now: the mouse may not have moved while the player did
		UpdateAimDirection();
		
		// Same search as the aim circle, so the grapple goes exactly where the circle is
		grappledObject = FindGrappleTarget(mouseDirection, out Vector2 hitPoint, out Collider2D hitCollider);
		Vector2 nudge = (hitPoint - (Vector2) transform.position).normalized * -0.01f;
		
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
			CrumblingPlatform crumblingPlatform = hitCollider.GetComponentInParent<CrumblingPlatform>();
			if (crumblingPlatform != null)
			{
				crumblingPlatform.player = player;
				crumblingPlatform.ActivateCrumbling();
				grappledCrumbling = crumblingPlatform;
			}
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

	// Where a grapple aimed this way would go. Pegs, pitons and flingers close to the aim are locked on to first.
	// If the aim misses, rays a little to each side and a thick ray are tried, so aiming just past an edge still hits
	Grappleable FindGrappleTarget(Vector2 aim, out Vector2 point, out Collider2D hitCollider)
	{
		Vector2 origin = transform.position;
		float range = player.data.grappleRange;
		Grappleable best = null;
		float bestAngle = float.MaxValue;
		point = Vector2.zero;
		hitCollider = null;

		// Lock on to anchors, as long as nothing is in the way
		foreach (Collider2D c in Physics2D.OverlapCircleAll(origin, range, player.data.grappleLayers))
		{
			Grappleable anchor = GrappleableOf(c);
			if (anchor == null || (anchor.type != GrappleableTypes.Peg && anchor.type != GrappleableTypes.Piton && anchor.type != GrappleableTypes.Flinger))
				continue;
			Vector2 toAnchor = (Vector2) c.bounds.center - origin;
			float angle = Vector2.Angle(aim, toAnchor);
			if (angle > player.data.pegLockAngle || angle >= bestAngle || toAnchor.sqrMagnitude < 0.0001f) continue;
			if (CastGrappleRay(toAnchor.normalized, out Vector2 p, out Collider2D hc) != anchor) continue;
			best = anchor;
			point = p;
			hitCollider = hc;
			bestAngle = angle;
		}

		if (best == null)
		{
			best = CastGrappleRay(aim, out point, out hitCollider);
			if (best != null) bestAngle = 0f;   // the exact aim always wins
		}

		// Rays a little to each side, nearest angle first
		if (best == null && player.data.aimAssistAngles != null)
		{
			foreach (float a in player.data.aimAssistAngles)
			{
				foreach (float side in new[] { 1f, -1f })
				{
					Vector2 dir = Quaternion.Euler(0f, 0f, a * side) * aim;
					Grappleable g = CastGrappleRay(dir, out Vector2 p, out Collider2D hc);
					float angle = Vector2.Angle(aim, p - origin);
					if (g == null || angle >= bestAngle) continue;
					best = g;
					point = p;
					hitCollider = hc;
					bestAngle = angle;
				}
				if (best != null) break;
			}
		}

		// A thick ray catches corners the thin rays slip past. The point must still be in plain sight
		if (player.data.aimAssistRadius > 0f)
		{
			foreach (RaycastHit2D hit in Physics2D.CircleCastAll(origin, player.data.aimAssistRadius, aim, range, player.data.grappleLayers))
			{
				if (hit.distance <= 0f) continue;
				Grappleable g = GrappleableOf(hit.collider);
				if (g == null) continue;
				if (g.type == GrappleableTypes.NonGrappleable || g.type == GrappleableTypes.None) break;
				if (g.type == GrappleableTypes.SemiSolid && aim.y >= 0) continue;
				Vector2 to = hit.point - origin;
				float angle = Vector2.Angle(aim, to);
				if (angle < bestAngle && to.sqrMagnitude > 0.0001f && CastGrappleRay(to.normalized, out Vector2 p, out Collider2D hc) == g)
				{
					best = g;
					point = p;
					hitCollider = hc;
				}
				break;
			}
		}

		if (best != null && best.clampGrapple)
		{
			Vector2 center = best.transform.position;
			Vector2 min = best.minGrappleBounds;
			Vector2 max = best.maxGrappleBounds;
			point = new Vector2(
				Mathf.Clamp(point.x, center.x + min.x, center.x + max.x),
				Mathf.Clamp(point.y, center.y + min.y, center.y + max.y)
			);
		}
		return best;
	}

	static Grappleable GrappleableOf(Collider2D c)
	{
		Grappleable g = c.GetComponent<Grappleable>();
		if (g == null) g = c.GetComponentInParent<Grappleable>();
		return g;
	}

	// One straight grapple ray: the first grappleable thing it hits, or null if it misses or is blocked
	Grappleable CastGrappleRay(Vector2 dir, out Vector2 hitPoint, out Collider2D hitCollider)
	{
		RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, dir, player.data.grappleRange, player.data.grappleLayers);
		
		int hitIndex = -1;
		hitPoint = Vector2.zero;
		hitCollider = null;
		Grappleable grappledObject = null;
		for (int i = 0; i < hits.Length; i++)
		{
			// Ignore anything we start inside of (distance 0) so we don't hook onto a wall we are touching from inside
			if (hits[i].distance <= 0f) continue;

			Grappleable candidate = hits[i].collider.GetComponent<Grappleable>();
			if (candidate == null) candidate = hits[i].collider.GetComponentInParent<Grappleable>();
			if (candidate == null) continue;   // on a grapple layer but not set up as grappleable
			
			if (candidate.type == GrappleableTypes.SemiSolid && dir.y >= 0)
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
				if (dir.y >= 0)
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
		if (hitIndex >= 0) hitCollider = hits[hitIndex].collider;
		return grappledObject;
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
		// A grapple that connected waits longer before the next one than a miss does
		timer.grappleCooldown = player.data.successCooldownTime;
		timer.grappleJumpWindow = fromJump ? 0 : player.data.grappleJumpWindow;
		// Keep the speed of the swing after letting go (it fades slowly, see RunMovement)
		state.isPulling = !state.onGround;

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
		velocityBeforePull = rb.velocity;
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
			Vector2 dir = (grapplePoint - (Vector2) transform.position).normalized;
			// The faster you already go the way you pull, the less the pull adds
			float speedAlong = Mathf.Max(0f, Vector2.Dot(velocityBeforePull, dir));
			Vector2 pullVelocity = dir * player.data.pullSpeed * player.data.pullBoostBySpeed.Evaluate(speedAlong);
			Vector2 carried = PullCarry(dir, pullVelocity);
			Vector2 startingVelocity = pullVelocity + carried;
			
			while (freezeTimer < player.data.pullFreezeDuration)
			{
				// The burst at the start is only on the pull's own speed, not on the speed you carried in
				rb.velocity = pullVelocity * player.data.pullFreezeVelocity.Evaluate(freezeTimer / player.data.pullFreezeDuration)
					+ carried + PullSteer(startingVelocity);
				freezeTimer += Time.fixedDeltaTime;
				yield return new WaitForFixedUpdate();
			}

			rb.velocity = startingVelocity + PullSteer(startingVelocity);
			timer.grappleCooldown = player.data.successCooldownTime;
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
				state.isPulling = true;
			}

			grapples++;
			state.isReeling = false;
			timer.grappleCooldown = player.data.successCooldownTime;
		}

		grappledObject = null;
		state.isFrozen = false;
	}

	// The speed you had before the pull is added on top of it: all of it along the pull, part of it across.
	// A pull that goes the way you were already moving never makes you slower
	Vector2 PullCarry(Vector2 dir, Vector2 pullVelocity)
	{
		Vector2 before = velocityBeforePull;
		float along = Vector2.Dot(before, dir);
		Vector2 across = before - along * dir;
		Vector2 carried = Mathf.Max(0f, along) * player.data.pullCarry * dir + across * player.data.pullPerpKeep;

		float total = (pullVelocity + carried).magnitude;
		float wanted = total;
		if (along >= 0f) wanted = Mathf.Max(wanted, before.magnitude);
		wanted = Mathf.Min(wanted, Mathf.Max(player.data.maxCarrySpeed, player.data.pullSpeed));
		if (total > 0.001f)
			carried = (pullVelocity + carried) * (wanted / total) - pullVelocity;
		return carried;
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
		timer.grappleCooldown = player.data.successCooldownTime;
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
	public int wallJumpForce;
	public int grappleJumpWindow;
	public float accelTime;
}