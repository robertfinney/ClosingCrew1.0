using UnityEngine;

namespace ClosingCrew
{
    /// <summary>A twist on the day, rolled from work day 3 on and shown in the huddle (none on days 1-2).</summary>
    public enum Mutator : byte { None, Blackout, Heatwave, RushHour, BountyNight, ShortStaffed }

    /// <summary>
    /// How much harder each work day is (the Studio Director's moderate curve: day 10 is about twice day 1, winnable by
    /// a well-equipped crew with staff). Every knob is a function of the work day, so day 1 plays exactly as before.
    /// </summary>
    public static class Difficulty
    {
        /// <summary>The current work day (1 without a game).</summary>
        public static int Day { get { GameManager gm = GameManager.Instance; return gm != null ? Mathf.Max(1, gm.WorkDay) : 1; } }
        /// <summary>The current day's mutator (replicated to LAN clients).</summary>
        public static Mutator Today { get { GameManager gm = GameManager.Instance; return gm != null ? gm.Mutator : Mutator.None; } }

        static int D(int day) { return Mathf.Max(0, day - 1); }

        // ---------------------------------------------------------------- enemies

        /// <summary>Enemy health: +8% per day after the first (day 10: 1.72x).</summary>
        public static float EnemyHealthMult(int day) { return 1f + 0.08f * D(day); }
        /// <summary>Enemy damage to crew and customers: +5% per day (day 10: 1.45x).</summary>
        public static float EnemyDamageMult(int day) { return 1f + 0.05f * D(day); }
        /// <summary>Event enemy counts: +10% per day (day 10: 1.9x); Bounty Night doubles them.</summary>
        public static float HordeMult(int day, Mutator m) { return (1f + 0.1f * D(day)) * (m == Mutator.BountyNight ? 2f : 1f); }
        public static int Horde(int count) { return Mathf.Max(1, Mathf.RoundToInt(count * HordeMult(Day, Today))); }
        /// <summary>Enemies alive at once: 70 on day 1, rising to 100 by the last day.</summary>
        public static int EnemyCap(int day)
        {
            float t = GameConfig.WorkDayCount > 1 ? Mathf.Clamp01(D(day) / (float)(GameConfig.WorkDayCount - 1)) : 0f;
            return Mathf.RoundToInt(Mathf.Lerp(EventDirector.MaxEnemies, 100f, t));
        }
        /// <summary>Elite enemies from day 5: 5% rising to 25% on the last day.</summary>
        public static float EliteChance(int day)
        {
            if (day < 5) return 0f;
            float t = GameConfig.WorkDayCount > 5 ? Mathf.Clamp01((day - 5) / (float)(GameConfig.WorkDayCount - 5)) : 1f;
            return Mathf.Lerp(0.05f, 0.25f, t);
        }
        public const float EliteHealth = 2.5f, EliteSpeed = 1.2f, EliteScale = 1.25f;
        /// <summary>Damage to the store walls: +10% per day (day 10: 1.9x).</summary>
        public static float StoreDamageMult(int day) { return 1f + 0.1f * D(day); }
        /// <summary>Loot chance (Bounty Night doubles it).</summary>
        public static float LootMult(Mutator m) { return m == Mutator.BountyNight ? 2f : 1f; }

        /// <summary>Bosses on a work day: one on day 3, a different one on day 6, two on day 9 and a gauntlet of three on day 10.</summary>
        public static int BossesOn(int day)
        {
            if (day == GameConfig.BossWorkDay || day == 6) return 1;
            if (day == 9) return 2;
            if (day == GameConfig.WorkDayCount) return 3;
            return 0;
        }
        /// <summary>Seconds between bosses on a night with several.</summary>
        public const float BossGap = 40f;

        // ---------------------------------------------------------------- nights

        /// <summary>Events when night falls: 1-2 on days 1-3, 2 on days 4-6, 2-3 from day 7.</summary>
        public static void OpeningEvents(int day, out int min, out int max)
        {
            if (day <= 3) { min = 1; max = 2; }
            else if (day <= 6) { min = 2; max = 2; }
            else { min = 2; max = 3; }
        }
        /// <summary>From day 7 another event joins every escalation delay, not only once.</summary>
        public static bool RepeatsEscalation(int day) { return day >= 7; }
        /// <summary>Nighttime (before closing): 120 s on day 1, growing to 180 s by the last day (night plus closing: 4 to 5 minutes).</summary>
        public static float NightLength(int day)
        {
            float t = GameConfig.WorkDayCount > 1 ? Mathf.Clamp01(D(day) / (float)(GameConfig.WorkDayCount - 1)) : 0f;
            return (GameConfig.ClosingStart - GameConfig.DaytimeLength) + 60f * t;
        }
        public static float ClosingStart(int day) { return GameConfig.DaytimeLength + NightLength(day); }
        public static float WorkDayLength(int day) { return ClosingStart(day) + (GameConfig.WorkDayLength - GameConfig.ClosingStart); }

        // ---------------------------------------------------------------- economy and customers

        /// <summary>Hazard pay: $40 on day 1, $10 more each day.</summary>
        public static int Salary(int day) { return GameConfig.SalaryPerDay + 10 * D(day); }
        /// <summary>Customers come more often (+6% per day; Rush Hour doubles them).</summary>
        public static float CustomerRate(int day, Mutator m) { return (1f + 0.06f * D(day)) * (m == Mutator.RushHour ? 2f : 1f); }
        public static int MaxCustomers(int day, Mutator m) { return GameConfig.MaxCustomers + D(day) / 3 + (m == Mutator.RushHour ? 4 : 0); }
        /// <summary>How long a customer waits for help: 15 s, down to 9 s.</summary>
        public static float HelpWait(int day) { return Mathf.Max(9f, Customer.HelpWait - 0.67f * D(day)); }
        /// <summary>How long a customer queues at checkout before walking out without paying (none on days 1-2): 120 s on
        /// day 3 down to 60 s on the last day.</summary>
        public static float CheckoutPatience(int day)
        {
            if (day < 3) return 0f;
            float t = GameConfig.WorkDayCount > 3 ? Mathf.Clamp01((day - 3) / (float)(GameConfig.WorkDayCount - 3)) : 1f;
            return Mathf.Lerp(120f, 60f, t);
        }

        // ---------------------------------------------------------------- mutators

        public static float StaminaDrainMult(Mutator m) { return m == Mutator.Heatwave ? 1.5f : 1f; }
        /// <summary>Short Staffed: one pallet fewer, but a 25% higher sales goal.</summary>
        public static int Pallets(Mutator m) { return m == Mutator.ShortStaffed ? GameConfig.PalletCount - 1 : GameConfig.PalletCount; }
        public static float GoalMult(Mutator m) { return m == Mutator.ShortStaffed ? 1.25f : 1f; }

        public static string MutatorName(Mutator m)
        {
            switch (m)
            {
                case Mutator.Blackout: return "BLACKOUT";
                case Mutator.Heatwave: return "HEATWAVE";
                case Mutator.RushHour: return "RUSH HOUR";
                case Mutator.BountyNight: return "BOUNTY NIGHT";
                case Mutator.ShortStaffed: return "SHORT STAFFED";
            }
            return "";
        }

        public static string MutatorText(Mutator m)
        {
            switch (m)
            {
                case Mutator.Blackout: return "The store's lights fail when night falls";
                case Mutator.Heatwave: return "Stamina drains 50% faster";
                case Mutator.RushHour: return "Twice the customers";
                case Mutator.BountyNight: return "Twice the enemies, twice the loot";
                case Mutator.ShortStaffed: return "One pallet fewer, but a 25% higher sales goal";
            }
            return "";
        }

        /// <summary>The day's mutator: none on days 1-2, then a random one (never the same twice in a row).</summary>
        public static Mutator Roll(int day, Mutator yesterday)
        {
            if (day < 3) return Mutator.None;
            Mutator m;
            int guard = 0;
            do { m = (Mutator)Random.Range(1, 6); } while (m == yesterday && ++guard < 10);
            return m;
        }
    }
}
