using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A crew member's stamina for fast walking (hold Left Shift / left stick click). Starts full (100). Fast walking
    /// costs 20 per second (5 seconds from full); otherwise it recovers 10 per second. Once it runs out, the sprint
    /// button has to be released before fast walking again, so holding it at zero doesn't stutter between speeds.
    /// A dodge costs 30; with less than that the dodge doesn't happen.
    /// The bar under the character is fully visible while stamina is below full, then fades out over 1 second.
    /// </summary>
    public class Stamina
    {
        public float current = GameConfig.CrewMaxStamina;
        bool exhausted;
        float fullSince = float.NegativeInfinity; // starts full and hidden

        public float Max { get { return GameConfig.CrewMaxStamina; } }
        public float Fraction { get { return Mathf.Clamp01(current / Max); } }

        /// <summary>Advances one frame and returns true if the crew member is fast walking this frame.</summary>
        public bool Step(bool sprintHeld, bool moving, float dt, float now)
        {
            if (!sprintHeld) exhausted = false;
            bool sprinting = sprintHeld && moving && !exhausted && current > 0f;
            if (sprinting)
            {
                current = Mathf.Max(0f, current - GameConfig.StaminaDrainPerSecond * Difficulty.StaminaDrainMult(Difficulty.Today) * dt); // Heatwave drains faster
                if (current <= 0f) exhausted = true;
            }
            else current = Mathf.Min(Max, current + GameConfig.StaminaRecoverPerSecond * dt);
            Track(now);
            return sprinting;
        }

        /// <summary>Spends a one-off cost (a dodge) if there is enough stamina; otherwise spends nothing.</summary>
        public bool TrySpend(float amount, float now)
        {
            if (current < amount) return false;
            current -= amount;
            Track(now);
            return true;
        }

        /// <summary>Bar opacity: 1 while stamina is below full, then fading to 0 over StaminaFadeSeconds once full.</summary>
        public float Alpha(float now)
        {
            if (current < Max) return 1f;
            return Mathf.Clamp01(1f - (now - fullSince) / GameConfig.StaminaFadeSeconds);
        }

        /// <summary>LAN client: the host's value for a replica.</summary>
        public void SetReplicated(float value, float now)
        {
            current = Mathf.Clamp(value, 0f, Max);
            Track(now);
        }

        void Track(float now)
        {
            if (current < Max) fullSince = now;
        }
    }
}
