using System.Runtime.CompilerServices;

namespace SleepyE5.MomentumKit
{
    public enum MotorEventType : byte
    {
        None = 0,
        StateChanged = 1,
        Jumped = 2,
        Landed = 3,
        WallJumped = 4,
        DashStarted = 5,
        DashEnded = 6,
        Forgiveness = 7
    }

    /// <summary>Which forgiveness mechanic helped the player.</summary>
    public enum ForgivenessReason : byte
    {
        Coyote = 0,
        Buffer = 1,
        CornerCorrection = 2,
        WallStick = 3,
        ApexHang = 4,
        DashMomentum = 5
    }

    /// <summary>One queued event. Which value fields are used depends on Type.</summary>
    public struct MotorEvent
    {
        public MotorEventType Type;
        public MotorStateId OldState;
        public MotorStateId NewState;
        public ForgivenessReason Reason;
        public float ValueA;
        public float ValueB;
        public int IntA;
    }

    /// <summary>Fixed ring of events. When full it drops the oldest and counts the drop.</summary>
    public sealed class MotorEventQueue
    {
        public const int Capacity = 16;

        readonly MotorEvent[] slots = new MotorEvent[Capacity];
        int head;
        int count;

        public int Count => count;
        public int DroppedCount { get; private set; }
        public int TotalDispatched { get; private set; }

        public void Clear()
        {
            head = 0;
            count = 0;
        }

        public interface IMotorEventSink
        {
            void OnMotorEvent(ref MotorEvent motorEvent);
        }

        public void Enqueue(
            MotorEventType type,
            MotorStateId oldState = MotorStateId.Grounded,
            MotorStateId newState = MotorStateId.Grounded,
            ForgivenessReason reason = ForgivenessReason.Coyote,
            float valueA = 0f,
            float valueB = 0f,
            int intA = 0)
        {
            int index = (head + count) % Capacity;

            if (count == Capacity)
            {
                head = (head + 1) % Capacity;
                index = (head + Capacity - 1) % Capacity;
                DroppedCount++;
            }
            else
            {
                count++;
            }

            slots[index].Type = type;
            slots[index].OldState = oldState;
            slots[index].NewState = newState;
            slots[index].Reason = reason;
            slots[index].ValueA = valueA;
            slots[index].ValueB = valueB;
            slots[index].IntA = intA;
        }

        /// <summary>Index 0 is the oldest queued event.</summary>
        public MotorEvent this[int orderedIndex] => slots[(head + orderedIndex) % Capacity];

        public void Dispatch(IMotorEventSink sink)
        {
            for (int i = 0; i < count; i++)
            {
                sink.OnMotorEvent(ref slots[(head + i) % Capacity]);
            }

            TotalDispatched += count;
            head = 0;
            count = 0;
        }
    }
}
