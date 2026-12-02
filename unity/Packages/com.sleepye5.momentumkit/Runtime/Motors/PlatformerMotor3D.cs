using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>3D platformer motor: the shared state machine driving a CharacterController.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [AddComponentMenu("Momentum Kit/Platformer Motor 3D")]
    [DefaultExecutionOrder(-100)]
    public sealed class PlatformerMotor3D : MonoBehaviour, IMovementSurface, IPlatformerMotor, IRespawn
    {
        /// <summary>Probe geometry for the debug overlay.</summary>
        public struct DebugInfo
        {
            public Vector3 Feet;
            public Vector3 Centre;
            public Vector3 CapsuleTop;
            public float Radius;
            public Vector3 GroundOrigin;
            public float GroundDistance;
            public bool GroundHit;
            public Vector3 GroundNormal;
            public Vector3 LeftCastOrigin;
            public Vector3 LeftCastTop;
            public Vector3 RightCastOrigin;
            public Vector3 RightCastTop;
            public float WallDistance;
            public bool LeftWallHit;
            public bool RightWallHit;
            public Vector3 WallNormal;
            public Vector3 CornerCapsuleBottom;
            public Vector3 CornerCapsuleTop;
            public bool CornerCandidate;
            public float NudgeApplied;
            public Vector3 PlatformDelta;
        }

        [Header("Profile")]
        [Tooltip("Optional. Leave empty to run the shipped defaults.")]
        public MotorConfig config;

        [Header("Collision")]
        [Tooltip("Layers tested by the ground probe.")]
        [SerializeField] LayerMask groundLayer = ~0;
        [Tooltip("Layers tested by the side probes and the corner nudge.")]
        [SerializeField] LayerMask wallLayer = ~0;
        [Tooltip("Slots in the shared cast buffer. Extra hits are dropped.")]
        [SerializeField, Range(1, 32)] int queryBufferSize = 8;
        [Tooltip("Extra reach of the side probes past the skin, in metres.")]
        [SerializeField, Range(0f, 0.5f)] float wallProbeDistance = 0.08f;
        [Tooltip("Side probe height is trimmed by this fraction at both ends, so steps are not walls.")]
        [SerializeField, Range(0f, 0.5f)] float wallProbeTopTrim = 0.25f;
        [Tooltip("Minimum hit normal Y accepted as ground.")]
        [SerializeField, Range(0.1f, 1f)] float minGroundNormalY = 0.6f;
        [Tooltip("Move with the surface the body is standing on.")]
        [SerializeField] bool carryWithPlatform = true;

        [Header("Input")]
        [Tooltip("Read keyboard and gamepad. Turn off and call SetExternalInput from your own input code.")]
        [SerializeField] bool useBuiltInKeyboard = true;
        [SerializeField] KeyCode jumpKey = KeyCode.Space;
        [SerializeField] PadButton jumpButton = PadButton.South;
        [SerializeField] KeyCode dashKey = KeyCode.LeftShift;
        [SerializeField] PadButton dashButton = PadButton.West;
        [Tooltip("Rotate input by the reference camera's yaw. World axes are used when no camera is assigned.")]
        [SerializeField] bool alignInputToCamera = true;
        [SerializeField] Transform referenceCamera;
        [Tooltip("Dash with no input goes in the last movement direction.")]
        [SerializeField] bool dashUsesFacingOnEmptyInput = true;
        [Tooltip("When off the component never ticks itself; call Step instead.")]
        [SerializeField] bool driveFromUpdate = true;

        const float Diagonal = 0.70710678f;

        static readonly Vector3[] WallProbes =
        {
            Vector3.right, Vector3.left, Vector3.forward, Vector3.back,
            new Vector3(Diagonal, 0f, Diagonal), new Vector3(Diagonal, 0f, -Diagonal),
            new Vector3(-Diagonal, 0f, Diagonal), new Vector3(-Diagonal, 0f, -Diagonal)
        };

        MotorStateMachine machine;
        CharacterController controller;
        RaycastHit[] hitBuffer;

        // True when config was created here, so OnDestroy never destroys an authored asset.
        bool ownsFallbackConfig;

        Vector3 centre;
        Vector3 bottomSphere;
        Vector3 topSphere;
        float radius;
        float height;
        float skin = 0.01f;

        Vector2 facingDirection = Vector2.right;
        bool grounded;
        int wallNormalX;
        Vector3 blockDirection;
        float remainingPlanarDistance;

        float groundDistance;
        Vector3 groundNormal;
        float wallDistance;
        Vector3 wallProbeBottom;
        Vector3 wallProbeTop;
        bool leftWallHit;
        bool rightWallHit;
        Vector3 wallNormal;
        bool cornerCandidate;
        Vector3 cornerBottom;
        Vector3 cornerTop;
        float lastNudge;

        Collider groundCollider;
        Vector3 lastPlatformPosition;
        bool hasPlatformReference;
        Vector3 platformDelta;
        Vector3 platformVelocity;

        Vector2 externalMove;
        bool externalJumpPressed;
        bool externalJumpHeld;
        bool externalDashPressed;
        bool externalDashHeld;
        bool externalInputPending;
        bool jumpHeldPrevious;
        bool dashHeldPrevious;

        MotorFrameInput frameInput;

        public MotorSpace Space => MotorSpace.ThreeDimensional;
        public MotorConfig Config => machine != null ? machine.Config : config;
        public MotorStateMachine StateMachine => machine;
        public bool IsInitialised => machine != null && machine.IsInitialised;
        public MotorStateSnapshot Snapshot => machine != null ? machine.Snapshot : default;
        public MotorStateId StateId => machine != null ? machine.StateId : MotorStateId.Grounded;
        public Vector2 PlanarVelocity => machine != null ? machine.Context.PlanarVelocity : Vector2.zero;
        public float VerticalVelocity => machine != null ? machine.Context.VerticalVelocity : 0f;

        public bool IsGrounded => grounded;
        public int WallNormalX => wallNormalX;
        public Vector2 WallDirection { get; private set; }
        public bool DriveFromUpdate { get => driveFromUpdate; set => driveFromUpdate = value; }
        public int Facing => facingDirection.x >= 0f ? 1 : -1;
        public float SkinWidth => skin;
        public Vector3 PlatformDelta => platformDelta;
        public Vector3 PlatformVelocity => platformVelocity;
        public CharacterController Controller => controller;
        public bool IsOnMovingPlatform => grounded && platformDelta.sqrMagnitude > 1e-10f;

        public Vector3 WorldPosition
        {
            get => transform.position;
            set
            {
                MovePivot(value - transform.position);
                MeasureBody();
            }
        }

        void Awake()
        {
            hitBuffer = new RaycastHit[Mathf.Max(1, queryBufferSize)];
            controller = GetComponent<CharacterController>();
            controller.minMoveDistance = 0f;
            MeasureBody();

            if (config == null)
            {
                config = MotorConfig.Create();
                ownsFallbackConfig = true;
            }

            machine = new MotorStateMachine();
            machine.Initialise(config, this);
            skin = machine.Config.SkinWidth;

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
            if (!driveFromUpdate || !IsInitialised)
            {
                return;
            }

            CarryWithPlatform();
            BuildFrameInput();
            machine.UpdateFixed(Time.deltaTime, frameInput);
            ClearOneShotExternalInput();
            UpdateFacing();
        }

        public void Step(float deltaTime, in MotorFrameInput input)
        {
            if (!IsInitialised)
            {
                return;
            }

            CarryWithPlatform();
            machine.UpdateFixed(deltaTime, input);
            UpdateFacing();
        }

        #region Input

        void BuildFrameInput()
        {
            Vector2 move = Vector2.zero;
            bool jumpPressed = false;
            bool jumpHeld = false;
            bool dashPressed = false;
            bool dashHeld = false;

            if (useBuiltInKeyboard)
            {
                move = MotorInput.Move;

                if (alignInputToCamera && referenceCamera != null)
                {
                    move = LocomotionMath.BasisMove(referenceCamera.forward, referenceCamera.right, move);
                }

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

                jumpPressed |= externalJumpPressed;
                jumpHeld |= externalJumpHeld;
                dashPressed |= externalDashPressed;
                dashHeld |= externalDashHeld;
            }

            jumpHeldPrevious = jumpHeld;
            dashHeldPrevious = dashHeld;

            if (dashUsesFacingOnEmptyInput && dashPressed && move.sqrMagnitude <= 0.0001f)
            {
                move = facingDirection;
            }

            frameInput = new MotorFrameInput(move, jumpPressed, jumpHeld, dashPressed);
        }

        /// <summary>Drive the motor from your own input code. Press flags are consumed by the next frame.</summary>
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
            Vector2 planar = machine.Context.PlanarVelocity;
            if (planar.sqrMagnitude > 0.01f)
            {
                facingDirection = planar.normalized;
            }
        }

        #endregion

        #region Collision

        void MeasureBody()
        {
            Vector3 scale = transform.lossyScale;
            radius = Mathf.Max(0.01f, controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            height = Mathf.Max(radius * 2f, controller.height * Mathf.Abs(scale.y));
            centre = transform.position + Vector3.Scale(controller.center, scale);

            Vector3 halfSegment = Vector3.up * (height * 0.5f - radius);
            bottomSphere = centre - halfSegment;
            topSphere = centre + halfSegment;
        }

        // The CharacterController rests this far from whatever it touches, so every probe has to reach past it.
        float ContactGap => controller.skinWidth + skin;

        float ProbeRadius => Mathf.Max(0.01f, radius - skin);

        void MovePivot(Vector3 delta)
        {
            if (delta.sqrMagnitude < 1e-12f)
            {
                return;
            }

            if (controller.enabled)
            {
                controller.Move(delta);
            }
            else
            {
                transform.position += delta;
            }
        }

        // Skips the body's own controller: a cast that starts inside a collider reports it at distance zero.
        int CapsuleCast(Vector3 bottom, Vector3 top, Vector3 direction, float distance, int layerMask)
        {
            int count = Physics.CapsuleCastNonAlloc(bottom, top, ProbeRadius, direction, hitBuffer,
                Mathf.Max(0f, distance), layerMask, QueryTriggerInteraction.Ignore);

            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                if (hitBuffer[i].collider != controller)
                {
                    hitBuffer[kept++] = hitBuffer[i];
                }
            }

            return kept;
        }

        public MotorContact Move(Vector2 planarDelta, float verticalDelta)
        {
            Vector3 before = transform.position;
            Vector3 motion = new Vector3(planarDelta.x, verticalDelta, planarDelta.y);

            if (grounded && verticalDelta == 0f && groundNormal.y > 0f)
            {
                // Follow a downhill slope instead of stepping off it every tick.
                float slopeDelta = -(groundNormal.x * motion.x + groundNormal.z * motion.z) / groundNormal.y;
                motion.y = Mathf.Min(0f, slopeDelta);
            }

            CollisionFlags flags = controller.Move(motion);
            MeasureBody();

            Vector3 applied = transform.position - before;
            Vector2 actualPlanar = new Vector2(applied.x, applied.z);
            Vector2 residual = planarDelta - actualPlanar;

            bool blockedPlanar = (flags & CollisionFlags.Sides) != 0 && residual.sqrMagnitude > 1e-6f;
            bool blockedUp = (flags & CollisionFlags.Above) != 0 && motion.y > 0f;
            bool blockedDown = (flags & CollisionFlags.Below) != 0 && motion.y < 0f;

            blockDirection = blockedPlanar ? new Vector3(residual.x, 0f, residual.y).normalized : Vector3.zero;
            remainingPlanarDistance = blockedPlanar ? residual.magnitude : 0f;

            cornerCandidate = blockedPlanar && verticalDelta > 0f;
            if (cornerCandidate)
            {
                Vector3 lift = Vector3.up * Config.CornerCorrectionDistance;
                cornerBottom = bottomSphere + lift;
                cornerTop = topSphere + lift;
            }

            RefreshSensors();

            int blockSign = 0;
            if (blockedPlanar)
            {
                float axis = Mathf.Abs(residual.x) >= Mathf.Abs(residual.y) ? residual.x : residual.y;
                blockSign = axis > 0f ? 1 : -1;
            }

            return new MotorContact(blockedPlanar, blockedUp, blockedDown, blockSign,
                actualPlanar.magnitude, applied.y);
        }

        void RefreshSensors()
        {
            bool wasGrounded = grounded;
            Collider previousGround = groundCollider;

            groundDistance = ContactGap + skin;
            grounded = ProbeGround(out groundNormal, out groundCollider);

            if (grounded != wasGrounded)
            {
                lastNudge = 0f;
            }

            if (groundCollider == null || groundCollider != previousGround)
            {
                hasPlatformReference = false;
            }

            ProbeWalls();
        }

        bool ProbeGround(out Vector3 normal, out Collider surface)
        {
            normal = Vector3.zero;
            surface = null;

            int count = CapsuleCast(bottomSphere, topSphere, Vector3.down, groundDistance + skin, groundLayer);
            float best = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (hit.normal.y >= minGroundNormalY && hit.distance < best)
                {
                    best = hit.distance;
                    normal = hit.normal;
                    surface = hit.collider;
                }
            }

            return surface != null;
        }

        void ProbeWalls()
        {
            wallDistance = ContactGap + wallProbeDistance;

            Vector3 trim = Vector3.up * Mathf.Min(height * wallProbeTopTrim, height * 0.5f - radius);
            wallProbeBottom = bottomSphere + trim;
            wallProbeTop = topSphere - trim;

            float best = float.MaxValue;
            wallNormal = Vector3.zero;

            for (int i = 0; i < WallProbes.Length; i++)
            {
                if (ProbeWall(WallProbes[i], out float distance, out Vector3 normal) && distance < best)
                {
                    best = distance;
                    wallNormal = normal;
                }
            }

            WallDirection = new Vector2(-wallNormal.x, -wallNormal.z).normalized;
            wallNormalX = Mathf.Abs(WallDirection.x) > 0.5f ? (int)Mathf.Sign(WallDirection.x) : 0;
            leftWallHit = wallNormalX < 0;
            rightWallHit = wallNormalX > 0;
        }

        bool ProbeWall(Vector3 direction, out float hitDistance, out Vector3 hitNormal)
        {
            hitDistance = float.MaxValue;
            hitNormal = Vector3.zero;

            int count = CapsuleCast(wallProbeBottom, wallProbeTop, direction, wallDistance + skin, wallLayer | groundLayer);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];

                // Only a near-vertical face pointing back at the body is a wall.
                if (Vector3.Dot(hit.normal, direction) < -0.7f && hit.distance < hitDistance)
                {
                    hitDistance = hit.distance;
                    hitNormal = hit.normal;
                }
            }

            return hitDistance < float.MaxValue;
        }

        public bool TryCornerNudge(float maxUpDistance)
        {
            lastNudge = 0f;

            if (maxUpDistance <= 0f || blockDirection == Vector3.zero
                || remainingPlanarDistance > Config.MaxDepenetrationDepth)
            {
                return false;
            }

            float reach = remainingPlanarDistance + ContactGap;
            Vector3 up = Vector3.up * maxUpDistance;

            if (!IsPathClear(Vector3.up, Vector3.zero, maxUpDistance) || !IsPathClear(blockDirection, up, reach))
            {
                return false;
            }

            float lift = Mathf.Min(maxUpDistance, LiftToClearLedge(up + blockDirection * reach, maxUpDistance));
            MovePivot(Vector3.up * lift);
            MeasureBody();

            lastNudge = lift;
            cornerBottom = bottomSphere;
            cornerTop = topSphere;
            cornerCandidate = true;
            return true;
        }

        // Casts down from above the ledge to find how far the body has to rise to stand clear of it.
        float LiftToClearLedge(Vector3 offset, float maxUpDistance)
        {
            int count = CapsuleCast(bottomSphere + offset, topSphere + offset, Vector3.down, maxUpDistance,
                wallLayer | groundLayer);
            float best = maxUpDistance;

            for (int i = 0; i < count; i++)
            {
                if (hitBuffer[i].normal.y >= minGroundNormalY)
                {
                    best = Mathf.Min(best, hitBuffer[i].distance);
                }
            }

            return maxUpDistance - best + ContactGap;
        }

        bool IsPathClear(Vector3 direction, Vector3 offset, float distance)
        {
            int count = CapsuleCast(bottomSphere + offset, topSphere + offset, direction, distance,
                wallLayer | groundLayer);

            for (int i = 0; i < count; i++)
            {
                if (Vector3.Dot(hitBuffer[i].normal, direction) < -0.1f)
                {
                    return false;
                }
            }

            return true;
        }

        void CarryWithPlatform()
        {
            platformDelta = Vector3.zero;
            platformVelocity = Vector3.zero;

            if (!carryWithPlatform || !grounded || groundCollider == null)
            {
                hasPlatformReference = false;
                return;
            }

            Vector3 current = groundCollider.transform.position;
            Vector3 delta = current - lastPlatformPosition;
            lastPlatformPosition = current;

            if (!hasPlatformReference)
            {
                hasPlatformReference = true;
                return;
            }

            if (delta.sqrMagnitude < 1e-10f)
            {
                return;
            }

            platformDelta = delta;
            platformVelocity = Time.deltaTime > 1e-5f ? delta / Time.deltaTime : Vector3.zero;
            MovePivot(delta);
            MeasureBody();
        }

        public void Teleport(Vector3 worldPosition)
        {
            blockDirection = Vector3.zero;
            remainingPlanarDistance = 0f;
            cornerCandidate = false;
            platformDelta = Vector3.zero;
            platformVelocity = Vector3.zero;
            hasPlatformReference = false;

            // A CharacterController overwrites transform writes while it is enabled.
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = worldPosition;
            controller.enabled = wasEnabled;

            MeasureBody();
            RefreshSensors();
        }

        #endregion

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

            facingDirection = Vector2.right;
            lastNudge = 0f;
            machine.ResetTo(worldPosition, initial);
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
            info.Feet = centre - Vector3.up * (height * 0.5f);
            info.Centre = centre;
            info.CapsuleTop = centre + Vector3.up * (height * 0.5f);
            info.Radius = radius;
            info.GroundOrigin = info.Feet;
            info.GroundDistance = groundDistance;
            info.GroundHit = grounded;
            info.GroundNormal = groundNormal;
            info.LeftCastOrigin = wallProbeBottom + Vector3.left * wallDistance;
            info.LeftCastTop = wallProbeTop + Vector3.left * wallDistance;
            info.RightCastOrigin = wallProbeBottom + Vector3.right * wallDistance;
            info.RightCastTop = wallProbeTop + Vector3.right * wallDistance;
            info.WallDistance = wallDistance;
            info.LeftWallHit = leftWallHit;
            info.RightWallHit = rightWallHit;
            info.WallNormal = wallNormal;
            info.CornerCapsuleBottom = cornerBottom;
            info.CornerCapsuleTop = cornerTop;
            info.CornerCandidate = cornerCandidate;
            info.NudgeApplied = lastNudge;
            info.PlatformDelta = platformDelta;
            return info;
        }
    }
}
