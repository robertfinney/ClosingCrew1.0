using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Fast walking (Left Shift): speed 5 -> 8, stamina 100, -20/s while fast walking (5 s), +10/s otherwise, and a
    /// bar that is fully visible while stamina is below full and fades out over 1 s once full.
    /// </summary>
    public class StaminaTests
    {
        const float Dt = 0.02f;

        static float Run(Stamina s, bool sprint, bool moving, float seconds, ref float now, out int sprintFrames)
        {
            sprintFrames = 0;
            int frames = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < frames; i++)
            {
                now += Dt;
                if (s.Step(sprint, moving, Dt, now)) sprintFrames++;
            }
            return s.current;
        }

        [Test]
        public void StartsFullAndHidden()
        {
            Stamina s = new Stamina();
            Assert.AreEqual(100f, s.current);
            Assert.AreEqual(0f, s.Alpha(0f));
        }

        [Test]
        public void FastWalkLastsFiveSecondsThenStops()
        {
            Stamina s = new Stamina();
            float now = 0f;
            int frames;
            Run(s, true, true, 4.9f, ref now, out frames);
            Assert.AreEqual(Mathf.RoundToInt(4.9f / Dt), frames, "fast walking the whole time");
            Assert.AreEqual(2f, s.current, 0.01f);
            Run(s, true, true, 0.1f, ref now, out frames);
            Assert.AreEqual(0f, s.current, 0.01f, "stamina runs out at 5 s");
            Run(s, true, true, 1f, ref now, out frames);
            Assert.AreEqual(0, frames, "stops fast walking once empty while Shift is still held");
            Assert.AreEqual(10f, s.current, 0.05f, "and starts recovering");
        }

        [Test]
        public void EmptyNeedsShiftReleasedBeforeFastWalkingAgain()
        {
            Stamina s = new Stamina();
            float now = 0f;
            int frames;
            Run(s, true, true, 5.2f, ref now, out frames);
            Run(s, true, true, 1f, ref now, out frames);
            Assert.AreEqual(0, frames, "holding Shift at zero doesn't stutter back into a fast walk");
            Run(s, false, true, 0.1f, ref now, out frames);
            Run(s, true, true, 0.04f, ref now, out frames);
            Assert.Greater(frames, 0, "released and pressed again with stamina left");
        }

        [Test]
        public void RecoversTenPerSecondWhenNotFastWalking()
        {
            Stamina s = new Stamina { current = 20f };
            float now = 0f;
            int frames;
            Run(s, false, true, 3f, ref now, out frames);
            Assert.AreEqual(50f, s.current, 0.05f);
            Run(s, true, false, 1f, ref now, out frames);
            Assert.AreEqual(0, frames, "Shift while standing still is not fast walking");
            Assert.AreEqual(60f, s.current, 0.05f, "and recovers");
        }

        [Test]
        public void BarShowsWhileUsedThenFadesOverOneSecondOnceFull()
        {
            Stamina s = new Stamina();
            float now = 0f;
            int frames;
            Run(s, true, true, 0.5f, ref now, out frames);
            Assert.AreEqual(1f, s.Alpha(now), "fully visible as soon as stamina is used");
            Run(s, false, false, 1f, ref now, out frames); // 90 -> 100
            Assert.AreEqual(100f, s.current, 0.01f);
            float fullAt = now;
            Run(s, false, false, 0.5f, ref now, out frames);
            Assert.AreEqual(0.5f, s.Alpha(now), 0.06f, "half faded half a second after filling");
            Assert.AreEqual(0f, s.Alpha(fullAt + 1.05f), "gone after a second");
            s.Step(true, true, Dt, fullAt + 2f);
            Assert.AreEqual(1f, s.Alpha(fullAt + 2f), "fast walking shows it again at once");
        }

        [Test]
        public void DodgeCostsThirtyAndNeedsEnoughStamina()
        {
            Stamina s = new Stamina();
            Assert.IsTrue(s.TrySpend(GameConfig.DodgeStaminaCost, 1f));
            Assert.AreEqual(70f, s.current, 0.001f);
            Assert.AreEqual(1f, s.Alpha(1f), "a dodge shows the bar at once");
            Assert.IsTrue(s.TrySpend(30f, 1f));
            Assert.IsTrue(s.TrySpend(30f, 1f));
            Assert.AreEqual(10f, s.current, 0.001f);
            Assert.IsFalse(s.TrySpend(30f, 1f), "not enough stamina: no dodge");
            Assert.AreEqual(10f, s.current, 0.001f, "and nothing is spent");
            s.current = 30f;
            Assert.IsTrue(s.TrySpend(30f, 1f), "exactly enough is enough");
        }

        [Test]
        public void SprintSpeedIsEightFromBaseFive()
        {
            Assert.AreEqual(8f, GameConfig.CrewBaseSpeed * (GameConfig.CrewSprintSpeed / GameConfig.CrewBaseSpeed), 0.0001f);
            // The walk clip's MoveSpeed multiplier is actual speed / base speed (CrewBody), clamped to 2.
            Assert.LessOrEqual(GameConfig.CrewSprintSpeed / GameConfig.CrewBaseSpeed, 2f);
        }

        [Test]
        public void LanInputCarriesTheSprintButton()
        {
            InputFrame f = new InputFrame { move = Vector2.up, sprintHeld = true, counters = new byte[InputFrame.Presses] };
            byte[] bytes = f.Encode();
            using (BinaryReader r = new BinaryReader(new MemoryStream(bytes)))
            {
                r.ReadByte(); // message type
                InputFrame back = InputFrame.Decode(r);
                Assert.IsTrue(back.sprintHeld);
                Assert.IsFalse(back.item2Held);
            }
        }
    }
}
