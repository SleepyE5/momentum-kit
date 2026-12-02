using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace SleepyE5.MomentumKit.Tests
{
    /// <summary>
    /// Contracts from the spec: default values, fixed step, no allocations, no engine types in the
    /// core.
    /// </summary>
    [TestFixture]
    public sealed class MotorContractTests
    {
        const float VEL = 2e-3f;
        const float EXACT = 1e-4f;

        #region 3 the shipped profile

        [Test]
        public void Spec3_TheShippedProfileMatchesTheDefaultsTable()
        {
            MotorConfig config = MotorConfig.Create();

            Assert.AreEqual(11.0f, config.MaxSpeed, EXACT, "MaxSpeed");
            Assert.AreEqual(95.0f, config.GroundAcceleration, EXACT, "GroundAcceleration");
            Assert.AreEqual(110.0f, config.GroundDeceleration, EXACT, "GroundDeceleration");
            Assert.AreEqual(150.0f, config.GroundTurnAcceleration, EXACT, "GroundTurnAcceleration");
            Assert.AreEqual(0.12f, config.CoyoteTime, EXACT, "CoyoteTime");
            Assert.AreEqual(0.14f, config.JumpBufferTime, EXACT, "JumpBufferTime");
            Assert.AreEqual(2.8f, config.JumpCutGravityMultiplier, EXACT, "JumpCutGravityMultiplier");
            Assert.AreEqual(1.65f, config.FallGravityMultiplier, EXACT, "FallGravityMultiplier");
            Assert.AreEqual(0.45f, config.ApexGravityMultiplier, EXACT, "ApexGravityMultiplier");
            Assert.AreEqual(1.15f, config.ApexSpeedBonus, EXACT, "ApexSpeedBonus");
            Assert.AreEqual(12.5f, config.WallJumpVelocity.x, EXACT, "WallJumpVelocity.x");
            Assert.AreEqual(15.5f, config.WallJumpVelocity.y, EXACT, "WallJumpVelocity.y");
            Assert.AreEqual(24.0f, config.DashSpeed, EXACT, "DashSpeed");
            Assert.AreEqual(0.16f, config.DashDuration, EXACT, "DashDuration");
            Assert.AreEqual(0.25f, config.DashCooldown, EXACT, "DashCooldown");

            MotorTestHarness.DestroyConfig(config);
        }

        [Test]
        public void Spec12_5_TheJumpEnvelopeIsFixed()
        {
            MotorConfig config = MotorConfig.Create();

            Assert.AreEqual(3.6f, config.JumpHeight, EXACT);
            Assert.AreEqual(0.36f, config.TimeToJumpApex, EXACT);
            Assert.AreEqual(55.555556f, config.BaseGravityMagnitude, EXACT);
            Assert.AreEqual(20.0f, config.InitialJumpVelocity, EXACT);
            Assert.AreEqual(24.0f, config.MaxFallSpeed, EXACT);

            MotorTestHarness.DestroyConfig(config);
        }

        [Test]
        public void Spec3_ResetToDefaultsUndoesEveryHandEdit()
        {
            MotorConfig edited = MotorConfig.Create();
            MotorConfig shipped = MotorConfig.Create();

            edited.MaxSpeed = 42f;
            edited.CoyoteTime = 0.5f;
            edited.WallJumpVelocity = new Vector2(3f, 4f);
            edited.ResetToDefaults();

            Assert.AreEqual(0, ChangedParameters(shipped, edited).Count,
                "three hand edits and a reset must leave nothing different from a fresh config");

            MotorTestHarness.DestroyConfig(edited);
            MotorTestHarness.DestroyConfig(shipped);
        }

        /// <summary>Compares settable parameters only.</summary>
        static List<string> ChangedParameters(MotorConfig a, MotorConfig b)
        {
            List<string> changed = new List<string>();
            PropertyInfo[] properties = typeof(MotorConfig).GetProperties(BindingFlags.Public | BindingFlags.Instance);

            for (int i = 0; i < properties.Length; i++)
            {
                PropertyInfo property = properties[i];
                if (property.DeclaringType != typeof(MotorConfig)
                    || property.GetSetMethod() == null || property.GetIndexParameters().Length != 0)
                {
                    continue;
                }

                if (!SameValue(property.GetValue(a, null), property.GetValue(b, null)))
                {
                    changed.Add(property.Name);
                }
            }

            return changed;
        }

        static bool SameValue(object left, object right)
        {
            if (left is float lf && right is float rf)
            {
                return Mathf.Abs(lf - rf) <= EXACT;
            }

            if (left is Vector2 lv && right is Vector2 rv)
            {
                return Mathf.Abs(lv.x - rv.x) <= EXACT && Mathf.Abs(lv.y - rv.y) <= EXACT;
            }

            return Equals(left, right);
        }

        #endregion

        #region 15.5 live edits

        [Test]
        public void Spec15_5_ALiveConfigEditReachesTheSimulationWithoutAReset()
        {
            MotorConfig asset = MotorConfig.Create();
            MotorTestHarness live = new MotorTestHarness();
            live.Initialise(asset);

            Assert.AreNotSame(asset, live.Config, "Initialise must clone the authored asset (spec 4)");

            Vector3 before = live.Position;
            live.Config.MaxSpeed = 11.5f;
            live.Config.CoyoteTime = 0.10f;

            // No reset and no tick between the edit and these reads.
            Assert.AreEqual(11.5f, live.Config.MaxSpeed, EXACT);
            Assert.AreEqual(before, live.Position, "editing the profile is not a respawn");
            Assert.AreEqual(11.0f, asset.MaxSpeed, EXACT, "the authored asset is never dirtied");
            Assert.AreEqual(6, live.Config.CoyoteTimeInTicks, "0.10 s at 1/60");

            var right = MotorFrameInput.Held(new Vector2(1f, 0f));
            for (int t = 0; t < 30; t++)
            {
                live.Tick(1, right);
            }

            Assert.AreEqual(11.5f, live.PlanarVelocity.x, VEL, "the live tick reads the edited config");

            // 0.17 s is 10.2 ticks, so 11.
            live.Config.DashDuration = 0.17f;
            live.Reset();

            var move = new Vector2(1f, 0f);
            int dashTicks = 0;
            for (int t = 1; t <= 20; t++)
            {
                live.Tick(1, new MotorFrameInput(move, false, false, t == 1));
                if (live.StateId == MotorStateId.Dash)
                {
                    dashTicks++;
                }
            }

            Assert.AreEqual(11, dashTicks, "0.17 s occupies 11 whole ticks at 60 Hz");

            MotorTestHarness.DestroyConfig(live.Config);
            MotorTestHarness.DestroyConfig(asset);
        }

        #endregion

        #region 11.1 fixed step

        [Test]
        public void Spec11_1_UpdateFixedRunsWholeTicksOnlyAndCarriesTheRemainder()
        {
            MotorConfig config = MotorConfig.Create();
            MotorTestHarness rig = new MotorTestHarness();
            rig.Initialise(config);

            // 0.045 s is 2.7 ticks: 2 run and the rest carries over.
            rig.Machine.UpdateFixed(0.045f, MotorFrameInput.Neutral);
            Assert.AreEqual(2, rig.TickCount, "floor(0.045 / (1/60)) = 2");
            Assert.AreEqual(0, rig.Snapshot.DroppedTicks, "a normal frame drops nothing");

            rig.Machine.UpdateFixed(0.010f, MotorFrameInput.Neutral);
            Assert.AreEqual(3, rig.TickCount, "the carried 0.0116667 plus 0.010 clears one more tick");

            rig.Machine.UpdateFixed(0.010f, MotorFrameInput.Neutral);
            Assert.AreEqual(3, rig.TickCount, "0.015 s is still under one tick: nothing runs");

            rig.Machine.UpdateFixed(0.010f, MotorFrameInput.Neutral);
            Assert.AreEqual(4, rig.TickCount, "and the third short frame fires it");

            MotorTestHarness.DestroyConfig(rig.Config);
            MotorTestHarness.DestroyConfig(config);
        }

        [Test]
        public void Spec11_1_AHitchDropsTicksInsteadOfCatchingUp()
        {
            MotorConfig config = MotorConfig.Create();
            MotorTestHarness rig = new MotorTestHarness();
            rig.Initialise(config);

            rig.Machine.UpdateFixed(0.5f, MotorFrameInput.Neutral);

            Assert.AreEqual(config.MaxSubSteps, rig.TickCount,
                "a 0.5 s frame must not be simulated as 30 ticks (spiral of death)");
            Assert.Greater(rig.Snapshot.DroppedTicks, 0, "and the excess must be reported, not hidden");

            MotorTestHarness.DestroyConfig(rig.Config);
            MotorTestHarness.DestroyConfig(config);
        }

        [Test]
        public void Spec11_1_APressEdgeBelongsToExactlyOneTickOfTheFrame()
        {
            MotorConfig config = MotorConfig.Create();
            MotorTestHarness rig = new MotorTestHarness();
            rig.Initialise(config);

            // Three substeps in one frame must not jump three times.
            rig.Machine.UpdateFixed(0.060f, new MotorFrameInput(Vector2.zero, true, true, false));

            Assert.AreEqual(3, rig.TickCount);
            Assert.AreEqual(1, rig.JumpCount, "the edge was re-mapped away from substeps 2 and 3");

            MotorTestHarness.DestroyConfig(rig.Config);
            MotorTestHarness.DestroyConfig(config);
        }

        #endregion

        #region 11.1 sub-tick presses

        [Test]
        public void Spec11_1_APressOnAFrameWithNoTickIsNotLost()
        {
            MotorConfig config = MotorConfig.Create();
            MotorTestHarness rig = new MotorTestHarness();
            rig.Initialise(config);

            rig.Machine.UpdateFixed(0.004f, new MotorFrameInput(Vector2.zero, true, true, false));
            Assert.AreEqual(0, rig.TickCount);

            for (int i = 0; i < 4; i++)
            {
                rig.Machine.UpdateFixed(0.004f, MotorFrameInput.Held(Vector2.zero));
            }

            Assert.AreEqual(1, rig.TickCount);
            Assert.AreEqual(1, rig.JumpCount);

            MotorTestHarness.DestroyConfig(rig.Config);
            MotorTestHarness.DestroyConfig(config);
        }

        #endregion

        #region 11.2 zero allocation

        [Test]
        public void Spec11_2_TheTickPathAllocatesNothing()
        {
            MotorConfig config = MotorConfig.Create();
            MotorTestHarness h = new MotorTestHarness();
            h.Initialise(config);
            h.Tick(1);
            h.RightWallX = 4f;

            // Warm up first: the JIT may allocate on the first call.
            RunVariety(h, 120);

            long before = GC.GetAllocatedBytesForCurrentThread();
            RunVariety(h, 600);
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.AreEqual(0, after - before,
                "600 ticks covering jump, apex hang, cut, wall slide, wall jump and dash must allocate nothing");

            MotorTestHarness.DestroyConfig(h.Config);
            MotorTestHarness.DestroyConfig(config);
        }

        /// <summary>A scripted sequence that walks every state and fires forgiveness events on the way.</summary>
        static void RunVariety(MotorTestHarness h, int ticks)
        {
            for (int t = 1; t <= ticks; t++)
            {
                int phase = t % 40;
                Vector2 move = phase < 20 ? new Vector2(1f, 0f) : new Vector2(-1f, 0f);
                bool jump = phase == 1 || phase == 21;
                bool dash = phase == 10;

                h.Tick(1, new MotorFrameInput(move, jump, phase < 30, dash));

                if (phase == 30)
                {
                    h.Hover = true;
                }
                else if (phase == 38)
                {
                    h.Hover = false;
                }
            }
        }

        [Test]
        public void Spec11_3_TheEventRingDropsTheOldestEntryOnOverflow()
        {
            MotorEventQueue queue = new MotorEventQueue();

            for (int i = 0; i < MotorEventQueue.Capacity + 4; i++)
            {
                queue.Enqueue(MotorEventType.Forgiveness, reason: (ForgivenessReason)(i % 5), valueA: i);
            }

            Assert.AreEqual(MotorEventQueue.Capacity, queue.Count, "the ring never grows");
            Assert.AreEqual(4, queue.DroppedCount, "overflow is counted, not silently swallowed");
            Assert.AreEqual(4f, queue[0].ValueA, "index 0 is the oldest survivor, so the first four are gone");
            Assert.AreEqual(19f, queue[MotorEventQueue.Capacity - 1].ValueA, "the newest entry is last");
        }

        [Test]
        public void Spec11_2_TransitionChatterConstructsNoState()
        {
            MotorConfig config = MotorConfig.Create();
            MotorTestHarness h = new MotorTestHarness();
            h.Initialise(config);

            h.Tick(1);
            RunTransitions(h, 400);

            long before = GC.GetAllocatedBytesForCurrentThread();
            RunTransitions(h, 2000);
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.AreEqual(0, after - before,
                "the states array is built once by the constructor, so 2000 ticks of transitions allocate nothing");
            Assert.Greater(h.StateChangeCount, 50,
                "a run that never changed state would not be testing this clause at all");

            MotorTestHarness.DestroyConfig(h.Config);
            MotorTestHarness.DestroyConfig(config);
        }

        /// <summary>Squeeze the machine through every state as fast as the timers allow.</summary>
        static void RunTransitions(MotorTestHarness h, int ticks)
        {
            for (int t = 1; t <= ticks; t++)
            {
                h.Hover = t % 10 > 4;                     // alternate ground contact to force land/take-off
                h.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), t % 3 == 0, true, t % 7 == 0));
            }

            h.Hover = false;
        }

        #endregion

        #region 11 determinism

        [Test]
        public void Spec11_IdenticalInputReplaysProduceIdenticalState()
        {
            MotorConfig a = MotorConfig.Create();
            MotorConfig b = MotorConfig.Create();
            MotorTestHarness first = new MotorTestHarness();
            MotorTestHarness second = new MotorTestHarness();
            first.Initialise(a);
            second.Initialise(b);
            Assert.AreNotSame(a, b, "the two rigs must not share one config asset");

            for (int t = 1; t <= 300; t++)
            {
                MotorFrameInput input = ScriptedInput(t);
                first.Tick(1, input);
                second.Tick(1, input);

                Assert.AreEqual(first.Height, second.Height, 0f, "height at tick " + t);
                Assert.AreEqual(first.VerticalVelocity, second.VerticalVelocity, 0f, "v.y at tick " + t);
                Assert.AreEqual(first.PlanarVelocity.x, second.PlanarVelocity.x, 0f, "v.x at tick " + t);
                Assert.AreEqual(first.StateId, second.StateId, "state at tick " + t);
            }

            Assert.Greater(first.JumpCount, 2, "the script must actually exercise the forgiving paths");
            Assert.Greater(first.DashStartCount, 2, "otherwise this replays a straight fall twice");

            MotorTestHarness.DestroyConfig(first.Config);
            MotorTestHarness.DestroyConfig(second.Config);
            MotorTestHarness.DestroyConfig(a);
            MotorTestHarness.DestroyConfig(b);
        }

        static MotorFrameInput ScriptedInput(int tick)
        {
            int phase = tick % 25;
            return new MotorFrameInput(
                new Vector2(phase < 12 ? 1f : -0.6f, 0f),
                phase == 0,
                phase < 18,
                phase == 7);
        }

        #endregion

        #region 15.3 core purity

        /// <summary>Spec 15.3. Checked by reflection over the core types.</summary>
        [Test]
        public void Spec15_3_TheCoreReferencesNoEngineRuntimeApis()
        {
            Type[] core =
            {
                typeof(MotorStateMachine),
                typeof(MotorContext),
                typeof(MotorConfig),
                typeof(MotorFrameInput),
                typeof(MotorContact),
                typeof(MotorEvent),
                typeof(MotorEventQueue),
                typeof(MotorStateSnapshot),
                typeof(MotorStateId),
                typeof(MotorEventType),
                typeof(ForgivenessReason),
                typeof(MotorSpace),
                typeof(IMovementSurface),
            };

            foreach (Type type in core)
            {
                foreach (MemberInfo member in PublicMembers(type))
                {
                    foreach (Type used in SignatureTypes(member))
                    {
                        Assert.IsFalse(IsEngineRuntimeApi(used),
                            type.Name + "." + member.Name + " reaches " + used.Name
                                + ": the core must stay physics/input/audio/rendering free (spec 15.3)");
                    }
                }

                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    Assert.IsFalse(IsEngineRuntimeApi(field.FieldType),
                        type.Name + "." + field.Name + " holds a " + field.FieldType.Name);
                }
            }
        }

        static IEnumerable<MemberInfo> PublicMembers(Type type)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            foreach (MethodInfo method in type.GetMethods(flags))
            {
                yield return method;
            }

            foreach (PropertyInfo property in type.GetProperties(flags))
            {
                yield return property;
            }

            foreach (FieldInfo field in type.GetFields(flags))
            {
                yield return field;
            }
        }

        static IEnumerable<Type> SignatureTypes(MemberInfo member)
        {
            if (member is MethodInfo method)
            {
                if (method.ReturnType != typeof(void))
                {
                    yield return method.ReturnType;
                }

                foreach (ParameterInfo parameter in method.GetParameters())
                {
                    yield return parameter.ParameterType;
                }
            }
            else if (member is PropertyInfo property)
            {
                yield return property.PropertyType;
            }
            else if (member is FieldInfo field)
            {
                yield return field.FieldType;
            }
        }

        static bool IsEngineRuntimeApi(Type type)
        {
            Type probe = type.IsArray ? type.GetElementType() : type;
            if (probe == null)
            {
                return false;
            }

            if (probe.IsGenericType)
            {
                foreach (Type argument in probe.GetGenericArguments())
                {
                    if (IsEngineRuntimeApi(argument))
                    {
                        return true;
                    }
                }
            }

            if (probe.Assembly != null && probe.Assembly == typeof(MotorStateMachine).Assembly)
            {
                return false;
            }

            switch (probe.Name)
            {
                case "GameObject":
                case "Component":
                case "MonoBehaviour":
                case "Behaviour":
                case "Transform":
                case "Rigidbody":
                case "Rigidbody2D":
                case "Collider":
                case "Collider2D":
                case "CharacterController":
                case "Physics":
                case "Physics2D":
                case "Ray":
                case "RaycastHit":
                case "RaycastHit2D":
                case "Camera":
                case "AudioSource":
                case "AudioClip":
                case "Renderer":
                case "Mesh":
                case "Material":
                case "Sprite":
                case "Animator":
                case "Animation":
                case "ParticleSystem":
                case "Input":
                case "Scene":
                case "SceneManager":
                case "Coroutine":
                    return true;
                default:
                    return false;
            }
        }

        #endregion
    }
}
