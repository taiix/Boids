using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace FishGame
{
    /// <summary>The nine active skills. One is dealt to each living fish at the start of a round, no repeats.</summary>
    public enum FishSkill : byte { None = 0, Survey, Sweep, Shoal, Listen, Echo, Hush, Murk, Surge, Harden }

    /// <summary>The nine passives, dealt on their own (a fish's passive has nothing to do with its skill).</summary>
    public enum FishPassive : byte { None = 0, Handy, SharpEyes, Herd, Aware, Elusive, QuietFins, DarkScales, Strong, Tough }

    /// <summary>
    /// Fish skills: what they are, who is dealt which, and the use of the one key (<see cref="GameInput.FishSkillKey"/>).
    ///
    /// Why they exist: voice was used in playtests only for the arrows puzzle. Most skills give a fish something
    /// worth saying (a shark warning, "get in my bubble"), so talking pays and being quiet costs a little.
    ///
    /// Authority is the host's: it deals at round start (<see cref="MatchManager"/>'s AssignRoles), keeps each fish's
    /// charges and cooldown, and tells a fish ONLY ITS OWN skill (TargetRpc) - nobody else, the shark least of all,
    /// is ever sent who holds what. This machine's copy is in <see cref="Mine"/>. Offline (the sandbox) it all runs here.
    /// What each skill does when used is in <see cref="FishSkillEffects"/>.
    /// </summary>
    public static class FishSkills
    {
        public struct Def
        {
            public string name, line;
            /// <summary>Uses a round; 0 = no limit, only the cooldown.</summary>
            public int charges;
            /// <summary>Seconds before it can be used again (a short lockout for the charge skills).</summary>
            public float cooldown;
            /// <summary>Seconds the effect lasts.</summary>
            public float duration;
            public bool info, strong, needsTeam;
        }

        public struct PassiveDef { public string name, line; }

        static readonly Def[] s_skills =
        {
            default,
            new Def { name = "SURVEY",    line = "Marks every unfinished task for you",           cooldown = 50f, duration = 15f, info = true },
            new Def { name = "SWEEP",     line = "Shows you every shark, exactly",                charges = 3, cooldown = 3f, duration = 4f, info = true, strong = true },
            new Def { name = "SHOAL",     line = "Marks the schools near you, to hide in",         charges = 3, cooldown = 3f, duration = 10f },
            new Def { name = "LISTEN",    line = "Shows you the ripples the shark gets",          cooldown = 45f, duration = 12f, info = true },
            new Def { name = "ECHO",      line = "Fakes a voice ripple ahead of you",             cooldown = 40f, strong = true },
            new Def { name = "HUSH",      line = "A bubble where voices make no ripples",         cooldown = 60f, duration = 10f, strong = true, needsTeam = true },
            new Def { name = "MURK",      line = "An ink cloud that hides fish from the shark",   cooldown = 60f, duration = 8f, strong = true },
            new Def { name = "SURGE",     line = "A speed burst for you and nearby fish",         cooldown = 50f, duration = 4f, needsTeam = true },
            new Def { name = "HARDEN",    line = "A bite only grazes you for a moment",           charges = 2, cooldown = 3f, duration = 3f },
        };

        static readonly PassiveDef[] s_passives =
        {
            default,
            new PassiveDef { name = "HANDY",          line = "Tasks take you 15% less time" },
            new PassiveDef { name = "SHARP EYES",     line = "You see the shark 15% farther in murky water" },
            new PassiveDef { name = "HERD",           line = "10% faster with two teammates within 15 m" },
            new PassiveDef { name = "AWARE",          line = "A small readout shows if the shark could hear you" },
            new PassiveDef { name = "ELUSIVE",        line = "Your ripples are off by 6 m more" },
            new PassiveDef { name = "QUIET FINS",     line = "The shark hears you from 15% closer" },
            new PassiveDef { name = "DARK SCALES",    line = "You are 10% harder to see in murky water" },
            new PassiveDef { name = "STRONG SWIMMER", line = "Your boost is 8% faster" },
            new PassiveDef { name = "TOUGH HIDE",     line = "Grazes hurt 20% less and bleed shorter" },
        };

        public static Def DefOf(FishSkill s) => s_skills[(int)s];
        /// <summary>Local machine: does this fish hold <paramref name="p"/>?</summary>
        public static bool Has(FishPassive p) => Mine.passive == p;

        public static PassiveDef DefOf(FishPassive p) => s_passives[(int)p];

        /// <summary>Teams smaller than this get stronger skills (ranges and durations), to make up for the skills
        /// nobody holds.</summary>
        public const int SmallTeam = 5;
        public const float SmallTeamBoost = 1.25f;

        // ------------------------------------------------------------------ this machine's fish (the local player)

        /// <summary>What this machine's own fish was dealt, and its use so far. Never holds anyone else's.</summary>
        public static class Mine
        {
            public static FishSkill skill;
            public static FishPassive passive;
            public static int charges;
            /// <summary>Time.unscaledTime when it can be used again.</summary>
            public static float readyAt;
            /// <summary>Time.unscaledTime when it was dealt (the round-start card shows for a while after).</summary>
            public static float dealtAt = -100f;
            /// <summary>The card has been put away (first use, or the player dismissed it).</summary>
            public static bool cardDone;
            public static float ghostReadyAt;     // Time.unscaledTime when this ghost can act again
            public static GhostAct ghostAct;      // the ghost action Q uses (E cycles it)
        }

        /// <summary>Local machine: the host dealt this fish its skill and passive.</summary>
        public static void OnDealt(FishSkill skill, FishPassive passive, int charges)
        {
            Mine.skill = skill;
            Mine.passive = passive;
            Mine.charges = charges;
            Mine.readyAt = 0f;
            Mine.dealtAt = Time.unscaledTime;
            Mine.cardDone = false;
            Mine.ghostReadyAt = 0f;
            Mine.ghostAct = GhostAct.Skill;
        }

        /// <summary>Local machine: the host says how the skill stands after a use.</summary>
        public static void OnState(int charges, float cooldownLeft)
        {
            Mine.charges = charges;
            Mine.readyAt = Time.unscaledTime + cooldownLeft;
        }

        /// <summary>Why the local fish can't use its skill now, "" for silently, or null if it can.</summary>
        public static string Refusal(FishPlayer me)
        {
            var m = MatchManager.Instance;
            if (me == null || m == null || Mine.skill == FishSkill.None) return "";
            if (me.IsSharkBody || me.IsOut || me.IsBeingEaten || me.IsHeld) return "";
            if (!m.RoundRunning) return "";
            var d = DefOf(Mine.skill);
            if (d.charges > 0 && Mine.charges <= 0) return "No charges left";
            if (Time.unscaledTime < Mine.readyAt) return "";
            return null;
        }

        /// <summary>Can a ghost send this skill as a one-off ping to the living team? The information skills, Echo and Hush can.</summary>
        public static bool GhostOk(FishSkill s) =>
            s == FishSkill.Survey || s == FishSkill.Sweep || s == FishSkill.Shoal || s == FishSkill.Listen ||
            s == FishSkill.Echo || s == FishSkill.Hush;

        // ---- ghost actions: the dead spend charges from one team pool (MatchManager.GhostPool) ----

        /// <summary>What a ghost can spend a pool charge on. The show-the-shark hint (G) costs <see cref="ShowSharkCost"/>.</summary>
        public enum GhostAct : byte { Skill = 0, Look = 1, Decoy = 2 }

        public const int ShowSharkCost = 2;
        /// <summary>Seconds before the same ghost can act again.</summary>
        public const float GhostCooldown = 15f;
        const float GhostLookDistance = 20f, GhostDecoyDistance = 15f, LookSnap = 4f;

        /// <summary>Pool charges an action costs: a skill ping is the strongest intel, so it costs 2; the rest cost 1.</summary>
        public static int GhostCost(GhostAct a) => a == GhostAct.Skill ? 2 : 1;

        /// <summary>Living fish still in the water (works on every machine: outcomes are synced).</summary>
        public static int LivingFish()
        {
            int n = 0;
            foreach (var fp in FishPlayer.All)
                if (fp != null && !fp.IsSharkBody && !fp.IsOut) n++;
            return n;
        }

        /// <summary>With one fish left, the last <see cref="ShowSharkCost"/> charges are kept for "show the shark",
        /// so eager ghosts can't spend what the final fish needs. True if spending <paramref name="cost"/> would break that.</summary>
        public static bool BreaksReserve(MatchManager m, int cost) =>
            m != null && LivingFish() <= 1 && m.GhostPool >= ShowSharkCost && m.GhostPool - cost < ShowSharkCost;

        public static string GhostActName(GhostAct a) =>
            a == GhostAct.Skill ? "SKILL PING" : a == GhostAct.Look ? "LOOK HERE" : "DECOY";

        /// <summary>Can this ghost use <paramref name="a"/> at all (a skill ping needs a skill that can be sent).</summary>
        public static bool GhostCan(GhostAct a) => a != GhostAct.Skill || GhostOk(Mine.skill);

        /// <summary>The ghost action after <paramref name="a"/> that this ghost can use.</summary>
        public static GhostAct NextGhostAct(GhostAct a)
        {
            for (int i = 1; i <= 3; i++)
            {
                var n = (GhostAct)(((int)a + i) % 3);
                if (GhostCan(n)) return n;
            }
            return a;
        }

        /// <summary>The local ghost used <paramref name="act"/>: one pool charge, sent from where its camera is.</summary>
        public static void RequestGhost(FishPlayer me, GhostAct act)
        {
            var m = MatchManager.Instance;
            if (me == null || m == null || !m.RoundRunning || !GhostCan(act)) return;
            int cost = GhostCost(act);
            if (m.GhostPool < cost) { MatchHud.Flash(m.GhostPool <= 0 ? "NO GHOST CHARGES LEFT" : $"NEEDS {cost} GHOST CHARGES", 1.4f); return; }
            if (BreaksReserve(m, cost)) { MatchHud.Flash("KEEPING CHARGES FOR THE LAST FISH", 1.6f); return; }
            if (Time.unscaledTime < Mine.ghostReadyAt) return;
            Mine.ghostReadyAt = Time.unscaledTime + GhostCooldown;
            var cam = Camera.main != null ? Camera.main.transform : me.transform;
            me.RequestGhostAct((byte)act, cam.position, cam.forward);
            MatchHud.Flash(GhostActName(act) + " SENT", 2f);
        }

        /// <summary>Server: a ghost spends a pool charge. <paramref name="at"/> and <paramref name="forward"/> are where it was looking.</summary>
        public static void ServerGhostAct(FishPlayer who, byte actByte, Vector3 at, Vector3 forward)
        {
            if (!NetworkServer.active || who == null || actByte > (byte)GhostAct.Decoy) return;
            var m = MatchManager.Instance;
            if (m == null || !m.RoundRunning) return;
            if (who.Outcome != PlayerOutcome.Eaten && who.Outcome != PlayerOutcome.Died) return;
            if (!IsFinite(at) || !IsFinite(forward) || Time.time < who.ServerGhostReadyAt) return;
            var act = (GhostAct)actByte;
            if (act == GhostAct.Skill && !GhostOk(who.ServerSkill)) return;
            int cost = GhostCost(act);
            if (BreaksReserve(m, cost) || !m.ServerSpendGhost(cost)) return;
            who.ServerGhostReadyAt = Time.time + GhostCooldown * 0.9f;   // a little under the client's, so lag never refuses it
            Vector3 f = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            switch (act)
            {
                case GhostAct.Skill:
                    FishSkillEffects.RunGhost(who.ServerSkill, at, f, DefOf(who.ServerSkill).duration);
                    break;
                case GhostAct.Look:
                    // Only a rough spot, snapped to a grid: it is where the ghost looks, never a task's coordinates.
                    Vector3 p = at + f * GhostLookDistance;
                    p = new Vector3(Mathf.Round(p.x / LookSnap), Mathf.Round(p.y / LookSnap), Mathf.Round(p.z / LookSnap)) * LookSnap;
                    foreach (var fp in FishPlayer.All)
                        if (fp != null && !fp.IsSharkBody && !fp.IsOut && fp.connectionToClient != null) fp.ServerSkillRipple(p, "GHOST: LOOK HERE");
                    break;
                case GhostAct.Decoy:
                    // The shark hears a fish here, so it can pull the hunt away from a cornered teammate.
                    ProximityVoice.ServerFakeRipple(at + f * GhostDecoyDistance);
                    break;
            }
            MatchLog.Write("ghost_act", who.PlayerName, -1f, $"act={act} pool={m.GhostPool}");
        }

        static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x + v.y + v.z) || float.IsInfinity(v.x + v.y + v.z));

        /// <summary>The local fish pressed the key.</summary>
        public static void Request(FishPlayer me)
        {
            string why = Refusal(me);
            if (why != null)
            {
                if (why.Length > 0) MatchHud.Flash(why.ToUpperInvariant(), 1.4f);
                return;
            }
            me.RequestUseSkill();
        }

        // ------------------------------------------------------------------ the host

        /// <summary>Server: deal every fish a skill and a passive for the round (the shark gets none).</summary>
        public static void ServerDeal(List<FishPlayer> fish, int sharks)
        {
            if (!NetworkServer.active || fish == null) return;
            int f = fish.Count;
            var skills = ShuffleSkills(f);
            var passives = new List<FishPassive>();
            for (int i = 1; i <= 9; i++) passives.Add((FishPassive)i);
            Shuffle(passives);
            for (int i = 0; i < f; i++)
            {
                var p = fish[i];
                var s = skills[i % skills.Count];
                p.ServerSkill = s;
                p.ServerPassive = passives[i % passives.Count];
                p.DarkScalesOn = p.ServerPassive == FishPassive.DarkScales;
                p.ServerSkillCharges = DefOf(s).charges;
                p.ServerSkillReadyAt = 0f;
                p.ServerSkillDealt(s, p.ServerPassive, p.ServerSkillCharges);
                MatchLog.Write("skill_dealt", p.PlayerName, -1f, $"skill={s} passive={p.ServerPassive} fish={f} sharks={sharks}");
            }
        }

        /// <summary>Offline sandbox: deal the local fish body, if there is one.</summary>
        public static void DealOffline()
        {
            foreach (var fp in FishPlayer.All)
            {
                if (fp == null || !fp.IsOfflineSandboxBody || fp.IsSharkBody) continue;
                var one = new List<FishSkill>(ShuffleSkills(1));
                var p = (FishPassive)Random.Range(1, 10);
                fp.ServerSkill = one[0];
                fp.ServerPassive = p;
                fp.DarkScalesOn = p == FishPassive.DarkScales;
                fp.ServerSkillCharges = DefOf(one[0]).charges;
                fp.ServerSkillReadyAt = 0f;
                OnDealt(one[0], p, fp.ServerSkillCharges);
                return;
            }
        }

        /// <summary>Server (or offline): <paramref name="who"/> pressed the skill key.</summary>
        public static void ServerUse(FishPlayer who)
        {
            bool offline = MatchManager.Offline;
            if (!offline && !NetworkServer.active) return;
            var m = MatchManager.Instance;
            if (who == null || m == null || !m.RoundRunning || who.ServerSkill == FishSkill.None) return;
            if (who.IsSharkBody || who.IsOut || who.IsBeingEaten) return;
            if (who.TryGetComponent(out FishVitals v) && v.IsDead) return;

            var d = DefOf(who.ServerSkill);
            if (d.charges > 0 && who.ServerSkillCharges <= 0) { Tell(who, 0, 0f, "No charges left"); return; }
            if (Time.time < who.ServerSkillReadyAt) return;

            if (!FishSkillEffects.Run(who, who.ServerSkill, d)) return;   // an effect with nothing to do doesn't cost a use

            if (d.charges > 0) who.ServerSkillCharges--;
            who.ServerSkillReadyAt = Time.time + d.cooldown;
            MatchLog.Write("skill_use", who.PlayerName, -1f, $"skill={who.ServerSkill} charges={who.ServerSkillCharges}");
            Tell(who, who.ServerSkillCharges, d.cooldown, null);
        }

        static void Tell(FishPlayer who, int charges, float cooldownLeft, string refused)
        {
            if (MatchManager.Offline)
            {
                OnState(charges, cooldownLeft);
                if (refused != null) MatchHud.Flash(refused.ToUpperInvariant(), 1.4f);
            }
            else who.ServerSkillState(charges, cooldownLeft, refused ?? "");
        }

        /// <summary>1.25 for a small team (fewer than <see cref="SmallTeam"/> fish at the start of the round), else 1.</summary>
        public static float Strength()
        {
            var m = MatchManager.Instance;
            int f = m != null ? m.FishAtStart : 0;
            return f > 0 && f < SmallTeam ? SmallTeamBoost : 1f;
        }

        // ------------------------------------------------------------------ dealing

        /// <summary>
        /// A random order of the nine skills whose first <paramref name="fish"/> are acceptable: from two fish up at
        /// least one information skill and one skill that gets people talking, from four up at least two of each,
        /// and nothing that needs a teammate for a lone fish. Tries a few shuffles, then takes the last.
        /// </summary>
        static List<FishSkill> ShuffleSkills(int fish)
        {
            var all = new List<FishSkill>();
            for (int i = 1; i <= 9; i++) all.Add((FishSkill)i);
            for (int attempt = 0; attempt < 300; attempt++)
            {
                Shuffle(all);
                if (Acceptable(all, fish)) break;
            }
            return all;
        }

        static bool Acceptable(List<FishSkill> order, int fish)
        {
            int n = Mathf.Min(fish, order.Count), info = 0, strong = 0;
            for (int i = 0; i < n; i++)
            {
                var d = DefOf(order[i]);
                if (d.needsTeam && fish < 2) return false;
                if (d.info) info++;
                if (d.strong) strong++;
            }
            int need = fish >= 4 ? 2 : fish >= 2 ? 1 : 0;
            return info >= need && strong >= need;
        }

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
