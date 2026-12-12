using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// What each <see cref="FishSkill"/> does when used. Server (or offline) side: <see cref="Run"/> is called by
    /// <see cref="FishSkills.ServerUse"/> after the checks, and says whether the skill did something (a skill that
    /// did nothing costs no charge and no cooldown).
    ///
    /// The information skills show only the fish that used them (a TargetRpc to its own connection), and the shark
    /// is told nothing:
    ///   * Survey: every unfinished task, marked like the Reef Pulse's (<see cref="ReefPulse.ShowTasksNow"/>),
    ///   * Sweep: every shark, marked like a ghost's reveal (<see cref="FishAllies.SweepSharks"/>),
    ///   * Shoal: the schools near the fish (cover to hide in), marked on its screen only (<see cref="FishAllies.ShoalLocal"/>),
    ///   * Echo (a fake ripple), Hush (a bubble with no ripples), Murk (an ink cloud), Surge (a speed burst for the
    ///     fish nearby) and Harden (a bite only grazes) are the team skills,
    ///   * Listen: for a while, each ripple the shark gets from a fish's voice (<see cref="ServerRipple"/>,
    ///     called by the voice relay).
    /// </summary>
    public static class FishSkillEffects
    {
        public static bool Run(FishPlayer who, FishSkill skill, FishSkills.Def def)
        {
            float seconds = def.duration * FishSkills.Strength();
            switch (skill)
            {
                case FishSkill.Survey: return Survey(who, seconds);
                case FishSkill.Sweep: return Sweep(who, seconds);
                case FishSkill.Listen: return Listen(who, seconds);
                case FishSkill.Shoal: return Shoal(who, seconds);
                case FishSkill.Echo: return Echo(who);
                case FishSkill.Hush: return Hush(who, seconds);
                case FishSkill.Murk: return Murk(who, seconds);
                case FishSkill.Surge: return Surge(who, seconds);
                case FishSkill.Harden: return Harden(who, seconds);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Server: a ghost's one ping. Every fish still swimming gets what the skill would have given, so the dead
        /// can help without the living ever hearing them: the tasks, the sharks, the schools or the ripples marked
        /// on their screens, a fake ripple <see cref="EchoDistance"/> ahead of the ghost's view, or a Hush bubble where it is.
        /// </summary>
        public static void RunGhost(FishSkill skill, Vector3 at, Vector3 forward, float seconds)
        {
            if (skill == FishSkill.Echo)
            {
                Vector3 to = at + forward * EchoDistance;
                ProximityVoice.ServerFakeRipple(to);
                ServerRipple(to, "");
                return;
            }
            float hushRadius = HushRadius * FishSkills.Strength();
            if (skill == FishSkill.Hush)
            {
                s_hush.RemoveAll(b => b.until < Time.time);
                s_hush.Add(new Bubble { at = at, radius = hushRadius, until = Time.time + seconds });
            }
            var spots = skill == FishSkill.Survey ? ReefPulse.ServerSpots() : null;
            foreach (var fp in FishPlayer.All)
            {
                if (fp == null || fp.IsSharkBody || fp.IsOut || fp.connectionToClient == null) continue;
                switch (skill)
                {
                    case FishSkill.Survey: if (spots.Length > 0) fp.ServerSkillSurvey(spots, seconds); break;
                    case FishSkill.Sweep: fp.ServerSkillSweep(seconds); break;
                    case FishSkill.Shoal: fp.ServerSkillShoal(seconds); break;
                    case FishSkill.Listen: fp.ServerListenUntil = Time.time + seconds; Note(fp, "A ghost is listening for you"); break;
                    case FishSkill.Hush: fp.ServerSkillHush(at, hushRadius, seconds); break;
                }
            }
        }

        static bool Survey(FishPlayer who, float seconds)
        {
            var spots = ReefPulse.ServerSpots();
            if (spots.Length == 0) { Note(who, "No tasks left to mark"); return false; }
            if (MatchManager.Offline) ReefPulse.ShowTasksNow(spots, seconds);
            else who.ServerSkillSurvey(spots, seconds);
            return true;
        }

        static bool Sweep(FishPlayer who, float seconds)
        {
            if (MatchManager.Offline) FishAllies.SweepSharks(seconds);
            else who.ServerSkillSweep(seconds);
            return true;
        }

        // ---- the team skills ----

        /// <summary>How far ahead of the fish Echo's fake ripple appears, m.</summary>
        const float EchoDistance = 25f;
        const float HushRadius = 10f, MurkRadius = 8f, SurgeRadius = 10f, SurgeFactor = 1.35f;

        // Echo: every shark is shown a ripple 25 m ahead, as if a fish had spoken there. Fish listening see it too.
        static bool Echo(FishPlayer who)
        {
            Vector3 at = who.transform.position + who.transform.forward * EchoDistance;
            if (MatchManager.Offline) { SharkTargeting.HearNoise(at, 3f, null); return true; }
            ProximityVoice.ServerFakeRipple(at);
            ServerRipple(at, "");
            Note(who, "Echo sent");
            TeamNote(who, who.PlayerName + " sent an Echo: the shark heard a fake voice");
            return true;
        }

        struct Bubble { public Vector3 at; public float radius, until; }
        static readonly List<Bubble> s_hush = new List<Bubble>();

        // Hush: for a while no voice inside this bubble reaches the shark, not as sound and not as a ripple.
        // Every fish is shown where the bubble is (never the shark).
        static bool Hush(FishPlayer who, float seconds)
        {
            float radius = HushRadius * FishSkills.Strength();
            Vector3 at = who.transform.position;
            s_hush.RemoveAll(b => b.until < Time.time);
            s_hush.Add(new Bubble { at = at, radius = radius, until = Time.time + seconds });
            if (MatchManager.Offline) { SkillClouds.Hush(at, radius, seconds); return true; }
            foreach (var fp in FishPlayer.All)
                if (fp != null && !fp.IsSharkBody && !fp.IsOut && fp.connectionToClient != null) fp.ServerSkillHush(at, radius, seconds);
            TeamNote(who, who.PlayerName + " used Hush: stay inside the bubble to talk");
            return true;
        }

        /// <summary>Server: is a voice at <paramref name="at"/> inside a live Hush bubble?</summary>
        public static bool InHush(Vector3 at)
        {
            for (int i = s_hush.Count - 1; i >= 0; i--)
            {
                var b = s_hush[i];
                if (b.until < Time.time) { s_hush.RemoveAt(i); continue; }
                if ((b.at - at).sqrMagnitude <= b.radius * b.radius) return true;
            }
            return false;
        }

        // Murk: a cloud of ink at the fish that everyone sees, the shark too.
        static bool Murk(FishPlayer who, float seconds)
        {
            float radius = MurkRadius * FishSkills.Strength();
            if (MatchManager.Offline) SkillClouds.Murk(who.transform.position, radius, seconds);
            else who.ServerSkillMurk(who.transform.position, radius, seconds);
            TeamNote(who, who.PlayerName + " used Murk: hide in the cloud");
            return true;
        }

        // Surge: this fish and the fish near it swim faster for a few seconds.
        static bool Surge(FishPlayer who, float seconds)
        {
            float radius = SurgeRadius * FishSkills.Strength();
            if (MatchManager.Offline)
            {
                if (who.TryGetComponent(out FishMotor m)) m.SurgeFor(seconds, SurgeFactor);
                return true;
            }
            foreach (var fp in FishPlayer.All)
            {
                if (fp == null || fp.IsSharkBody || fp.IsOut || fp.connectionToClient == null) continue;
                if (fp == who || (fp.transform.position - who.transform.position).sqrMagnitude <= radius * radius)
                    fp.ServerSkillSurge(seconds, SurgeFactor);
            }
            return true;
        }

        // Harden: for a moment a bite on this fish only grazes it.
        static bool Harden(FishPlayer who, float seconds)
        {
            who.ServerHardenUntil = Time.time + seconds;
            Note(who, "Hardened");
            return true;
        }

        static bool Shoal(FishPlayer who, float seconds)
        {
            if (MatchManager.Offline) FishAllies.ShoalLocal(seconds);
            else who.ServerSkillShoal(seconds);
            return true;
        }

        static bool Listen(FishPlayer who, float seconds)
        {
            who.ServerListenUntil = Time.time + seconds;
            Note(who, "Listening for the shark's ripples");
            return true;
        }

        /// <summary>Server: the shark just got a ripple at <paramref name="at"/> (<paramref name="who"/> named if it
        /// heard that fish clearly). Every fish whose Listen is running is shown it.</summary>
        public static void ServerRipple(Vector3 at, string who)
        {
            if (MatchManager.Offline) return;
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp.ServerListenUntil > Time.time && !fp.IsSharkBody && !fp.IsOut && fp.connectionToClient != null)
                    fp.ServerSkillRipple(at, who);
        }

        /// <summary>Server: tell every OTHER living fish (never the shark) that <paramref name="who"/> used a team skill, so the
        /// combo gets used: nobody has to announce it by voice. No position goes with it.</summary>
        static void TeamNote(FishPlayer who, string text)
        {
            if (MatchManager.Offline) return;
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp != who && !fp.IsSharkBody && !fp.IsOut && fp.connectionToClient != null)
                    fp.ServerSkillNote(text);
        }

        static void Note(FishPlayer who, string text)
        {
            if (MatchManager.Offline) MatchHud.Flash(text.ToUpperInvariant(), 2f);
            else who.ServerSkillNote(text);
        }
    }
}
