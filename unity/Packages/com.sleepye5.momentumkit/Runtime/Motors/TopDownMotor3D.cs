using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// 3D top-down movement on a CharacterController, with optional gravity and direction
    /// snapping.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [AddComponentMenu("Momentum Kit/Top-Down Motor 3D")]
    public sealed class TopDownMotor3D : MonoBehaviour, IRespawn
    {
        public enum FacingMode
        {
            None,
            FaceMovement,
            /// <summary>Face aimTarget while moving freely.</summary>
            FaceTarget,
        }

        public enum MovementBasis
        {
            /// <summary>Stick forward is world north.</summary>
            World,
            /// <summary>Stick forward follows the camera.</summary>
            CameraRelative,
        }

        [Header("Speeds (metres per second)")]
        public float moveSpeed = 4.2f;
        public float sprintMultiplier = 1.5f;

        [Header("Responsiveness")]
        [Tooltip("Rate of closing on the wanted velocity.")]
        public float acceleration = 18f;
        [Tooltip("Rate of slowing when the input asks for less than the current speed.")]
        public float deceleration = 20f;
        [Tooltip("Rate used when the input points behind the body, i.e. a turnaround.")]
        public float turnAcceleration = 30f;
        [Tooltip("Stick rest position below this magnitude is treated as no input.")]
        [Range(0f, 0.5f)] public float inputDeadzone = 0.05f;

        [Header("Direction")]
        public MovementBasis basis = MovementBasis.World;
        [Tooltip("Round the heading to the nearest 45 degrees.")]
        public bool snapToEightDirections = false;
        [Tooltip("With the option above, round to 90 degrees instead.")]
        public bool snapToFourDirections = false;

        [Header("Rotation")]
        public FacingMode facingMode = FacingMode.FaceMovement;
        [Tooltip("Zero freezes the facing; a very large value snaps it.")]
        public float turnDegreesPerSecond = 540f;
        [Tooltip("Used by FaceTarget.")]
        public Transform aimTarget;
        [Tooltip("0 if the model faces +Z.")]
        public float artForwardOffset = 0f;

        [Header("Vertical")]
        [Tooltip("Turn off for a body that never leaves the floor.")]
        public bool useGravity = true;
        public float gravity = 24f;
        public float maxFallSpeed = 40f;

        [Header("Input")]
        [Tooltip("Turn off to drive the motor with SetExternalInput.")]
        public bool useBuiltInInput = true;
        public KeyCode sprintKey = KeyCode.LeftShift;
        public PadButton sprintButton = PadButton.West;

        CharacterController controller;
        Transform cameraTransform;
        Vector2 planarVelocity;
        float verticalVelocity;
        bool wasGrounded;
        float bodyYaw;

        Vector2 externalMove;
        bool externalSprint;
        bool externalInputPending;

        public event Action<float> Landed;

        public Vector3 Velocity => new Vector3(planarVelocity.x, verticalVelocity, planarVelocity.y);
        public float HorizontalSpeed => planarVelocity.magnitude;
        public bool IsGrounded => controller != null && controller.isGrounded;
        public bool IsMoving => LocomotionMath.HasIntent(planarVelocity, 0.02f);
        public float YawDegrees => bodyYaw;
        public float SpeedFraction => moveSpeed > 1e-5f
            ? Mathf.Clamp01(HorizontalSpeed / (moveSpeed * sprintMultiplier))
            : 0f;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            cameraTransform = Camera.main != null ? Camera.main.transform : null;
            bodyYaw = transform.eulerAngles.y;
        }

        void Update()
        {
            float deltaTime = Time.deltaTime;
            Vector2 move = Vector2.zero;
            bool sprint = false;

            // The camera may be created after this body wakes up.
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (useBuiltInInput && !externalInputPending)
            {
                move = MotorInput.Move;
                sprint = MotorInput.Held(sprintKey, sprintButton);
            }
            else
            {
                move = externalMove;
                sprint = externalSprint;
                externalInputPending = false;
            }

            Step(LocomotionMath.WithDeadzone(move, inputDeadzone), sprint, deltaTime);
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

        void Step(Vector2 input, bool sprint, float deltaTime)
        {
            Vector2 desired = Desired(input) * (moveSpeed * (sprint ? sprintMultiplier : 1f));

            planarVelocity = LocomotionMath.Drive(planarVelocity, desired, acceleration, deceleration,
                turnAcceleration, deltaTime);

            Rotate(desired, deltaTime);

            if (useGravity)
            {
                verticalVelocity = LocomotionMath.ApplyGravity(verticalVelocity, gravity, deltaTime, maxFallSpeed);

                if (controller.isGrounded && verticalVelocity < 0f)
                {
                    // Keep a small downward push instead of saving up fall speed.
                    verticalVelocity = -0.5f;
                }
            }
            else
            {
                // Still press into the floor, or isGrounded never reads true.
                verticalVelocity = controller.isGrounded ? -0.5f : 0f;
            }

            float fallSpeed = -verticalVelocity;
            controller.Move(Velocity * deltaTime);
            if (controller.isGrounded && !wasGrounded && fallSpeed > 1f)
            {
                Landed?.Invoke(fallSpeed);
            }

            wasGrounded = controller.isGrounded;
        }

        /// <summary>
        /// Drive one frame from your own input code. Call it every frame with useBuiltInInput
        /// off.
        /// </summary>
        public void SetExternalInput(Vector2 move, bool sprintHeld = false)
        {
            externalMove = move;
            externalSprint = sprintHeld;
            externalInputPending = true;
        }

        Vector2 Desired(Vector2 input)
        {
            Vector2 direction = input;

            if (basis == MovementBasis.CameraRelative && cameraTransform != null)
            {
                direction = LocomotionMath.BasisMove(cameraTransform.forward, cameraTransform.right, input);
            }

            if (snapToEightDirections && direction.sqrMagnitude > 1e-6f)
            {
                // Snap the heading but keep the magnitude, so a half-tilted stick still walks.
                float step = snapToFourDirections ? 90f : 45f;
                float angle = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
                float snapped = Mathf.Round(angle / step) * step;
                Vector2 unit = new Vector2(Mathf.Sin(snapped * Mathf.Deg2Rad), Mathf.Cos(snapped * Mathf.Deg2Rad));
                direction = unit * Mathf.Min(1f, direction.magnitude);
            }

            return direction;
        }

        void Rotate(Vector2 desired, float deltaTime)
        {
            if (facingMode == FacingMode.None)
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
                    target = Quaternion.LookRotation(toTarget).eulerAngles.y - artForwardOffset;
                }
            }
            else if (desired.sqrMagnitude > 1e-4f)
            {
                target = Mathf.Atan2(desired.x, desired.y) * Mathf.Rad2Deg - artForwardOffset;
            }
            else
            {
                return;
            }

            bodyYaw = LocomotionMath.TurnToward(bodyYaw, target, turnDegreesPerSecond, deltaTime);
            transform.rotation = Quaternion.Euler(0f, bodyYaw, 0f);
        }
    }
}
