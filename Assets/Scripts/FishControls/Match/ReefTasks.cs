using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace FishGame
{
    /// <summary>What a task on the reef is. Sent over the wire as a byte (<see cref="ReefPulse"/>).</summary>
    public enum ReefTaskKind : byte
    {
        Turtle = 0,   // a tangled turtle (TangledTurtle): two fish bite its ropes in pairs
        Trash = 1,    // a trash sinkhole (Sinkhole): push trash into it
        Puzzle = 2,   // a reef puzzle (NetworkedSequenceTask): two fish read and enter arrows
        Leak = 3,     // a leaking drum (LeakStation)
        Coral = 4,    // bleached coral (CoralScrubStation)
        Line = 5,     // a tangled line (UntangleStation)
    }

    /// <summary>
    /// The one list of the reef's tasks and where they are, read by everything that points at them: task tags
    /// (<see cref="TaskTags"/>), the Reef Pulse (<see cref="ReefPulse"/>, server side) and the objectives panel
    /// (<see cref="FishGuide"/>). A task is "available" until it's done; the trash clean-up is one task with
    /// several sinkholes, and each hole is a place to go.
    /// Reads the tasks' own synced state, so it gives the same answer on every machine.
    /// </summary>
    public static class ReefTasks
    {
        public struct Entry
        {
            public Object task;      // the task component (TangledTurtle, Sinkhole, NetworkedSequenceTask, MinigameStation)
            public ReefTaskKind kind;
            public Vector3 at;       // where a marker on it goes
            public bool done;
        }

        /// <summary>One line of the round's progress per kind: how many there are and how many are done. The
        /// trash clean-up counts trash sunk against its goal instead.</summary>
        public struct Tally
        {
            public int total, done;
            public bool Present => total > 0;
            public bool Complete => total > 0 && done >= total;
        }

        static readonly List<NetworkedSequenceTask> s_puzzles = new List<NetworkedSequenceTask>();
        static int s_puzzlesFrame = -10;

        /// <summary>Every task in this round (done ones too when <paramref name="includeDone"/>), into
        /// <paramref name="into"/> (cleared first).</summary>
        public static void Collect(List<Entry> into, bool includeDone = false)
        {
            into.Clear();
            foreach (var turtle in TangledTurtle.All)
                Add(into, turtle, ReefTaskKind.Turtle, includeDone);
            foreach (var hole in Sinkhole.All)
                Add(into, hole, ReefTaskKind.Trash, includeDone);
            foreach (var puzzle in Puzzles())
                Add(into, puzzle, ReefTaskKind.Puzzle, includeDone);
            foreach (var station in MinigameStation.All)
                Add(into, station, KindOf(station), includeDone);
        }

        static void Add(List<Entry> into, Object task, ReefTaskKind kind, bool includeDone)
        {
            if (task == null) return;
            bool open = Where(task, out Vector3 at);
            if (!open && !includeDone) return;
            if (!open) at = ((Component)task).transform.position;
            into.Add(new Entry { task = task, kind = kind, at = at, done = !open });
        }

        // The reef puzzles have no list of their own; look them up at most once a frame.
        static List<NetworkedSequenceTask> Puzzles()
        {
            if (s_puzzlesFrame != Time.frameCount)
            {
                s_puzzlesFrame = Time.frameCount;
                s_puzzles.Clear();
                s_puzzles.AddRange(Object.FindObjectsByType<NetworkedSequenceTask>(FindObjectsInactive.Exclude));
            }
            return s_puzzles;
        }

        public static ReefTaskKind KindOf(MinigameStation station) => station switch
        {
            LeakStation => ReefTaskKind.Leak,
            CoralScrubStation => ReefTaskKind.Coral,
            _ => ReefTaskKind.Line,
        };

        /// <summary>The task's kind, false if it isn't one.</summary>
        public static bool TryKind(Object task, out ReefTaskKind kind)
        {
            switch (task)
            {
                case TangledTurtle: kind = ReefTaskKind.Turtle; return true;
                case Sinkhole: kind = ReefTaskKind.Trash; return true;
                case NetworkedSequenceTask: kind = ReefTaskKind.Puzzle; return true;
                case MinigameStation s: kind = KindOf(s); return true;
            }
            kind = default;
            return false;
        }

        /// <summary>Where a task's marker goes; false once it's done (or gone).</summary>
        public static bool Where(Object task, out Vector3 at)
        {
            switch (task)
            {
                case NetworkedSequenceTask puzzle when puzzle != null && !puzzle.Done:
                    at = puzzle.MarkerPoint;
                    return true;
                case TangledTurtle turtle when turtle != null && !turtle.Freed:
                    at = turtle.transform.position;
                    return true;
                case Sinkhole hole when hole != null && !hole.Complete:
                    at = hole.Centre;
                    return true;
                case MinigameStation station when station != null && !station.Done:
                    at = station.transform.position;
                    return true;
            }
            at = default;
            return false;
        }

        /// <summary>A task by its network id (a client resolving what the server named), or null.</summary>
        public static Object Find(uint netId)
        {
            if (netId == 0) return null;
            var spawned = NetworkServer.active ? NetworkServer.spawned : NetworkClient.spawned;
            if (!spawned.TryGetValue(netId, out var identity) || identity == null) return null;
            if (identity.TryGetComponent(out TangledTurtle t)) return t;
            if (identity.TryGetComponent(out Sinkhole h)) return h;
            if (identity.TryGetComponent(out NetworkedSequenceTask p)) return p;
            if (identity.TryGetComponent(out MinigameStation s)) return s;
            return null;
        }

        /// <summary>Short name, as the markers and the objectives panel say it.</summary>
        public static string Label(ReefTaskKind kind) => kind switch
        {
            ReefTaskKind.Turtle => "Tangled turtle",
            ReefTaskKind.Trash => "Trash sinkhole",
            ReefTaskKind.Puzzle => "Reef puzzle",
            ReefTaskKind.Leak => "Leaking drum",
            ReefTaskKind.Coral => "Bleached coral",
            _ => "Tangled line",
        };

        /// <summary>A solo station minigame (grouped together in the objectives panel).</summary>
        public static bool IsStation(ReefTaskKind kind) => kind >= ReefTaskKind.Leak;

        /// <summary>The round's progress, kind by kind (index = (int)ReefTaskKind). The turtle counts rope pairs
        /// cut (two per turtle); the trash, pieces sunk against the goal.</summary>
        public static void Progress(Tally[] into)
        {
            for (int i = 0; i < into.Length; i++) into[i] = default;
            foreach (var turtle in TangledTurtle.All)
            {
                if (turtle == null) continue;
                into[(int)ReefTaskKind.Turtle].total += 2;
                into[(int)ReefTaskKind.Turtle].done += turtle.PairsCut;
            }
            // Every hole carries the same count (the clean-up's progress).
            foreach (var hole in Sinkhole.All)
            {
                if (hole == null || hole.Goal <= 0) continue;
                into[(int)ReefTaskKind.Trash] = new Tally { total = hole.Goal, done = Mathf.Min(hole.Collected, hole.Goal) };
                if (hole.Complete) into[(int)ReefTaskKind.Trash].done = hole.Goal;
                break;
            }
            foreach (var puzzle in Puzzles())
            {
                into[(int)ReefTaskKind.Puzzle].total++;
                if (puzzle.Done) into[(int)ReefTaskKind.Puzzle].done++;
            }
            foreach (var station in MinigameStation.All)
            {
                if (station == null) continue;
                int k = (int)KindOf(station);
                into[k].total++;
                if (station.Done) into[k].done++;
            }
        }

        /// <summary>Whole tasks in a <see cref="Progress"/> tally: a turtle freed, the clean-up done, a puzzle,
        /// a station.</summary>
        public static void Whole(Tally[] tally, out int total, out int done)
        {
            var turtle = tally[(int)ReefTaskKind.Turtle];
            total = turtle.total / 2;
            done = turtle.done / 2;
            var trash = tally[(int)ReefTaskKind.Trash];
            if (trash.Present) { total++; if (trash.Complete) done++; }
            for (int k = (int)ReefTaskKind.Puzzle; k < KindCount; k++)
            {
                total += tally[k].total;
                done += tally[k].done;
            }
        }

        static readonly Tally[] s_scratch = new Tally[KindCount];

        /// <summary>How many whole tasks this round's reef has.</summary>
        public static int WholeTotal()
        {
            Progress(s_scratch);
            Whole(s_scratch, out int total, out _);
            return total;
        }

        /// <summary>Kinds in <see cref="ReefTaskKind"/>.</summary>
        public const int KindCount = 6;
    }
}
