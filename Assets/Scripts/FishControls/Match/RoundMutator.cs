using UnityEngine;

namespace FishGame
{
    /// <summary>One rule twist per round (2026-12-11), rolled by the host in <see cref="MatchManager.StartRound"/>,
    /// synced to everyone and shown on the briefing. Not a world event: it lasts the whole round.</summary>
    public enum RoundMutatorKind : byte
    {
        None = 0,
        KeenEars = 1,  // the shark hears fish from farther away
        Muffled = 2,   // the shark hears fish from nearer only
        Marathon = 3,  // a longer clock and a bigger task goal
        Sprint = 4,    // a shorter clock and a smaller task goal
        Drift = 5,     // a gentle current all round
        Murk = 6,      // cloudy water: everyone sees less far
    }

    public static class RoundMutator
    {
        /// <summary>Chance of an ordinary round (no mutator).</summary>
        public const float PlainChance = 0.3f;

        public const float KeenEarsScale = 1.5f, MuffledScale = 0.6f;
        public const float MarathonClock = 1.35f, SprintClock = 0.7f;
        public const int MarathonTasks = 2, SprintTasks = -2;
        public const float DriftStrength = 1.2f;   // m/s, a nudge: the Current event is much stronger
        public const float MurkVisibility = 0.7f;

        /// <summary>Host: pick this round's mutator.</summary>
        public static RoundMutatorKind Roll()
        {
            if (Random.value < PlainChance) return RoundMutatorKind.None;
            return (RoundMutatorKind)Random.Range(1, (int)RoundMutatorKind.Murk + 1);
        }

        public static MatchManager M => MatchManager.Instance;
        public static RoundMutatorKind Current => M != null && M.RoundRunning ? M.Mutator : RoundMutatorKind.None;

        /// <summary>Multiplier on how far the shark hears fish.</summary>
        public static float EarshotScale =>
            Current == RoundMutatorKind.KeenEars ? KeenEarsScale : Current == RoundMutatorKind.Muffled ? MuffledScale : 1f;

        /// <summary>Multiplier on the world's visibility (1 = clear).</summary>
        public static float VisibilityScale => Current == RoundMutatorKind.Murk ? MurkVisibility : 1f;

        /// <summary>The round-long current (zero unless Drift). Same on every machine: it comes from the synced seed.</summary>
        public static Vector3 DriftFlow
        {
            get
            {
                if (Current != RoundMutatorKind.Drift) return Vector3.zero;
                float a = (M.MutatorSeed % 360) * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * DriftStrength;
            }
        }

        public static string Title(RoundMutatorKind k)
        {
            switch (k)
            {
                case RoundMutatorKind.KeenEars: return "KEEN EARS";
                case RoundMutatorKind.Muffled: return "MUFFLED WATER";
                case RoundMutatorKind.Marathon: return "MARATHON";
                case RoundMutatorKind.Sprint: return "SPRINT";
                case RoundMutatorKind.Drift: return "DRIFT";
                case RoundMutatorKind.Murk: return "MURKY WATER";
                default: return "";
            }
        }

        public static string Blurb(RoundMutatorKind k)
        {
            switch (k)
            {
                case RoundMutatorKind.KeenEars: return "The shark hears you from much farther. Keep quiet";
                case RoundMutatorKind.Muffled: return "The shark hears only what is close. Talk, but not near it";
                case RoundMutatorKind.Marathon: return "A longer clock, but more tasks to finish";
                case RoundMutatorKind.Sprint: return "A short clock, but fewer tasks to finish";
                case RoundMutatorKind.Drift: return "A steady current pushes everyone one way";
                case RoundMutatorKind.Murk: return "Cloudy water: nobody sees far";
                default: return "";
            }
        }
    }
}
