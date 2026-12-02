using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// First-person walk, run, crouch, jump and mouse look on a CharacterController. The view camera
    /// should be a child of the body.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [AddComponentMenu("Momentum Kit/First Person Motor 3D")]
    public sealed class FirstPersonMotor3D : MonoBehaviour, IRespawn
    {
        [Header("Speeds (metres per second)")]
        [Tooltip("Set this first.")]
        public float walkSpeed = 2.4f;
        public float runSpeed = 5.2f;
        public float crouchSpeed = 1.3f;

        [Header("Responsiveness")]
        [Tooltip("Rate of closing on the wanted velocity. Low values feel like ice.")]
        public float acceleration = 14f;
        [Tooltip("Rate of slowing when the input asks for less than the current speed.")]
        public float deceleration = 16f;
        [Tooltip("Used when the input points behind the body. Keep it higher than the two above.")]
        public float turnAcceleration = 22f;
        [Tooltip("Stick rest position below this magnitude is treated as no input.")]
        [Range(0f, 0.5f)] public float inputDeadzone = 0.05f;

        [Header("Jump and fall")]
        public float gravity = 24f;
        [Tooltip("Peak height of a jump, in metres.")]
        public float jumpHeight = 1.25f;
        public float maxFallSpeed = 40f;

        [Header("Crouch")]
        public float standHeight = 1.8f;
        public float crouchHeight = 1.0f;
        [Tooltip("Metres per second the capsule grows or shrinks.")]
        public float heightChangeSpeed = 6f;

        [Header("Look")]
        [Tooltip("Leave empty to use Camera.main. It should be a child of this body.")]
        public Camera viewCamera;
        public float yawDegreesPerPixel = 0.12f;
        public float pitchDegreesPerPixel = 0.12f;
        [Tooltip("Pitch limits. 85 rather than 90: straight down flips the camera's up vector.")]
        public Vector2 pitchLimit = new Vector2(-85f, 85f);

        [Header("Input")]
        [Tooltip("Turn off to drive the motor with SetExternalInput.")]
        public bool useBuiltInInput = true;
        public KeyCode jumpKey = KeyCode.Space;
        public PadButton jumpButton = PadButton.South;
        public KeyCode runKey = KeyCode.LeftShift;
        public PadButton runButton = PadButton.West;
        public KeyCode crouchKey = KeyCode.LeftControl;
        public PadButton crouchButton = PadButton.East;

        CharacterController controller;
        Camera cameraToUse;
        float cameraStandY;
        Vector2 planarVelocity;
        float verticalVelocity;
        bool wasGrounded;
        float yawDegrees;
        float pitchDegrees;
        float currentHeight;

        Vector2 externalMove;
        Vector2 externalLook;
        bool externalJump;
        bool externalRun;
        bool externalCrouch;
        bool externalInputPending;

        public event Action Jumped;
        public event Action<float> Landed;

        public Vector3 Velocity => new Vector3(planarVelocity.x, verticalVelocity, planarVelocity.y);
        public bool IsGrounded => controller != null && controller.isGrounded;
        public bool IsCrouching { get; private set; }
        public float YawDegrees => yawDegrees;
        public float PitchDegrees => pitchDegrees;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            BindCamera();
            currentHeight = controller.height;
            IsCrouching = false;

            yawDegrees = transform.eulerAngles.y;
            float startPitch = cameraToUse != null ? cameraToUse.transform.localEulerAngles.x : 0f;

            // Unity reports angles as 0..360; the limits are signed.
            pitchDegrees = Mathf.Clamp(Unwrap(startPitch), pitchLimit.x, pitchLimit.y);
        }

        void BindCamera()
        {
            if (cameraToUse != null && (viewCamera == null || cameraToUse == viewCamera))
            {
                return;
            }

            cameraToUse = viewCamera != null ? viewCamera : Camera.main;
            if (cameraToUse != null)
            {
                cameraStandY = cameraToUse.transform.localPosition.y;
            }
        }

        static float Unwrap(float degrees)
        {
            return degrees > 180f ? degrees - 360f : degrees;
        }

        void Update()
        {
            float deltaTime = Time.deltaTime;

            // The camera may be created after this body wakes up.
            BindCamera();

            Vector2 move = Vector2.zero;
            Vector2 look = Vector2.zero;
            bool wantJump = false;
            bool wantRun = false;
            bool wantCrouch = false;

            if (useBuiltInInput && !externalInputPending)
            {
                move = MotorInput.Move;
                look = MotorInput.Look;
                wantJump = MotorInput.Pressed(jumpKey, jumpButton);
                wantRun = MotorInput.Held(runKey, runButton);
                wantCrouch = MotorInput.Held(crouchKey, crouchButton);
            }
            else
            {
                move = externalMove;
                look = externalLook;
                wantJump = externalJump;
                wantRun = externalRun;
                wantCrouch = externalCrouch;
                externalLook = Vector2.zero;
                externalInputPending = false;
                externalJump = false;
            }

            Look(look);
            Crouch(wantCrouch, deltaTime);
            Step(move, wantRun, wantJump, deltaTime);
        }

        /// <summary>
        /// Drive one frame from your own input code. Call it every frame with useBuiltInInput
        /// off.
        /// </summary>
        public void SetExternalInput(Vector2 move, Vector2 lookDelta, bool jumpPressed,
            bool runHeld = false, bool crouchHeld = false)
        {
            externalMove = move;
            externalLook = lookDelta;
            externalJump = jumpPressed;
            externalRun = runHeld;
            externalCrouch = crouchHeld;
            externalInputPending = true;
        }

        void Look(Vector2 look)
        {
            if (look.sqrMagnitude > 0f)
            {
                yawDegrees += look.x * yawDegreesPerPixel;
                pitchDegrees = Mathf.Clamp(pitchDegrees - look.y * pitchDegreesPerPixel,
                    pitchLimit.x, pitchLimit.y);
            }

            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            if (cameraToUse != null)
            {
                cameraToUse.transform.localRotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            }
        }

        void Crouch(bool wantCrouch, float deltaTime)
        {
            IsCrouching = wantCrouch || !HasRoomToStand();
            float target = IsCrouching ? crouchHeight : standHeight;

            // Keep the bottom of the capsule at the transform so the feet stay put.
            float next = Mathf.MoveTowards(currentHeight, target, heightChangeSpeed * deltaTime);

            controller.height = next;
            controller.center = new Vector3(0f, next * 0.5f, 0f);
            currentHeight = next;

            if (cameraToUse != null && cameraToUse.transform.IsChildOf(transform))
            {
                Vector3 eye = cameraToUse.transform.localPosition;
                eye.y = cameraStandY - Mathf.Max(0f, standHeight - next);
                cameraToUse.transform.localPosition = eye;
            }
        }

        bool HasRoomToStand()
        {
            float missing = standHeight - currentHeight;
            if (missing <= 0f)
            {
                return true;
            }

            // A single cast ignores colliders it starts inside, including the body's own.
            Vector3 topSphere = transform.position + Vector3.up * (currentHeight - controller.radius);
            return !Physics.SphereCast(topSphere, controller.radius * 0.95f, Vector3.up, out _,
                missing + controller.skinWidth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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
            float speed = IsCrouching ? crouchSpeed : (wantRun ? runSpeed : walkSpeed);

            Vector3 forward = cameraToUse != null ? cameraToUse.transform.forward : transform.forward;
            Vector3 right = cameraToUse != null ? cameraToUse.transform.right : transform.right;
            Vector2 planarInput = LocomotionMath.BasisMove(forward, right, input);

            Vector2 desired = planarInput * speed;
            planarVelocity = LocomotionMath.Drive(planarVelocity, desired, acceleration, deceleration,
                turnAcceleration, deltaTime);

            verticalVelocity = LocomotionMath.ApplyGravity(verticalVelocity, gravity, deltaTime, maxFallSpeed);

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                // Keep a small downward push instead of saving up fall speed.
                verticalVelocity = -0.5f;
            }

            if (wantJump && controller.isGrounded)
            {
                verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
                Jumped?.Invoke();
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
    }
}
