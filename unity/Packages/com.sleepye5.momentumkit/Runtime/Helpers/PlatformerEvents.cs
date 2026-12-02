using System;
using UnityEngine;
using UnityEngine.Events;

namespace SleepyE5.MomentumKit
{
    /// <summary>Platformer events as UnityEvents, for hooking up sound and animation in the Inspector.</summary>
    [AddComponentMenu("Momentum Kit/Platformer Events")]
    public sealed class PlatformerEvents : MonoBehaviour
    {
        [Serializable] public sealed class FloatEvent : UnityEvent<float> { }

        public UnityEvent jumped = new UnityEvent();
        public UnityEvent airJumped = new UnityEvent();
        [Tooltip("Passes the impact speed.")]
        public FloatEvent landed = new FloatEvent();
        public UnityEvent leftGround = new UnityEvent();
        public UnityEvent wallSlideStarted = new UnityEvent();
        public UnityEvent wallJumped = new UnityEvent();
        public UnityEvent dashStarted = new UnityEvent();
        public UnityEvent dashEnded = new UnityEvent();

        IPlatformerMotor motor;

        // Motors create their state machine in Awake, so this has to wait for Start.
        void Start()
        {
            motor = GetComponent<IPlatformerMotor>();
            motor.Subscribe(Forward);
        }

        void OnDestroy()
        {
            motor?.Unsubscribe(Forward);
        }

        void Forward(MotorEvent e)
        {
            switch (e.Type)
            {
                case MotorEventType.Jumped:
                    (e.IntA == 1 ? airJumped : jumped).Invoke();
                    break;
                case MotorEventType.Landed:
                    landed.Invoke(e.ValueA);
                    break;
                case MotorEventType.WallJumped:
                    wallJumped.Invoke();
                    break;
                case MotorEventType.DashStarted:
                    dashStarted.Invoke();
                    break;
                case MotorEventType.DashEnded:
                    dashEnded.Invoke();
                    break;
                case MotorEventType.StateChanged:
                    if (e.OldState == MotorStateId.Grounded)
                    {
                        leftGround.Invoke();
                    }

                    if (e.NewState == MotorStateId.WallSlide)
                    {
                        wallSlideStarted.Invoke();
                    }

                    break;
            }
        }
    }
}
