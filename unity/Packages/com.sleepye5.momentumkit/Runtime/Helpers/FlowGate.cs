using UnityEngine;
using UnityEngine.Events;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// A door that opens when a FlowMeter comes near with enough flow. Opening switches off the
    /// blocking colliders; hook animation to the events.
    /// </summary>
    [AddComponentMenu("Momentum Kit/Flow Gate")]
    public sealed class FlowGate : MonoBehaviour
    {
        [Tooltip("Leave empty to use the first FlowMeter in the scene.")]
        [SerializeField] FlowMeter meter;
        [SerializeField, Range(0f, 1f)] float requiredFlow = 0.6f;
        [Tooltip("The meter has to be this close, in metres. Zero opens from anywhere.")]
        [SerializeField, Min(0f)] float openRadius = 6f;
        [Tooltip("Off closes the gate again once flow drops, after closeDelay and only when the body is outside openRadius.")]
        [SerializeField] bool stayOpen = true;
        [SerializeField, Min(0f)] float closeDelay = 1f;

        [Header("Blocking colliders")]
        [SerializeField] Collider2D[] colliders2D = new Collider2D[0];
        [SerializeField] Collider[] colliders3D = new Collider[0];

        [Header("Events")]
        public UnityEvent opened = new UnityEvent();
        public UnityEvent closed = new UnityEvent();

        float belowTimer;

        public bool IsOpen { get; private set; }
        public FlowMeter Meter { get => meter; set => meter = value; }
        public float RequiredFlow { get => requiredFlow; set => requiredFlow = Mathf.Clamp01(value); }

        void Start()
        {
            if (meter == null)
            {
                meter = FindAnyObjectByType<FlowMeter>();
            }

            SetBlocking(true);
        }

        void Update()
        {
            if (meter == null)
            {
                return;
            }

            bool near = openRadius <= 0f
                || (meter.transform.position - transform.position).sqrMagnitude <= openRadius * openRadius;
            bool enough = meter.CurrentFlow >= requiredFlow;

            if (!IsOpen)
            {
                if (near && enough)
                {
                    Open();
                }

                return;
            }

            if (stayOpen || enough)
            {
                belowTimer = 0f;
                return;
            }

            belowTimer += Time.deltaTime;

            // With a radius set, never close on top of the body.
            if (belowTimer >= closeDelay && (openRadius <= 0f || !near))
            {
                Close();
            }
        }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            belowTimer = 0f;
            SetBlocking(false);
            opened.Invoke();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            SetBlocking(true);
            closed.Invoke();
        }

        void SetBlocking(bool blocking)
        {
            foreach (Collider2D c in colliders2D)
            {
                if (c != null)
                {
                    c.enabled = blocking;
                }
            }

            foreach (Collider c in colliders3D)
            {
                if (c != null)
                {
                    c.enabled = blocking;
                }
            }
        }
    }
}
