using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>Anything a Respawner can move. All the motors implement it.</summary>
    public interface IRespawn
    {
        void Respawn(Vector3 worldPosition);
    }
}
