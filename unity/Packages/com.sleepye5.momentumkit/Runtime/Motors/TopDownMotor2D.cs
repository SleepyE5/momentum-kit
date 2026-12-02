using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>2D top-down movement on a kinematic Rigidbody2D, with box casts for collision.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [AddComponentMenu("Momentum Kit/Top-Down Motor 2D")]
    public sealed class TopDownMotor2D : MonoBehaviour, IRespawn
    {
        public enum MovementBasis
        {
            /// <summary>Stick forward is world up.</summary>
            World,
            /// <summary>Stick forward follows the camera.</summary>
            CameraRelative,
        }

        public enum FacingMode
        {
            None,
            FaceMovement,
            /// <summary>Face aimTarget while moving freely.</summary>
            FaceTarget,
        }

        [Header("Speeds (metres per second)")]
        [Tooltip("Set this first.")]
        public float moveSpeed = 4.5f;
        [Tooltip("Applied while the sprint key is held.")]
        public float sprintMultiplier = 1.55f;

        [Header("Responsiveness")]
        [Tooltip("Rate of closing on the wanted velocity. Low values feel like ice.")]
        public float acceleration = 16f;
        [Tooltip("Rate of slowing when the input asks for less than the current speed.")]
        public float deceleration = 18f;
        [Tooltip("Rate used when the input points behind the body, i.e. a turnaround.")]
        public float turnAcceleration = 26f;
        [Tooltip("Stick rest position below this magnitude is treated as no input.")]
        [Range(0f, 0.5f)] public float inputDeadzone = 0.05f;

        [Header("Rotation")]
        public FacingMode facingMode = FacingMode.FaceMovement;
        [Tooltip("Zero freezes the facing; a very large value snaps it.")]
        public float turnDegreesPerSecond = 720f;
        [Tooltip("Used by FaceTarget.")]
        public Transform aimTarget;
        [Tooltip("90 for a sprite drawn facing up, 0 for one drawn facing right.")]
        public float artForwardOffset = 90f;

        [Header("Collision")]
        [Tooltip("Layers that block the body. Its own collider is always ignored.")]
        public LayerMask wallLayer = ~0;
        [Tooltip("Gap kept from walls, in metres.")]
        [SerializeField, Range(0f, 0.1f)] float skinWidth = 0.01f;
        [Tooltip("Slots in the shared cast buffer. Extra hits are dropped.")]
        [SerializeField, Range(1, 32)] int queryBufferSize = 8;

        [Header("Input")]
        [Tooltip("Turn off to drive the motor with SetExternalInput.")]
        public bool useBuiltInInput = true;
        public KeyCode sprintKey = KeyCode.LeftShift;
        public PadButton sprintButton = PadButton.West;
        [Tooltip("Which way stick forward points.")]
        public MovementBasis basis = MovementBasis.World;
        [Tooltip("Rotates the movement axes, in degrees. For isometric views.")]
        [Range(-180f, 180f)] public float basisSkew = 0f;

        Rigidbody2D body;
        BoxCollider2D box;
        Transform cameraTransform;
        RaycastHit2D[] hitBuffer;
        Vector2 position;
        Vector2 size;
        Vector2 colliderOffset;
        Vector2 planarVelocity;
        float angleDegrees;

        Vector2 externalMove;
        bool externalSprint;
        bool externalInputPending;

        public Vector2 Velocity => planarVelocity;
        public float Speed => planarVelocity.magnitude;
        public bool IsMoving => LocomotionMath.HasIntent(planarVelocity, 0.02f);
        public float SpeedFraction => moveSpeed > 1e-5f ? Mathf.Clamp01(Speed / (moveSpeed * sprintMultiplier)) : 0f;

        public Vector2 WorldPosition
        {
            get => body != null ? body.position : position;
            set
            {
                if (body != null)
                {
                    body.position = value;
                    position = value;
                }
            }
        }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hitBuffer = new RaycastHit2D[Mathf.Max(1, queryBufferSize)];

            box = GetComponent<BoxCollider2D>();
            if (box == null)
            {
                box = gameObject.AddComponent<BoxCollider2D>();
            }

            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            cameraTransform = Camera.main != null ? Camera.main.transform : null;
            MeasureShape();
            position = body.position;
            angleDegrees = transform.eulerAngles.z;
        }

        /// <summary>Use this instead of writing the transform; the motor keeps its own position.</summary>
        public void Teleport(Vector2 worldPosition)
        {
            position = worldPosition;
            body.position = worldPosition;
        }

        public void Respawn(Vector3 worldPosition)
        {
            Teleport(worldPosition);
            planarVelocity = Vector2.zero;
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

        void Step(Vector2 input, bool sprint, float deltaTime)
        {
            MeasureShape();

            Vector2 desired = DesiredDirection(input) * (moveSpeed * (sprint ? sprintMultiplier : 1f));

            planarVelocity = LocomotionMath.Drive(planarVelocity, desired, acceleration, deceleration,
                turnAcceleration, deltaTime);

            Rotate(desired, deltaTime);

            Vector2 delta = planarVelocity * deltaTime;
            Vector2 moved = position;

            // One axis at a time, so the body slides along a wall instead of sticking to it.
            float allowedX = AllowedDistance(moved + colliderOffset, SignX(delta.x), Mathf.Abs(delta.x));
            moved.x += delta.x > 0f ? allowedX : -allowedX;

            float allowedY = AllowedDistance(moved + colliderOffset, SignY(delta.y), Mathf.Abs(delta.y));
            moved.y += delta.y > 0f ? allowedY : -allowedY;

            // A blocked axis loses its speed.
            if (allowedX < Mathf.Abs(delta.x))
            {
                planarVelocity.x = 0f;
            }

            if (allowedY < Mathf.Abs(delta.y))
            {
                planarVelocity.y = 0f;
            }

            if (moved != position)
            {
                position = moved;
                body.MovePosition(position);
            }

            if (facingMode != FacingMode.None)
            {
                body.MoveRotation(Quaternion.Euler(0f, 0f, angleDegrees));
            }
        }

        Vector2 DesiredDirection(Vector2 input)
        {
            if (basis == MovementBasis.CameraRelative && cameraTransform != null)
            {
                Vector2 up = Project(cameraTransform.up);
                Vector2 right = Project(cameraTransform.right);

                if (up.sqrMagnitude > 1e-5f && right.sqrMagnitude > 1e-5f)
                {
                    input = up.normalized * input.y + right.normalized * input.x;
                }
            }

            if (basisSkew != 0f)
            {
                input = Quaternion.Euler(0f, 0f, basisSkew) * input;
            }

            return LocomotionMath.ClampToCircle(input, 1f);
        }

        static Vector2 Project(Vector3 direction)
        {
            return new Vector2(direction.x, direction.y);
        }

        void Rotate(Vector2 desired, float deltaTime)
        {
            float target = angleDegrees;

            if (facingMode == FacingMode.None)
            {
                return;
            }

            if (facingMode == FacingMode.FaceTarget && aimTarget != null)
            {
                Vector3 toTarget = aimTarget.position - (Vector3)position;
                float magnitude = Mathf.Sqrt(toTarget.x * toTarget.x + toTarget.y * toTarget.y);
                if (magnitude > 1e-4f)
                {
                    target = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
                }
            }
            else if (desired.sqrMagnitude > 1e-4f)
            {
                target = Mathf.Atan2(desired.y, desired.x) * Mathf.Rad2Deg;
            }
            else
            {
                return;
            }

            angleDegrees = LocomotionMath.TurnToward(angleDegrees, target - artForwardOffset,
                turnDegreesPerSecond, deltaTime);
        }

        void MeasureShape()
        {
            Vector3 lossy = transform.lossyScale;
            float sx = Mathf.Abs(lossy.x) < 1e-5f ? 1f : Mathf.Abs(lossy.x);
            float sy = Mathf.Abs(lossy.y) < 1e-5f ? 1f : Mathf.Abs(lossy.y);
            size = new Vector2(Mathf.Max(0.0001f, box.size.x * sx), Mathf.Max(0.0001f, box.size.y * sy));
            colliderOffset = new Vector2(box.offset.x * sx, box.offset.y * sy);
        }

        static Vector2 SignX(float value)
        {
            return value > 0f ? Vector2.right : -Vector2.right;
        }

        static Vector2 SignY(float value)
        {
            return value > 0f ? Vector2.up : -Vector2.up;
        }

        float AllowedDistance(Vector2 centre, Vector2 direction, float distance)
        {
            // Short steps must not count as blocked, or a body starting from rest never gets going.
            if (distance <= 0f)
            {
                return 0f;
            }

            int count = Sweep(centre, direction, distance);
            float allowed = distance;

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hitBuffer[i];
                if (hit.collider == null || hit.collider.isTrigger)
                {
                    continue;
                }

                // Only a face pointing back at the body is a wall.
                if (Vector2.Dot(hit.normal, direction) >= 0f)
                {
                    continue;
                }

                float stop = hit.distance - skinWidth;
                if (stop < allowed)
                {
                    allowed = stop;
                }
            }

            return Mathf.Max(0f, allowed);
        }

#pragma warning disable CS0618 // BoxCastNonAlloc is obsolete but is the documented non-allocating cast.
        int Sweep(Vector2 centre, Vector2 direction, float distance)
        {
            // Cast at the body's angle, because the collider turns with it.
            int raw = Physics2D.BoxCastNonAlloc(centre, size, angleDegrees, direction, hitBuffer, distance,
                wallLayer);

            // A cast that starts inside the body's own collider reports it at distance zero, so drop it.
            int kept = 0;
            for (int i = 0; i < raw; i++)
            {
                Collider2D hitCollider = hitBuffer[i].collider;
                if (hitCollider != null && !ReferenceEquals(hitCollider, box))
                {
                    hitBuffer[kept] = hitBuffer[i];
                    kept++;
                }
            }

            return kept;
        }
#pragma warning restore CS0618
    }
}
