using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FishGame
{
    /// <summary>
    /// Server-authoritative 2-player comms task. Two fish activate ONE shared station (an "n/2 players"
    /// prompt). Then across 3 rounds (lengths 3, 4, 5) one fish SEES the sequence for a few seconds and
    /// the OTHER inputs it — swapping which fish does which each round. The seer only ever reads the
    /// arrows and relays them (voice/Discord); the inputter never sees them. All rounds correct → the
    /// task completes (counts toward opening the exit and removes its props, e.g. the sea urchins).
    ///
    /// Place this on a scene object with a NetworkIdentity + a trigger collider; the server owns it.
    /// Joining is the HUD's usual prompt ("Press E to ..."); once in, the puzzle draws in the minigame overlay
    /// like the other stations (<see cref="SequencePuzzleView"/>, Hud/Minigames/Sequence.uxml).
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class NetworkedSequenceTask : NetworkBehaviour
    {
        /// <summary>Every puzzle in the world (enabled ones), for <see cref="ReefTasks"/> - searching the scene
        /// for them cost ~1 ms on the island each time.</summary>
        public static readonly List<NetworkedSequenceTask> All = new List<NetworkedSequenceTask>();

        enum Phase : byte { Idle, Show, Input, Done }

        [Header("Rounds")]
        [SerializeField] int[] roundLengths = { 3, 4, 5 };
        [Tooltip("Seconds the seer sees the sequence before the inputter's turn.")]
        [SerializeField] float showSeconds = 10f;
        [Tooltip("Pause between rounds / after feedback so it's readable.")]
        [SerializeField] float betweenRounds = 1.5f;

        [Header("Props")]
        [Tooltip("Objects hidden on all clients when the task completes (e.g. the sea urchins).")]
        [SerializeField] GameObject[] propsToRemove;

        [Tooltip("Settle the props onto the seabed at runtime. The seabed is eroded on the GPU and comes out " +
                 "different every run (up to a few metres), so props placed in the editor can end up buried.")]
        [SerializeField] bool restPropsOnSeabed = true;

        [Header("Props highlight (so the station can be found)")]
        [SerializeField] bool glowProps = true;
        [SerializeField] Color glowColor = new Color(0.2f, 1f, 0.8f);
        [Tooltip("Brightness of the glow at the top of a pulse.")]
        [SerializeField] float glowIntensity = 6f;
        [Tooltip("Pulses per second.")]
        [SerializeField] float glowPulseRate = 0.6f;

        [Header("Join")]
        [Tooltip("How close a fish must be to join / act - measured to the station or any of its props " +
                 "(the urchins), whichever is nearest.")]
        [SerializeField] float joinRadius = 6f;

        [Header("Testing")]
        [Tooltip("F3 puts a finished task back (urchins return, it can be played again). Anyone can press " +
                 "it. Turn off for real matches.")]
        [SerializeField] bool allowTestReset = true;
        [Tooltip("How long the end-of-task message (\"Reef repaired!\" / \"A partner left\") stays up.")]
        [SerializeField] float endMessageSeconds = 4f;

        [Header("Old uGUI canvas (kept hidden: the puzzle now draws in the minigame overlay)")]
        [SerializeField] GameObject arrowPanel;
        [SerializeField] GameObject statusRoot;

        // ---- synced state (drives the UI on every client) ----
        [SyncVar(hook = nameof(OnIntChanged))] int _joined;
        [SyncVar(hook = nameof(OnPhaseChanged))] Phase _phase = Phase.Idle;
        [SyncVar(hook = nameof(OnIntChanged))] int _roundIndex;
        [SyncVar(hook = nameof(OnUintChanged))] uint _seerNetId;
        [SyncVar(hook = nameof(OnUintChanged))] uint _inputterNetId;
        [SyncVar(hook = nameof(OnConsumedChanged))] bool _consumed; // done: props hidden for everyone
        // Who has joined (0 = empty seat), so each client knows whether it's the one waiting here.
        [SyncVar(hook = nameof(OnUintChanged))] uint _player1;
        [SyncVar(hook = nameof(OnUintChanged))] uint _player2;

        // ---- server state ----
        readonly List<FishPlayer> _players = new List<FishPlayer>();
        readonly List<Direction> _sequence = new List<Direction>();
        int[] _submitted;
        bool _gotSubmission;
        bool _cancelled;   // a seated player pressed E mid-run: the run ends for both

        // ---- client interaction ----
        /// <summary>True while the local fish is next to any reef puzzle and can press E to join —
        /// FishPlayer checks it so E joins the task instead of eating.</summary>
        public static bool LocalNearAnyTask => s_nearFrame >= Time.frameCount - 1;
        static int s_nearFrame = -10;

        /// <summary>Solved (its urchins are gone) - nothing left to do here.</summary>
        public bool Done => _consumed;

        /// <summary>The middle of its urchins, where a marker on it goes.</summary>
        public Vector3 MarkerPoint
        {
            get
            {
                Vector3 sum = Vector3.zero;
                int n = 0;
                if (propsToRemove != null)
                    foreach (var prop in propsToRemove)
                        if (prop != null && prop.activeInHierarchy) { sum += prop.transform.position; n++; }
                return n > 0 ? sum / n : transform.position;
            }
        }

        bool _localInRange;
        float _localDistance = float.MaxValue;
        readonly List<Direction> _inputBuffer = new List<Direction>();
        InputAction _reset;   // F3, testing only; everything else is GameInput's
        FishPlayer _parkedFish; // the local body we parked (controls off) while it's part of the task
        float _messageUntil;    // a RIGHT / FIXED / PARTNER LEFT shout keeps the overlay up until then
        readonly List<Direction> _shown = new List<Direction>();   // the reader's arrows this round
        float _showStart;       // when this round's reading time began
        Renderer[] _propRenderers;
        MaterialPropertyBlock _glowBlock;
        bool _restPending;
        static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");
        static readonly int EmissiveWeightId = Shader.PropertyToID("_EmissiveExposureWeight");

        FishPlayer LocalFish =>
            NetworkClient.localPlayer != null ? NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;

        int CurrentLen => (_roundIndex >= 0 && _roundIndex < roundLengths.Length) ? roundLengths[_roundIndex] : 0;
        bool IAmSeer { get { var lf = LocalFish; return lf != null && lf.netId == _seerNetId; } }
        bool IAmInputter { get { var lf = LocalFish; return lf != null && lf.netId == _inputterNetId; } }
        bool IAmJoined { get { var lf = LocalFish; return lf != null && lf.netId != 0 && (lf.netId == _player1 || lf.netId == _player2); } }

        // ======================================================================= client input
        void Awake()
        {
            _reset = new InputAction("TaskReset", InputActionType.Button);
            _reset.AddBinding("<Keyboard>/f3");

            if (arrowPanel != null) arrowPanel.SetActive(false);
            if (statusRoot != null) statusRoot.SetActive(false);
        }

        void OnEnable()
        {
            All.Add(this);
            _reset.Enable();
            TerrainNetSync.SeabedChanged += QueueRest;
            _restPending = true;
        }

        void OnDisable()
        {
            All.Remove(this);
            _reset.Disable();
            TerrainNetSync.SeabedChanged -= QueueRest;
            Park(null); // never leave the local fish stuck
            SequencePuzzleView.Close(this);
        }

        void QueueRest() => _restPending = true;

        void Update()
        {
            if (_restPending && restPropsOnSeabed) { _restPending = false; RestPropsOnSeabed(); }
            if (isServer) ServerPruneWaiting();
            if (!NetworkClient.active) return;
            if (glowProps && !_consumed) GlowProps();

            var lf = LocalFish;
            bool joined = IAmJoined;
            bool wasInRange = _localInRange;
            _localDistance = lf != null && !lf.IsShark && !Gone(lf) ? DistanceTo(lf.transform.position) : float.MaxValue;
            _localInRange = _localDistance <= joinRadius;
            if ((_localInRange || joined) && _phase == Phase.Idle && !_consumed) s_nearFrame = Time.frameCount;
            if (_localInRange && !wasInRange) Debug.Log($"[Task] {name}: in range ({_localDistance:0.0} m) - E to join");

            // E joins; once seated, E again leaves - while waiting, or mid-run (which ends it for both).
            if (!_consumed && lf != null && !PauseMenu.IsOpen && GameInput.Interact.WasPressedThisFrame())
            {
                if (joined) { if (_phase != Phase.Done) lf.CmdLeaveSequenceTask(netId); }
                else if (_phase == Phase.Idle && _localInRange) lf.CmdJoinSequenceTask(netId);
            }

            // Parked from joining until the task is done (or we leave / it resets / we're caught): WASD are arrows then.
            Park(joined && !_consumed && _phase != Phase.Done && lf != null && !Gone(lf) ? lf : null);

            // Entering the sequence: arrows (WASD / arrow keys / d-pad or stick), submit, delete.
            if (GameInput.PuzzleArrowPressed(out Vector2 arrow)) OnDir(arrow);
            if (GameInput.PuzzleSubmit.WasPressedThisFrame()) TrySubmit();
            if (GameInput.PuzzleDelete.WasPressedThisFrame()) TryDelete();

            // F3 (testing): put a finished task back so it can be played again.
            if (allowTestReset && _consumed && lf != null && !PauseMenu.IsOpen && _reset.WasPressedThisFrame())
                lf.CmdResetSequenceTask(netId);

            // Not in it yet: the HUD's usual prompt, and how many are already waiting here.
            if (_phase == Phase.Idle && !_consumed && !joined && _localInRange && !PauseMenu.IsOpen)
            {
                MatchHud.ShowPrompt($"Press {GameInput.Interact.Token} to fix the reef with a partner");
                if (_joined > 0) MatchHud.ShowStatus($"{_joined}/2 fish ready");
            }

            // The reader's time running down; and let a shout's hold run out.
            if (SequencePuzzleView.IsOpenFor(this))
                SequencePuzzleView.SetTimer(_phase == Phase.Show ? 1f - (Time.time - _showStart) / Mathf.Max(0.1f, showSeconds) : -1f);
            if (_phase == Phase.Idle || _phase == Phase.Done) RefreshUI();
        }

        // Drop each prop onto this run's seabed (everyone has the host's heights, so they all agree),
        // sunk a fifth of its height so it sits in the sand rather than on it.
        void RestPropsOnSeabed()
        {
            var terrain = FindAnyObjectByType<TestTerrain>();
            if (terrain == null || !terrain.TryGetComponent(out MeshCollider seabed) || seabed.sharedMesh == null) return;
            if (propsToRemove == null) return;

            Bounds sb = seabed.bounds;
            float top = sb.max.y + 5f;
            foreach (var prop in propsToRemove)
            {
                if (prop == null || !prop.activeInHierarchy) continue;
                Vector3 pos = prop.transform.position;
                if (!seabed.Raycast(new Ray(new Vector3(pos.x, top, pos.z), Vector3.down), out var hit, top - sb.min.y + 10f))
                    continue;
                var r = prop.GetComponentInChildren<Renderer>();
                float below = r != null ? pos.y - r.bounds.min.y : 0f;
                float height = r != null ? r.bounds.size.y : 0f;
                prop.transform.position = new Vector3(pos.x, hit.point.y + below - 0.2f * height, pos.z);
            }
        }

        // Soft pulsing glow on the props so the station stands out on the dark seabed. Exposure weight 0
        // keeps HDRP's camera exposure from dimming the emission to nothing underwater.
        void GlowProps()
        {
            if (_propRenderers == null)
            {
                var list = new List<Renderer>();
                if (propsToRemove != null)
                    foreach (var p in propsToRemove)
                        if (p != null) list.AddRange(p.GetComponentsInChildren<Renderer>(true));
                _propRenderers = list.ToArray();
                _glowBlock = new MaterialPropertyBlock();
            }

            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * glowPulseRate * 2f * Mathf.PI);
            Color emissive = glowColor * (glowIntensity * pulse);
            foreach (var r in _propRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_glowBlock);
                _glowBlock.SetColor(EmissiveColorId, emissive);
                _glowBlock.SetFloat(EmissiveWeightId, 0f);
                r.SetPropertyBlock(_glowBlock);
            }
        }

        // Distance from a point to the station: its centre or any of its props (the urchins) - you've
        // "reached" it when you're at the urchins, wherever on the cluster, however big the fish is.
        float DistanceTo(Vector3 p)
        {
            float best = (p - transform.position).sqrMagnitude;
            if (propsToRemove != null)
                foreach (var prop in propsToRemove)
                    if (prop != null && prop.activeInHierarchy)
                        best = Mathf.Min(best, (p - prop.transform.position).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        // Turn controls off for the given local body (or release whichever we parked, when null).
        void Park(FishPlayer body)
        {
            if (_parkedFish == body) return;
            if (_parkedFish != null) _parkedFish.SetTaskLocked(false);
            _parkedFish = body;
            if (body != null) body.SetTaskLocked(true);
        }

        void OnDir(Vector2 v)
        {
            if (_phase != Phase.Input || !IAmInputter || PauseMenu.IsOpen) return;
            Direction d;
            if (v == Vector2.up) d = Direction.Up;
            else if (v == Vector2.down) d = Direction.Down;
            else if (v == Vector2.left) d = Direction.Left;
            else if (v == Vector2.right) d = Direction.Right;
            else return;

            if (_inputBuffer.Count >= CurrentLen) return;
            _inputBuffer.Add(d);
            RefreshUI();
        }

        void TryDelete()
        {
            if (_phase != Phase.Input || !IAmInputter || _inputBuffer.Count == 0 || PauseMenu.IsOpen) return;
            _inputBuffer.RemoveAt(_inputBuffer.Count - 1);
            RefreshUI();
        }

        void TrySubmit()
        {
            if (_phase != Phase.Input || !IAmInputter || _inputBuffer.Count < CurrentLen || PauseMenu.IsOpen) return;
            var dirs = new int[_inputBuffer.Count];
            for (int i = 0; i < dirs.Length; i++) dirs[i] = (int)_inputBuffer[i];
            LocalFish.CmdSubmitSequence(netId, dirs);
        }

        // ======================================================================= client UI
        void OnIntChanged(int _, int __) => RefreshUI();
        void OnPhaseChanged(Phase _, Phase phase)
        {
            if (phase == Phase.Show) _showStart = Time.time;
            else _shown.Clear();   // the reader's arrows only live for their reading time
            RefreshUI();
        }
        void OnUintChanged(uint _, uint __) => RefreshUI();

        // Done hides the props for everyone (late joiners too, via OnStartClient); a test reset brings
        // them back.
        void OnConsumedChanged(bool _, bool consumed) => ShowProps(!consumed);

        public override void OnStartClient()
        {
            base.OnStartClient();
            ShowProps(!_consumed);
        }

        void ShowProps(bool show)
        {
            if (propsToRemove != null)
                foreach (var p in propsToRemove) if (p != null) p.SetActive(show);
            if (show) _restPending = true; // settle them again on the current seabed
        }

        // Everything the two players see, from the synced state. Nobody else sees the overlay.
        void RefreshUI()
        {
            bool holding = Time.time < _messageUntil;
            var lf = LocalFish;
            bool inIt = lf != null && !lf.IsShark && !Gone(lf) && !_consumed && !MatchHud.RoundOver &&
                        (_phase == Phase.Idle ? IAmJoined : _phase != Phase.Done && (IAmSeer || IAmInputter));
            if (!inIt)
            {
                // a shout keeps the last board up for its time (not once caught or the round's over)
                if (!holding || MatchHud.RoundOver || (lf != null && lf.IsBeingEaten)) SequencePuzzleView.Close(this);
                return;
            }

            SequencePuzzleView.Open(this);
            if (!SequencePuzzleView.IsOpenFor(this)) return;
            int round = _roundIndex + 1, rounds = roundLengths.Length, len = CurrentLen;
            switch (_phase)
            {
                case Phase.Idle:
                    SequencePuzzleView.ShowWaiting(_joined, SpeciesName(lf));
                    break;
                case Phase.Show:
                    if (IAmSeer) SequencePuzzleView.ShowRound("READ IT OUT", round, rounds, len, _shown, -1, SequencePuzzleView.Keys.Leave);
                    else SequencePuzzleView.ShowRound("LISTEN", round, rounds, len, null, -1, SequencePuzzleView.Keys.Leave);
                    break;
                case Phase.Input:
                    if (IAmInputter)
                        SequencePuzzleView.ShowRound("ENTER IT", round, rounds, len, _inputBuffer,
                            _inputBuffer.Count < len ? _inputBuffer.Count : -1, SequencePuzzleView.Keys.Enter);
                    else SequencePuzzleView.ShowRound("THEIR TURN", round, rounds, len, null, -1, SequencePuzzleView.Keys.Leave);
                    break;
            }
        }

        static string SpeciesName(FishPlayer fp)
        {
            var lib = FishSpecies.Instance;
            int i = fp.Species - 1;
            return lib != null && i >= 0 && i < lib.species.Count ? lib.species[i].name : null;
        }

        [TargetRpc]
        void TargetShowSequence(NetworkConnectionToClient target, int[] dirs)
        {
            _shown.Clear();
            foreach (int d in dirs) _shown.Add((Direction)d);
            _showStart = Time.time;
            RefreshUI();
        }

        [ClientRpc]
        void RpcBeginInput()
        {
            _inputBuffer.Clear();
            _shown.Clear();
            RefreshUI();
        }

        // A shout on the overlay's slab (only the two players have it open). hold: the end of the task
        // ("REEF FIXED!", "PARTNER LEFT"): the overlay stays up for endMessageSeconds so it can be read.
        [ClientRpc]
        void RpcFeedback(string msg, bool good, bool hold)
        {
            if (!SequencePuzzleView.IsOpenFor(this)) return;
            MinigameHud.Flash(msg, good);
            if (hold) _messageUntil = Time.time + endMessageSeconds;
        }

        [ClientRpc]
        void RpcClearMessage()
        {
            _messageUntil = 0f;
            RefreshUI();
        }

        // ======================================================================= server
        [Server]
        public void ServerJoin(FishPlayer fp)
        {
            if (_phase != Phase.Idle || _consumed || fp == null || fp.IsShark || Gone(fp) || _players.Contains(fp)) return;
            // Same reach rule as the client, plus a little slack for the lag between the two.
            if (DistanceTo(fp.transform.position) > joinRadius + 2f)
            {
                Debug.Log($"[Task] {name}: rejected join from {fp.name}, {DistanceTo(fp.transform.position):0.0} m away");
                return;
            }

            _players.Add(fp);
            SyncSeats();
            if (_players.Count >= 2) StartCoroutine(ServerRun());
        }

        /// <summary>A waiting player changed their mind (E again) - free their seat.</summary>
        [Server]
        public void ServerLeave(FishPlayer fp)
        {
            if (_phase == Phase.Idle)
            {
                if (_players.Remove(fp)) SyncSeats();
            }
            else if (_phase != Phase.Done && _players.Contains(fp)) _cancelled = true; // ServerRun aborts
        }

        // While waiting, drop seats whose body is gone (left the game, swapped role, got eaten).
        [Server]
        void ServerPruneWaiting()
        {
            if (_phase != Phase.Idle || _players.Count == 0) return;
            if (_players.RemoveAll(Gone) > 0) SyncSeats();
        }

        // Left the game, swapped body, or out of the round (eaten / escaped / dead).
        static bool Gone(FishPlayer p) => p == null || p.IsOut || p.IsBeingEaten;

        [Server]
        void SyncSeats()
        {
            _joined = _players.Count;
            _player1 = _players.Count > 0 && _players[0] != null ? _players[0].netId : 0u;
            _player2 = _players.Count > 1 && _players[1] != null ? _players[1].netId : 0u;
        }

        [Server]
        public void ServerSubmit(FishPlayer fp, int[] dirs)
        {
            if (_phase != Phase.Input || fp == null || fp.netId != _inputterNetId) return;
            _submitted = dirs;
            _gotSubmission = true;
        }

        [Server]
        IEnumerator ServerRun()
        {
            _roundIndex = 0;
            _cancelled = false;
            while (_roundIndex < roundLengths.Length)
            {
                // Swap who sees / inputs each round.
                FishPlayer seer = _players[_roundIndex % 2];
                FishPlayer inputter = _players[(_roundIndex + 1) % 2];
                if (Broken()) { AbortLeft(); yield break; } // someone left: reset, don't reward
                _seerNetId = seer.netId;
                _inputterNetId = inputter.netId;

                // Generate + show to the seer only.
                _sequence.Clear();
                int len = roundLengths[_roundIndex];
                for (int i = 0; i < len; i++) _sequence.Add((Direction)Random.Range(0, 4));

                _phase = Phase.Show;
                var dirs = new int[len];
                for (int i = 0; i < len; i++) dirs[i] = (int)_sequence[i];
                TargetShowSequence(seer.connectionToClient, dirs);
                for (float t = 0f; t < showSeconds; t += Time.deltaTime)
                {
                    if (Broken()) { AbortLeft(); yield break; }
                    yield return null;
                }

                // Inputter's turn.
                _gotSubmission = false; _submitted = null;
                _phase = Phase.Input;
                RpcBeginInput();

                float deadline = Time.time + 120f;
                while (!_gotSubmission && Time.time < deadline)
                {
                    if (Broken()) { AbortLeft(); yield break; }
                    yield return null;
                }
                if (Broken()) { AbortLeft(); yield break; }

                bool correct = _submitted != null && Matches(_submitted, _sequence);
                if (correct)
                {
                    RpcFeedback("RIGHT!", true, false);
                }
                else
                {
                    RpcFeedback("WRONG!", false, false);
                    // stay on the same round; regenerate next loop
                }
                for (float t = 0f; t < betweenRounds; t += Time.deltaTime)
                {
                    if (Broken()) { AbortLeft(); yield break; }
                    yield return null;
                }
                // Advance only after the pause: the round number is synced, so moving on at once had the
                // inputter's board jump to the next round (or "4/3" after the last) while RIGHT! was showing.
                if (correct) _roundIndex++;
            }

            // The shout goes first: it holds the two players' overlay open, so the state changes below
            // (which would close it) can't beat it there - on the host they apply at once.
            RpcFeedback("REEF FIXED!", true, true); // the two players; everyone else hears it via TaskCompleted
            _phase = Phase.Done;
            _consumed = true;
            _players.Clear();
            SyncSeats(); // everyone's released
            if (MatchManager.Instance != null)
                MatchManager.Instance.TaskCompleted(transform.position, "Reef repair");
        }

        bool Broken() => _cancelled || Gone(_players[0]) || Gone(_players[1]);

        [Server]
        void AbortLeft()
        {
            _cancelled = false;
            _seerNetId = 0;
            _inputterNetId = 0;
            _roundIndex = 0;
            RpcFeedback("PARTNER LEFT", false, true);   // first, as above
            _phase = Phase.Idle;
            _players.Clear();
            SyncSeats();
        }

        /// <summary>Testing (F3, any player): put a finished task back - urchins return and it can be
        /// played again (and rewards again).</summary>
        [Server]
        public void ServerResetForTesting()
        {
            if (!allowTestReset || !_consumed) return;
            _players.Clear();
            SyncSeats();
            _roundIndex = 0;
            _seerNetId = 0;
            _inputterNetId = 0;
            _phase = Phase.Idle;
            _consumed = false;
            RpcClearMessage();
            Debug.Log($"[Task] {name}: reset for testing (F3).");
        }

        static bool Matches(int[] input, List<Direction> seq)
        {
            if (input == null || input.Length != seq.Count) return false;
            for (int i = 0; i < seq.Count; i++) if ((int)seq[i] != input[i]) return false;
            return true;
        }
    }
}
