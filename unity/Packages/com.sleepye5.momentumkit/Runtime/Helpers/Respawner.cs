using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>Puts a motor back on its last checkpoint when it falls too far.</summary>
    [AddComponentMenu("Momentum Kit/Respawner")]
    public sealed class Respawner : MonoBehaviour
    {
        [Tooltip("Fall this far below the checkpoint to respawn. Zero turns it off, for top-down 2D.")]
        [Min(0f)] public float fallDistance = 10f;

        IRespawn motor;

        public event Action Respawned;

        public Vector3 Checkpoint { get; private set; }

        void Awake()
        {
            motor = GetComponent<IRespawn>();
            Checkpoint = transform.position;
        }

        void LateUpdate()
        {
            if (fallDistance > 0f && transform.position.y < Checkpoint.y - fallDistance)
            {
                Respawn();
            }
        }

        public void SetCheckpoint(Vector3 worldPosition)
        {
            Checkpoint = worldPosition;
        }

        public void Respawn()
        {
            motor.Respawn(Checkpoint);
            Respawned?.Invoke();
        }
    }
}
