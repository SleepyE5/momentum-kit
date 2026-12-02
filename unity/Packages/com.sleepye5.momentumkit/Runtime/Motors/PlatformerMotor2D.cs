using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// 2D platformer motor: the shared state machine on a kinematic Rigidbody2D, with box casts for
    /// collision.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    [AddComponentMenu("Momentum Kit/Platformer Motor 2D")]
    [DefaultExecutionOrder(-100)]
    public sealed class PlatformerMotor2D : MonoBehaviour, IMovementSurface, IPlatformerMotor, IRespawn
    {
        /// <summary>Probe geometry for the debug overlay.</summary>
        public struct DebugInfo
        {
            public Vector2 BodyCentre;
            public Vector2 BoxSize;
            public Vector2 GroundOrigin;
            public Vector2 GroundSize;
            public float GroundDistance;
            public bool GroundHit;
            public Vector2 GroundNormal;
            public Vector2 WallOrigin;
            public Vector2 WallSize;
            public float WallDistance;
            public bool LeftWallHit;
            public bool RightWallHit;
            public Vector2 WallNormal;
            public Vector2 CornerBoxCentre;
            public Vector2 CornerBoxSize;
            public bool CornerCandidate;
            public float NudgeApplied;
        }

        [Header("Profile")]
        [Tooltip("Optional. Leave empty to run the shipped defaults.")]
        public MotorConfig config;

        // True when config was created here, so OnDestroy never destroys an authored asset.
        bool ownsFallbackConfig;

        [Header("Collision")]
        [Tooltip("Layers tested by the downward ground cast.")]
        [SerializeField] LayerMask groundLayer = ~0;
        [Tooltip("Layers tested by the two side casts and the corner casts.")]
        [SerializeField] LayerMask wallLayer = ~0;
        [Tooltip("Slots in the shared cast buffer. Extra hits are dropped.")]
        [SerializeField, Range(1, 32)] int queryBufferSize = 8;
        [Tooltip("Extra reach of the side probes past the skin, in metres.")]
        [SerializeField, Range(0f, 0.25f)] float wallProbeDistance = 0.04f;
        [Tooltip("Side probe height as a fraction of the collider, so floor lips are not read as walls.")]
        [SerializeField, Range(0.1f, 1f)] float wallProbeHeight = 0.85f;
        [Tooltip("Minimum hit normal Y accepted as ground. Below this a surface is a wall or a ceiling.")]
        [SerializeField, Range(0.1f, 1f)] float minGroundNormalY = 0.6f;
        [SerializeField] bool carryWithPlatform = true;

        [Header("Input")]
        [Tooltip("Read keyboard and gamepad. Turn off and call SetExternalInput from your own input code.")]
        [SerializeField] bool useBuiltInKeyboard = true;
        [SerializeField] KeyCode jumpKey = KeyCode.Space;
        [SerializeField] PadButton jumpButton = PadButton.South;
        [SerializeField] KeyCode dashKey = KeyCode.LeftShift;
        [SerializeField] PadButton dashButton = PadButton.West;
        [Tooltip("Dash with no input goes in the facing direction instead of +X.")]
        [SerializeField] bool dashUsesFacingOnEmptyInput = false;
        [Tooltip("When off the component never ticks itself; call Step instead.")]
        [SerializeField] bool driveFromUpdate = true;

        readonly Vector2 zero2 = Vector2.zero;
        MotorStateMachine machine;
        Rigidbody2D body;
        BoxCollider2D box;
        RaycastHit2D[] hitBuffer;

        Vector3 position;
        Vector2 size;
        Vector2 centre;
        float skin = 0.01f;
        Vector2 colliderOffset;

        int facing = 1;
        bool grounded;
        int wallNormalX;
        int blockSign;
        float dropThroughTimer;
        float remainingPlanarDistance;

        // Last probe geometry, kept for the overlay.
        Vector2 groundOrigin;
        Vector2 groundSize;
        float groundDistance;
        bool groundHit;
        Vector2 groundNormal;
        Vector2 wallOrigin;
        Vector2 wallSize;
        float wallDistance;
        bool leftWallHit;
        bool rightWallHit;
        Vector2 wallNormal;
        Vector2 cornerBoxCentre;
        Vector2 cornerBoxSize;
        bool cornerCandidate;
        float lastNudge;

        Transform groundTransform;
        Rigidbody2D groundBody;
        Collider2D groundCollider;
        Vector3 lastGroundTransformPosition;
        bool hasGroundReference;
        Vector3 platformDelta;

        Vector2 externalMove;
        bool externalJumpPressed;
        bool externalJumpHeld;
        bool externalDashPressed;
        bool externalDashHeld;
        bool externalInputPending;
        bool jumpHeldPrevious;
        bool dashHeldPrevious;

        MotorFrameInput frameInput;

        public MotorSpace Space => MotorSpace.TwoDimensional;
        public MotorConfig Config => machine != null ? machine.Config : config;
        public MotorStateMachine StateMachine => machine;
        public bool IsInitialised => machine != null && machine.IsInitialised;
        public MotorStateSnapshot Snapshot => machine != null ? machine.Snapshot : default;
        public MotorStateId StateId => machine != null ? machine.StateId : MotorStateId.Grounded;
        public Vector2 PlanarVelocity => machine != null ? machine.Context.PlanarVelocity : zero2;
        public float VerticalVelocity => machine != null ? machine.Context.VerticalVelocity : 0f;
        public bool DriveFromUpdate { get => driveFromUpdate; set => driveFromUpdate = value; }
        public int Facing => facing;
        public float SkinWidth => skin;
        public Vector3 PlatformDelta => platformDelta;

        /// <summary>Layers that count as ground. The body's own collider is always ignored.</summary>
        public LayerMask GroundLayer { get => groundLayer; set => groundLayer = value; }

        /// <summary>Layers that count as walls. The body's own collider is always ignored.</summary>
        public LayerMask WallLayer { get => wallLayer; set => wallLayer = value; }

        public Vector3 WorldPosition
        {
            get => position;
            set
            {
                position = value;
                ApplyTransform();
            }
        }

        public bool IsGrounded => grounded;

        public int WallNormalX => wallNormalX;

        void Awake()
        {
            hitBuffer = new RaycastHit2D[Mathf.Max(1, queryBufferSize)];
            body = GetComponent<Rigidbody2D>();
            box = GetComponent<BoxCollider2D>();

            position = transform.position;
            ConfigureBody();

            if (config == null)
            {
                config = MotorConfig.Create();
                ownsFallbackConfig = true;
            }

            machine = new MotorStateMachine();
            machine.Initialise(config, this);
            skin = machine.Config.SkinWidth;

            MeasureBody();
            RefreshSensors();
        }

        void OnDestroy()
        {
            if (machine != null && machine.Config != null)
            {
                Destroy(machine.Config);
            }

            if (ownsFallbackConfig && config != null)
            {
                Destroy(config);
            }
        }

        void Update()
        {
            if (!driveFromUpdate || machine == null || !machine.IsInitialised)
            {
                return;
            }

            CarryWithPlatform();
            dropThroughTimer = Mathf.Max(0f, dropThroughTimer - Time.deltaTime);
            BuildFrameInput();
            machine.UpdateFixed(Time.deltaTime, frameInput);
            ClearOneShotExternalInput();
            UpdateFacing();
        }

        public void Step(float deltaTime, in MotorFrameInput input)
        {
            if (machine == null || !machine.IsInitialised)
            {
                return;
            }

            CarryWithPlatform();
            dropThroughTimer = Mathf.Max(0f, dropThroughTimer - deltaTime);
            machine.UpdateFixed(deltaTime, input);
            UpdateFacing();
        }

        void ConfigureBody()
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.gravityScale = 0f;
            body.linearVelocity = Vector2.zero;
            body.position = new Vector2(position.x, position.y);
        }

        #region input

        void BuildFrameInput()
        {
            Vector2 move = zero2;
            bool jumpPressed = false;
            bool jumpHeld = false;
            bool dashPressed = false;
            bool dashHeld = false;

            if (useBuiltInKeyboard)
            {
                // In 2D Move.y only aims a dash.
                move = MotorInput.Move;

                jumpHeld = MotorInput.Held(jumpKey, jumpButton);
                dashHeld = MotorInput.Held(dashKey, dashButton);
                jumpPressed = jumpHeld && !jumpHeldPrevious;
                dashPressed = dashHeld && !dashHeldPrevious;
            }

            if (!useBuiltInKeyboard || externalInputPending)
            {
                if (move.sqrMagnitude <= 0.0001f)
                {
                    move = externalMove;
                }

                jumpPressed = jumpPressed || externalJumpPressed;
                jumpHeld = jumpHeld || externalJumpHeld;
                dashPressed = dashPressed || externalDashPressed;
                dashHeld = dashHeld || externalDashHeld;
            }

            jumpHeldPrevious = jumpHeld;
            dashHeldPrevious = dashHeld;

            float magnitude = move.magnitude;
            if (magnitude > 1f)
            {
                move /= magnitude;
            }

            if (dashUsesFacingOnEmptyInput && dashPressed && move.sqrMagnitude <= 0.0001f)
            {
                move.x = facing;
            }

            if (jumpPressed && move.y < -0.5f && DropThrough())
            {
                jumpPressed = false;
            }

            frameInput = new MotorFrameInput(move, jumpPressed, jumpHeld, dashPressed);
        }

        /// <summary>
        /// Drive the motor from your own input code. Press flags are consumed by the next
        /// frame.
        /// </summary>
        public void SetExternalInput(Vector2 move, bool jumpPressed, bool jumpHeld, bool dashPressed, bool dashHeld = false)
        {
            externalMove = move;
            externalJumpPressed = jumpPressed;
            externalJumpHeld = jumpHeld;
            externalDashPressed = dashPressed;
            externalDashHeld = dashHeld;
            externalInputPending = true;
        }

        void ClearOneShotExternalInput()
        {
            externalJumpPressed = false;
            externalDashPressed = false;
            externalInputPending = false;
        }

        void UpdateFacing()
        {
            float vx = machine.Context.PlanarVelocity.x;
            if (Mathf.Abs(vx) > 0.05f)
            {
                facing = vx > 0f ? 1 : -1;
            }
        }

        #endregion

        #region collision

        void MeasureBody()
        {
            Vector3 lossy = transform.lossyScale;
            float sx = Mathf.Abs(lossy.x) < 1e-5f ? 1f : Mathf.Abs(lossy.x);
            float sy = Mathf.Abs(lossy.y) < 1e-5f ? 1f : Mathf.Abs(lossy.y);
            size = new Vector2(Mathf.Max(0.0001f, box.size.x * sx), Mathf.Max(0.0001f, box.size.y * sy));
            colliderOffset = new Vector2(box.offset.x * sx, box.offset.y * sy);
            centre = new Vector2(position.x + colliderOffset.x, position.y + colliderOffset.y);
        }

#pragma warning disable CS0618 // BoxCastNonAlloc is obsolete but is the documented non-allocating cast.
        int Sweep(Vector2 origin, Vector2 boxSize, Vector2 direction, float distance, int layerMask)
        {
            if (distance < 0f)
            {
                distance = 0f;
            }

            int count = Physics2D.BoxCastNonAlloc(origin, boxSize, 0f, direction, hitBuffer, distance, layerMask);

            // A cast that starts inside the body's own collider reports it at distance zero, so drop it.
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                Collider2D hitCollider = hitBuffer[i].collider;
                if (hitCollider != null && !ReferenceEquals(hitCollider, box)
                    && !PassesThrough(hitBuffer[i], direction))
                {
                    hitBuffer[kept] = hitBuffer[i];
                    kept++;
                }
            }

            return kept;
        }
#pragma warning restore CS0618

        // A one-way platform only stops a body that comes down onto it from above.
        bool PassesThrough(RaycastHit2D hit, Vector2 direction)
        {
            return IsOneWay(hit.collider)
                && (direction.y >= 0f || hit.distance <= 0f || dropThroughTimer > 0f);
        }

        static bool IsOneWay(Collider2D collider)
        {
            return collider.usedByEffector
                && collider.TryGetComponent(out PlatformEffector2D effector)
                && effector.useOneWay;
        }

        static bool IsSolid(RaycastHit2D hit)
        {
            return hit.collider != null && !hit.collider.isTrigger && hit.normal.sqrMagnitude > 0.25f;
        }

        public MotorContact Move(Vector2 planarDelta, float verticalDelta)
        {
            MeasureBody();

            bool blockedPlanar = false;
            bool blockedUp = false;
            bool blockedDown = false;
            int sign = 0;

            Vector2 moved = position;
            float requestedPlanar = Mathf.Abs(planarDelta.x);
            float travelledPlanar = 0f;

            if (requestedPlanar > 1e-6f)
            {
                float dir = planarDelta.x > 0f ? 1f : -1f;
                Vector2 castDir = new Vector2(dir, 0f);
                Vector2 sweepSize = new Vector2(size.x, Mathf.Max(0.0001f, size.y - 2f * skin));
                float allowed = PlanarDistance(centre, sweepSize, castDir, requestedPlanar, out Vector2 normal);

                if (allowed < requestedPlanar && normal.y >= minGroundNormalY)
                {
                    float rest = requestedPlanar - allowed;
                    float climb = ClimbDistance(rest * Mathf.Abs(normal.x) / normal.y);
                    moved.y += climb;
                    Vector2 raised = centre + new Vector2(allowed * dir, climb);
                    allowed += PlanarDistance(raised, sweepSize, castDir, rest, out normal);
                }

                travelledPlanar = allowed * dir;
                blockedPlanar = allowed < requestedPlanar - 1e-5f && normal.y < minGroundNormalY;
                sign = blockedPlanar ? (int)dir : 0;
                moved.x += travelledPlanar;

                if (grounded && verticalDelta == 0f)
                {
                    moved.y -= SnapDistance(moved + colliderOffset, requestedPlanar);
                }
            }

            float requestedVertical = Mathf.Abs(verticalDelta);
            float travelledVertical = 0f;

            if (requestedVertical > 1e-6f)
            {
                float dir = verticalDelta > 0f ? 1f : -1f;
                Vector2 castDir = new Vector2(0f, dir);
                Vector2 sweepSize = new Vector2(Mathf.Max(0.0001f, size.x - 2f * skin), size.y);
                float allowed = requestedVertical;

                Vector2 origin = new Vector2(moved.x + colliderOffset.x, moved.y + colliderOffset.y);
                int count = Sweep(origin, sweepSize, castDir, requestedVertical, (int)groundLayer | (int)wallLayer);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit2D hit = hitBuffer[i];

                    // Only a face that opposes the direction of travel blocks it.
                    if (hit.collider == null || hit.collider.isTrigger || Mathf.Abs(hit.normal.y) < 0.5f)
                    {
                        continue;
                    }

                    if (hit.normal.y * dir >= 0f)
                    {
                        continue;
                    }

                    float stop = hit.distance - skin;
                    if (stop < allowed)
                    {
                        allowed = stop < 0f ? 0f : stop;
                    }
                }

                travelledVertical = allowed * dir;
                if (dir > 0f)
                {
                    blockedUp = allowed < requestedVertical - 1e-5f;
                }
                else
                {
                    blockedDown = allowed < requestedVertical - 1e-5f;
                }

                moved.y += travelledVertical;
            }

            position = new Vector3(moved.x, moved.y, position.z);
            ApplyTransform();
            MeasureBody();

            blockSign = blockedPlanar ? sign : 0;
            remainingPlanarDistance = blockedPlanar ? Mathf.Max(0f, requestedPlanar - travelledPlanar) : 0f;
            cornerCandidate = false;

            if (blockedPlanar && verticalDelta > 0f)
            {
                cornerBoxCentre = centre + Vector2.up * Config.CornerCorrectionDistance;
                cornerBoxSize = new Vector2(size.x, Mathf.Max(0.0001f, size.y - 2f * skin));
                cornerCandidate = true;
            }

            RefreshSensors();

            return new MotorContact(
                blockedPlanar,
                blockedUp,
                blockedDown,
                blockSign,
                travelledPlanar,
                travelledVertical);
        }

        float PlanarDistance(Vector2 origin, Vector2 boxSize, Vector2 direction, float distance, out Vector2 normal)
        {
            float allowed = distance;
            normal = zero2;

            int count = Sweep(origin, boxSize, direction, distance + skin, (int)groundLayer | (int)wallLayer);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hitBuffer[i];
                if (!IsSolid(hit) || hit.normal.x * direction.x > -0.01f)
                {
                    continue;
                }

                float stop = Mathf.Max(0f, hit.distance - skin);
                if (stop < allowed)
                {
                    allowed = stop;
                    normal = hit.normal;
                }
            }

            return allowed;
        }

        float ClimbDistance(float distance)
        {
            Vector2 boxSize = new Vector2(Mathf.Max(0.0001f, size.x - 2f * skin), size.y);
            int count = Sweep(centre, boxSize, Vector2.up, distance + skin, (int)groundLayer | (int)wallLayer);
            for (int i = 0; i < count; i++)
            {
                if (IsSolid(hitBuffer[i]) && hitBuffer[i].normal.y < -0.5f)
                {
                    distance = Mathf.Min(distance, Mathf.Max(0f, hitBuffer[i].distance - skin));
                }
            }

            return distance;
        }

        // Keeps a grounded body on a slope that falls away in front of it.
        float SnapDistance(Vector2 origin, float planarDistance)
        {
            float steepest = Mathf.Sqrt(1f - minGroundNormalY * minGroundNormalY) / minGroundNormalY;
            float reach = planarDistance * steepest + 2f * skin;
            float best = float.MaxValue;

            Vector2 boxSize = new Vector2(Mathf.Max(0.0001f, size.x - 2f * skin), size.y);
            int count = Sweep(origin, boxSize, Vector2.down, reach, (int)groundLayer);
            for (int i = 0; i < count; i++)
            {
                if (IsSolid(hitBuffer[i]) && hitBuffer[i].normal.y >= minGroundNormalY)
                {
                    best = Mathf.Min(best, hitBuffer[i].distance);
                }
            }

            return best < float.MaxValue ? Mathf.Max(0f, best - skin) : 0f;
        }

        /// <summary>Lets the body fall through the one-way platform it is standing on.</summary>
        public bool DropThrough()
        {
            if (!grounded || !IsOneWay(groundCollider))
            {
                return false;
            }

            dropThroughTimer = 0.2f;
            RefreshSensors();
            return true;
        }

        void ApplyTransform()
        {
            transform.position = position;
            if (body != null)
            {
                body.MovePosition(new Vector2(position.x, position.y));
            }
        }

        void RefreshSensors()
        {
            MeasureBody();

            // Move stops one skin short of the floor and this box is inset by one more. Slopes need a little extra.
            groundOrigin = centre;
            groundSize = new Vector2(Mathf.Max(0.0001f, size.x - 2f * skin), Mathf.Max(0.0001f, size.y - 2f * skin));
            groundDistance = 3.5f * skin;

            Collider2D previousGround = groundCollider;

            grounded = false;
            groundHit = false;
            groundNormal = zero2;
            groundTransform = null;
            groundBody = null;
            groundCollider = null;

            int count = Sweep(groundOrigin, groundSize, Vector2.down, groundDistance, (int)groundLayer);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hitBuffer[i];
                if (hit.collider == null || hit.collider.isTrigger)
                {
                    continue;
                }

                if (hit.normal.y < minGroundNormalY)
                {
                    continue;
                }

                if (hit.distance <= best)
                {
                    best = hit.distance;
                    grounded = true;
                    groundHit = true;
                    groundNormal = hit.normal;
                    groundTransform = hit.collider.transform;
                    groundBody = hit.collider.attachedRigidbody;
                    groundCollider = hit.collider;
                }
            }

            if (!grounded || groundTransform == null || groundCollider != previousGround)
            {
                hasGroundReference = false;
            }

            if (groundTransform != null && !hasGroundReference)
            {
                lastGroundTransformPosition = groundTransform.position;
                hasGroundReference = true;
            }

            ProbeWalls();
        }

        void ProbeWalls()
        {
            wallOrigin = centre;
            wallSize = new Vector2(Mathf.Max(0.0001f, size.x - 2f * skin), Mathf.Max(0.0001f, size.y * wallProbeHeight));
            wallDistance = skin + wallProbeDistance;

            int previous = wallNormalX;

            leftWallHit = ProbeWall(-1f, out float leftDistance, out Vector2 leftNormal);
            rightWallHit = ProbeWall(1f, out float rightDistance, out Vector2 rightNormal);

            // Between two walls, the closer one wins.
            if (leftWallHit && rightWallHit)
            {
                wallNormalX = leftDistance <= rightDistance ? -1 : 1;
                wallNormal = leftDistance <= rightDistance ? leftNormal : rightNormal;
            }
            else if (leftWallHit)
            {
                wallNormalX = -1;
                wallNormal = leftNormal;
            }
            else if (rightWallHit)
            {
                wallNormalX = 1;
                wallNormal = rightNormal;
            }
            else
            {
                wallNormalX = 0;
                wallNormal = zero2;
            }

            if (wallNormalX != previous)
            {
                lastNudge = 0f;
            }
        }

        bool ProbeWall(float dir, out float hitDistance, out Vector2 hitNormal)
        {
            Vector2 castDir = new Vector2(dir, 0f);
            hitDistance = float.MaxValue;
            hitNormal = zero2;

            int count = Sweep(centre, wallSize, castDir, wallDistance, (int)wallLayer | (int)groundLayer);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hitBuffer[i];
                if (hit.collider == null || hit.collider.isTrigger)
                {
                    continue;
                }

                if (hit.normal.x * dir >= -0.5f)
                {
                    continue;
                }

                if (hit.distance < hitDistance)
                {
                    hitDistance = hit.distance;
                    hitNormal = hit.normal;
                }
            }

            return hitDistance < float.MaxValue;
        }

        /// <summary>Spec 9, upward only.</summary>
        public bool TryCornerNudge(float maxUpDistance)
        {
            lastNudge = 0f;

            if (maxUpDistance <= 0f || blockSign == 0)
            {
                return false;
            }

            if (remainingPlanarDistance > Config.MaxDepenetrationDepth)
            {
                // Too far to be a corner; this is a wall.
                return false;
            }

            Vector2 dir = new Vector2(blockSign, 0f);
            Vector2 sweepSize = new Vector2(size.x, Mathf.Max(0.0001f, size.y - 2f * skin));

            float reach = remainingPlanarDistance + 2f * skin;

            Vector2 nudged = centre + Vector2.up * maxUpDistance;
            if (!IsHeadroomClear(maxUpDistance) || !IsPlanarClear(nudged, sweepSize, dir, reach))
            {
                return false;
            }

            // Cast down past the lip to find how far the body has to rise to clear it.
            float lift = maxUpDistance;
            int count = Sweep(nudged + dir * reach, sweepSize, Vector2.down, maxUpDistance, (int)wallLayer | (int)groundLayer);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hitBuffer[i];
                if (hit.collider == null || hit.collider.isTrigger || hit.normal.y < minGroundNormalY)
                {
                    continue;
                }

                if (hit.distance < best)
                {
                    best = hit.distance;
                }
            }

            if (best < float.MaxValue)
            {
                lift = Mathf.Min(maxUpDistance - best + 2f * skin, maxUpDistance);
            }

            Vector2 target = centre + Vector2.up * lift;

            if (!IsPlanarClear(target, sweepSize, dir, reach))
            {
                return false;
            }

            position.y += lift;
            lastNudge = lift;
            cornerBoxCentre = target;
            cornerBoxSize = sweepSize;
            cornerCandidate = true;
            ApplyTransform();
            MeasureBody();

            return lift > 1e-5f;
        }

        bool IsHeadroomClear(float distance)
        {
            Vector2 probe = new Vector2(Mathf.Max(0.0001f, size.x - 2f * skin), size.y);
            int count = Sweep(centre, probe, Vector2.up, distance, (int)wallLayer | (int)groundLayer);
            for (int i = 0; i < count; i++)
            {
                if (IsSolid(hitBuffer[i]) && hitBuffer[i].normal.y < -0.5f)
                {
                    return false;
                }
            }

            return true;
        }

        bool IsPlanarClear(Vector2 origin, Vector2 probeSize, Vector2 dir, float distance)
        {
            int count = Sweep(origin, probeSize, dir, distance, (int)wallLayer | (int)groundLayer);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hitBuffer[i];
                if (hit.collider == null || hit.collider.isTrigger)
                {
                    continue;
                }

                if (Mathf.Abs(hit.normal.x) < 0.5f)
                {
                    continue;
                }

                // A wall behind the body must not block the nudge.
                if (hit.normal.x * dir.x < 0f)
                {
                    return false;
                }
            }

            return true;
        }

        void CarryWithPlatform()
        {
            platformDelta = Vector3.zero;

            if (!carryWithPlatform || !grounded || groundTransform == null || !hasGroundReference)
            {
                return;
            }

            Vector3 current = groundTransform.position;
            Vector3 delta = current - lastGroundTransformPosition;
            delta.z = 0f;
            lastGroundTransformPosition = current;

            if (delta.sqrMagnitude < 1e-10f)
            {
                return;
            }

            platformDelta = delta;
            position += delta;
            ApplyTransform();
            MeasureBody();
        }

        public bool IsOnMovingPlatform
        {
            get => grounded && groundTransform != null && platformDelta.sqrMagnitude > 1e-10f;
        }

        public void Teleport(Vector3 worldPosition)
        {
            position = worldPosition;
            blockSign = 0;
            remainingPlanarDistance = 0f;
            cornerCandidate = false;
            hasGroundReference = false;
            platformDelta = Vector3.zero;
            ApplyTransform();
            MeasureBody();
            RefreshSensors();
        }

        #endregion

        #region controls for tools

        public bool Subscribe(Action<MotorEvent> observer)
        {
            return machine != null && machine.AddEventObserver(observer);
        }

        public void Unsubscribe(Action<MotorEvent> observer)
        {
            machine?.RemoveEventObserver(observer);
        }

        public void Respawn(Vector3 worldPosition)
        {
            Respawn(worldPosition, MotorStateId.Grounded);
        }

        public void Respawn(Vector3 worldPosition, MotorStateId initial)
        {
            if (machine == null)
            {
                return;
            }

            facing = 1;
            lastNudge = 0f;
            cornerCandidate = false;
            machine.ResetTo(worldPosition, initial);
            ApplyTransform();
            MeasureBody();
            RefreshSensors();
        }

        public bool ApplyConfig(MotorConfig newConfig)
        {
            if (newConfig == null || machine == null)
            {
                return false;
            }

            if (ownsFallbackConfig && newConfig != config)
            {
                Destroy(config);
                ownsFallbackConfig = false;
            }

            config = newConfig;
            machine.ApplyConfig(newConfig);
            skin = machine.Config.SkinWidth;
            MeasureBody();
            RefreshSensors();
            return true;
        }

        public DebugInfo BuildDebugInfo()
        {
            DebugInfo info = default;
            info.BodyCentre = centre;
            info.BoxSize = size;
            info.GroundOrigin = groundOrigin;
            info.GroundSize = groundSize;
            info.GroundDistance = groundDistance;
            info.GroundHit = groundHit;
            info.GroundNormal = groundNormal;
            info.WallOrigin = wallOrigin;
            info.WallSize = wallSize;
            info.WallDistance = wallDistance;
            info.LeftWallHit = leftWallHit;
            info.RightWallHit = rightWallHit;
            info.WallNormal = wallNormal;
            info.CornerBoxCentre = cornerBoxCentre;
            info.CornerBoxSize = cornerBoxSize;
            info.CornerCandidate = cornerCandidate;
            info.NudgeApplied = lastNudge;
            return info;
        }

        public Vector2 BodyCentre => centre;
        public Vector2 BoxSize => size;
        public Rigidbody2D Rigidbody => body;
        public BoxCollider2D Collider => box;

        #endregion
    }
}
