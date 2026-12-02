using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// Third-person run and jump on a CharacterController, with a simple orbit camera you can
    /// replace.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [AddComponentMenu("Momentum Kit/Third Person Motor 3D")]
    public sealed class ThirdPersonMotor3D : MonoBehaviour, IRespawn
    {
        public enum MovementBasis
        {
            /// <summary>Stick forward follows the camera.</summary>
            CameraRelative,
            /// <summary>Stick forward is world north.</summary>
            WorldRelative,
        }

        public enum FacingMode
        {
            FaceMovement,
            /// <summary>Face aimTarget and strafe.</summary>
            FaceTarget,
            Fixed,
        }

        [Header("Speeds (metres per second)")]
        public float walkSpeed = 3.2f;
        public float runSpeed = 6.0f;

        [Header("Responsiveness")]
        [Tooltip("Rate of closing on the wanted velocity. Low values feel like ice.")]
        public float acceleration = 12f;
        [Tooltip("Rate of slowing when the input asks for less than the current speed.")]
        public float deceleration = 14f;
        [Tooltip("Rate used when the input points behind the body, i.e. a turnaround.")]
        public float turnAcceleration = 20f;
        [Tooltip("Stick rest position below this magnitude is treated as no input.")]
        [Range(0f, 0.5f)] public float inputDeadzone = 0.05f;

        [Header("Body rotation")]
        [Tooltip("400 to 700 looks athletic; below 200 the body lags its feet.")]
        public float turnDegreesPerSecond = 540f;
        public FacingMode facingMode = FacingMode.FaceMovement;
        [Tooltip("Used by FaceTarget.")]
        public Transform aimTarget;

        [Header("Jump and fall")]
        public float gravity = 24f;
        [Tooltip("Peak height of a jump, in metres.")]
        public float jumpHeight = 1.5f;
        public float maxFallSpeed = 40f;
        [Tooltip("Seconds after walking off a ledge during which a jump still works.")]
        public float coyoteTime = 0.12f;

        [Header("Camera")]
        [Tooltip("Leave empty to use Camera.main.")]
        public Camera viewCamera;
        [Tooltip("Stick forward follows this camera. Ignored under WorldRelative.")]
        public MovementBasis basis = MovementBasis.CameraRelative;
        [Tooltip("Camera position relative to the pivot.")]
        public Vector3 followOffset = new Vector3(0f, 1.9f, -4.2f);
        [Tooltip("Pivot position relative to the body.")]
        public Vector3 pivotOffset = new Vector3(0f, 1.2f, 0f);
        public float orbitDegreesPerPixel = 0.15f;
        public Vector2 pitchLimit = new Vector2(-35f, 60f);
        [Tooltip("Turn off to move the camera yourself.")]
        public bool driveCamera = true;

        [Header("Input")]
        [Tooltip("Turn off to drive the motor with SetExternalInput.")]
        public bool useBuiltInInput = true;
        public KeyCode jumpKey = KeyCode.Space;
        public PadButton jumpButton = PadButton.South;
        public KeyCode runKey = KeyCode.LeftShift;
        public PadButton runButton = PadButton.West;

        CharacterController controller;
        Camera cameraToUse;
        Vector2 planarVelocity;
        float verticalVelocity;
        bool wasGrounded;
        float orbitYaw;
        float orbitPitch;
        float bodyYaw;
        float coyoteTimer;

        Vector2 externalMove;
        Vector2 externalLook;
        bool externalJump;
        bool externalRun;
        bool externalInputPending;

        public event Action Jumped;
        public event Action<float> Landed;

        public Vector3 Velocity => new Vector3(planarVelocity.x, verticalVelocity, planarVelocity.y);
        public float HorizontalSpeed => planarVelocity.magnitude;
        public bool IsGrounded => controller != null && controller.isGrounded;
        public bool IsMoving => LocomotionMath.HasIntent(planarVelocity, 0.02f);
        public float YawDegrees => bodyYaw;

        /// <summary>Speed as a fraction of runSpeed, for a blend tree.</summary>
        public float SpeedFraction => runSpeed > 1e-5f
            ? Mathf.Clamp01(HorizontalSpeed / runSpeed)
            : 0f;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            cameraToUse = viewCamera != null ? viewCamera : Camera.main;
            bodyYaw = transform.eulerAngles.y;
            orbitYaw = bodyYaw;
            ReseedOrbit();
        }

        /// <summary>Start the orbit from the camera's current rotation.</summary>
        void ReseedOrbit()
        {
            if (cameraToUse == null)
            {
                orbitYaw = bodyYaw;
                orbitPitch = 0f;
                return;
            }

            Vector3 angles = cameraToUse.transform.rotation.eulerAngles;
            orbitYaw = angles.y;

            // Unity reports angles as 0..360; the limits are signed.
            orbitPitch = Mathf.Clamp(angles.x > 180f ? angles.x - 360f : angles.x, pitchLimit.x, pitchLimit.y);
        }

        void Update()
        {
            float deltaTime = Time.deltaTime;

            // The camera may be created after this body wakes up.
            if (cameraToUse == null || (viewCamera != null && cameraToUse != viewCamera))
            {
                Camera previous = cameraToUse;
                cameraToUse = viewCamera != null ? viewCamera : Camera.main;

                if (cameraToUse != null && cameraToUse != previous)
                {
                    ReseedOrbit();
                }
            }

            Vector2 move = Vector2.zero;
            Vector2 look = Vector2.zero;
            bool wantJump = false;
            bool wantRun = false;

            if (useBuiltInInput && !externalInputPending)
            {
                move = MotorInput.Move;
                look = MotorInput.Look;
                wantJump = MotorInput.Pressed(jumpKey, jumpButton);
                wantRun = MotorInput.Held(runKey, runButton);
            }
            else
            {
                move = externalMove;
                look = externalLook;
                wantJump = externalJump;
                wantRun = externalRun;
                externalLook = Vector2.zero;
                externalInputPending = false;
                externalJump = false;
            }

            Orbit(look);
            Step(move, wantRun, wantJump, deltaTime);
        }

        /// <summary>
        /// Drive one frame from your own input code. Call it every frame with useBuiltInInput
        /// off.
        /// </summary>
        public void SetExternalInput(Vector2 move, Vector2 lookDelta, bool jumpPressed, bool runHeld = false)
        {
            externalMove = move;
            externalLook = lookDelta;
            externalJump = jumpPressed;
            externalRun = runHeld;
            externalInputPending = true;
        }

        /// <summary>Jumps if grounded or inside the coyote window.</summary>
        public void Jump()
        {
            if (coyoteTimer <= 0f)
            {
                return;
            }

            coyoteTimer = 0f;
            verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
            Jumped?.Invoke();
        }

        void Orbit(Vector2 look)
        {
            if (look.sqrMagnitude > 0f)
            {
                orbitYaw += look.x * orbitDegreesPerPixel;
                orbitPitch = Mathf.Clamp(orbitPitch - look.y * orbitDegreesPerPixel, pitchLimit.x, pitchLimit.y);
            }

            if (!driveCamera || cameraToUse == null)
            {
                return;
            }

            Vector3 pivot = transform.position + pivotOffset;

            // No smoothing: a lagging orbit makes precise movement hard.
            cameraToUse.transform.position = pivot
                + Quaternion.Euler(orbitPitch, orbitYaw, 0f) * followOffset;
            cameraToUse.transform.rotation = Quaternion.LookRotation(pivot - cameraToUse.transform.position);
        }

        public void Respawn(Vector3 worldPosition)
        {
            // A CharacterController overwrites transform writes while it is enabled.
            controller.enabled = false;
            transform.position = worldPosition;
            controller.enabled = true;

            planarVelocity = Vector2.zero;
            verticalVelocity = 0f;
        }

        void Step(Vector2 rawMove, bool wantRun, bool wantJump, float deltaTime)
        {
            Vector2 input = LocomotionMath.WithDeadzone(rawMove, inputDeadzone);
            float speed = wantRun ? runSpeed : walkSpeed;
            Vector2 desired = Desired(input) * speed;

            planarVelocity = LocomotionMath.Drive(planarVelocity, desired, acceleration, deceleration,
                turnAcceleration, deltaTime);

            Face(desired, deltaTime);

            coyoteTimer = IsGrounded ? coyoteTime : Mathf.Max(0f, coyoteTimer - deltaTime);

            verticalVelocity = LocomotionMath.ApplyGravity(verticalVelocity, gravity, deltaTime, maxFallSpeed);

            if (IsGrounded && verticalVelocity < 0f)
            {
                // Keep a small downward push instead of saving up fall speed.
                verticalVelocity = -0.5f;
            }

            if (wantJump)
            {
                Jump();
            }

            float fallSpeed = -verticalVelocity;
            CollisionFlags flags = controller.Move(Velocity * deltaTime);
            if (controller.isGrounded && !wasGrounded && fallSpeed > 1f)
            {
                Landed?.Invoke(fallSpeed);
            }

            wasGrounded = controller.isGrounded;
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
            }
        }

        void Face(Vector2 desired, float deltaTime)
        {
            if (facingMode == FacingMode.Fixed)
            {
                return;
            }

            float target = bodyYaw;

            if (facingMode == FacingMode.FaceTarget && aimTarget != null)
            {
                Vector3 toTarget = aimTarget.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 1e-5f)
                {
                    target = Quaternion.LookRotation(toTarget).eulerAngles.y;
                }
            }
            else if (desired.sqrMagnitude > 1e-4f)
            {
                target = Mathf.Atan2(desired.x, desired.y) * Mathf.Rad2Deg;
            }
            else
            {
                // No input: keep the current facing.
                return;
            }

            bodyYaw = LocomotionMath.TurnToward(bodyYaw, target, turnDegreesPerSecond, deltaTime);
            transform.rotation = Quaternion.Euler(0f, bodyYaw, 0f);
        }

        Vector2 Desired(Vector2 input)
        {
            if (basis == MovementBasis.WorldRelative)
            {
                return LocomotionMath.ClampToCircle(input, 1f);
            }

            Transform view = cameraToUse != null ? cameraToUse.transform : transform;
            return LocomotionMath.BasisMove(view.forward, view.right, input);
        }
    }
}
