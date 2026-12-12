using ReefRun;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishGame
{
    /// <summary>
    /// The fish's skill on its HUD, built into the same layout as <see cref="FishGuide"/> (it is made and ticked by it,
    /// so it pauses, hides and takes the painted skin with the rest):
    ///   * a chip above the Reef Pulse chip: the skill's key, name and state (uses left, or the cooldown),
    ///     and the passive under it,
    ///   * a card at the start of the round that names the skill and the passive. It says only this fish sees it:
    ///     telling the team is the point.
    /// The state comes from <see cref="FishSkills.Mine"/>; the key is <see cref="GameInput.FishSkillKey"/>.
    /// Styles: Resources/Hud/FishGuide.uss (the .fg-skill* rules).
    /// </summary>
    public class FishSkillHud
    {
        const float CardSeconds = 11f;

        readonly ReefSlab _chip, _card;
        readonly Label _name, _status, _passive;
        readonly Label _cardSkillName, _cardSkillLine, _cardPassiveName, _cardPassiveLine;
        // the block in the Tab panel
        VisualElement _tabBlock;
        Label _tabName, _tabStatus, _tabLine, _tabPassive, _tabPassiveLine;
        FishSkill _shownSkill;
        FishPassive _shownPassive;
        string _lastStatus = "";

        public FishSkillHud(VisualElement hud)
        {
            // The chip reuses the Reef Pulse chip's look.
            _chip = Slab(hud, "skill", "slab--from-right", "fg-pulse", "fg-skill");
            _chip.Add(InputGlyphs.Tile(GameInput.FishSkillKey, InputSet.Fish, "fg-pulse-key"));
            var words = Box(_chip, "fg-pulse-words");
            _name = Text(words, "", "fg-pulse-label", "cb");
            _status = Text(words, "", "fg-pulse-by");
            _passive = Text(words, "", "fg-skill-passive");

            _card = Slab(hud, "skillcard", "fg-brief", "fg-skillcard");
            Text(_card, "YOUR SKILL", "fg-skillcard-tag", "cb");
            var cols = Box(_card, "fg-skillcols");
            var a = Box(cols, "fg-skillcol");
            Text(a, "ACTIVE", "fg-skillcol-tag", "cb");
            _cardSkillName = Text(a, "", "fg-skillcol-name", "xb");
            _cardSkillLine = Text(a, "", "fg-skillcol-line");
            var p = Box(cols, "fg-skillcol");
            Text(p, "PASSIVE", "fg-skillcol-tag", "cb");
            _cardPassiveName = Text(p, "", "fg-skillcol-name", "fg-skillcol-name--passive", "xb");
            _cardPassiveLine = Text(p, "", "fg-skillcol-line");
            var foot = Box(_card, "fg-keys", "fg-skillcard-foot");
            MatchHud.FillKeys(foot, "Only you can see this. Tell your team if it helps them.  {fish_skill} Use it", "fg-keys-text");

            _chip.EnableInClassList("hidden", true);
            _card.EnableInClassList("hidden", true);
        }

        /// <summary>The Tab panel's "your skill" block, put in the panel's expandable part (FishGuide builds the panel).</summary>
        public void BuildPanelBlock(VisualElement more)
        {
            _tabBlock = Box(more, "fg-skillblock");
            Text(_tabBlock, "YOUR SKILL", "fg-guide-title", "cb");
            var row = Box(_tabBlock, "fg-keys", "fg-guide-line", "fg-skillblock-row");
            row.Add(InputGlyphs.Tile(GameInput.FishSkillKey, InputSet.Fish));
            _tabName = Text(row, "", "fg-skillblock-name", "xb");
            _tabStatus = Text(row, "", "fg-skillblock-status", "cb");
            _tabLine = Text(_tabBlock, "", "fg-skillblock-line");
            var prow = Box(_tabBlock, "fg-keys", "fg-guide-line", "fg-skillblock-row");
            Text(prow, "PASSIVE", "fg-skillblock-status", "cb");
            _tabPassive = Text(prow, "", "fg-skillblock-name", "fg-skillblock-name--passive", "xb");
            _tabPassiveLine = Text(_tabBlock, "", "fg-skillblock-line");
            more.Insert(1, _tabBlock);   // under the goal text, above the survival guide
            _tabBlock.EnableInClassList("hidden", true);
        }

        /// <summary>The chip while this fish is a ghost: the action Q uses (E cycles it) and the team's ghost pool.</summary>
        public void TickGhost(FishPlayer me, MatchManager m, bool free)
        {
            bool can = m != null && m.RoundRunning &&
                       (me.Outcome == PlayerOutcome.Eaten || me.Outcome == PlayerOutcome.Died);
            if (!can) { Hide(); return; }
            _tabBlock?.EnableInClassList("hidden", true);
            _card.EnableInClassList("hidden", true);
            if (!FishSkills.GhostCan(FishSkills.Mine.ghostAct)) FishSkills.Mine.ghostAct = FishSkills.NextGhostAct(FishSkills.Mine.ghostAct);
            if (free && GameInput.Interact.WasPressedThisFrame())
                FishSkills.Mine.ghostAct = FishSkills.NextGhostAct(FishSkills.Mine.ghostAct);
            if (free && GameInput.FishSkillKey.WasPressedThisFrame()) FishSkills.RequestGhost(me, FishSkills.Mine.ghostAct);
            float wait = FishSkills.Mine.ghostReadyAt - Time.unscaledTime;
            int cost = FishSkills.GhostCost(FishSkills.Mine.ghostAct);
            bool ready = m.GhostPool >= cost && wait <= 0f && !FishSkills.BreaksReserve(m, cost);
            _name.text = FishSkills.GhostActName(FishSkills.Mine.ghostAct) + (cost > 1 ? $"  ({cost})" : "");
            _passive.text = $"GHOST CHARGES {m.GhostPool}/{MatchManager.GhostPoolCap}  -  {GameInput.Interact.Token} SWITCH";
            _status.text = m.GhostPool <= 0 ? "EMPTY" : m.GhostPool < cost ? $"NEEDS {cost}"
                : FishSkills.BreaksReserve(m, cost) ? "SAVED" : wait > 0f ? Mathf.CeilToInt(wait) + "s" : "READY";
            _lastStatus = "";
            _shownSkill = FishSkill.None;   // the next living Tick fills the chip again
            _chip.EnableInClassList("fg-pulse--ready", ready);
            _chip.EnableInClassList("fg-pulse--used", !ready);
            _chip.EnableInClassList("hidden", false);
        }

        public void Hide()
        {
            _tabBlock?.EnableInClassList("hidden", true);
            _chip.EnableInClassList("hidden", true);
            _card.EnableInClassList("hidden", true);
        }

        /// <summary>Every frame the fish HUD shows. <paramref name="free"/>: no menu or minigame is in the way.</summary>
        public void Tick(FishPlayer me, MatchManager m, bool free, bool running)
        {
            var mine = FishSkills.Mine.skill;
            if (!running || mine == FishSkill.None) { Hide(); return; }

            if (free && GameInput.FishSkillKey.WasPressedThisFrame())
            {
                FishSkills.Request(me);
                FishSkills.Mine.cardDone = true;
            }

            if (mine != _shownSkill || FishSkills.Mine.passive != _shownPassive) Fill(mine, FishSkills.Mine.passive);
            Passives(me);

            var d = FishSkills.DefOf(mine);
            float left = FishSkills.Mine.readyAt - Time.unscaledTime;
            bool charged = d.charges > 0;
            bool out_ = charged && FishSkills.Mine.charges <= 0;
            bool ready = !out_ && left <= 0f;
            string status;
            if (out_) status = "NONE LEFT";
            else if (!ready) status = charged ? $"{FishSkills.Mine.charges} LEFT  -  READY IN {Mathf.CeilToInt(left)}" : $"READY IN {Mathf.CeilToInt(left)}";
            else status = charged ? $"{FishSkills.Mine.charges} LEFT" : "READY";
            if (status != _lastStatus) { _status.text = status; _tabStatus.text = status; _lastStatus = status; }
            _tabBlock.EnableInClassList("hidden", false);
            _chip.EnableInClassList("fg-pulse--ready", ready);
            _chip.EnableInClassList("fg-pulse--used", !ready);
            _chip.EnableInClassList("hidden", false);

            bool card = !FishSkills.Mine.cardDone && Time.unscaledTime - FishSkills.Mine.dealtAt < CardSeconds && free;
            _card.EnableInClassList("hidden", !card);
        }

        // The passives that need watching each frame: Herd and Strong Swimmer set the motor's bonuses, Aware shows
        // a readout of whether the shark is near enough to hear this fish.
        void Passives(FishPlayer me)
        {
            var p = FishSkills.Mine.passive;
            if (me.TryGetComponent(out FishMotor motor))
            {
                float speed = 1f;
                if (p == FishPassive.Herd)
                {
                    int near = 0;
                    foreach (var fp in FishPlayer.All)
                        if (fp != null && fp != me && !fp.IsSharkBody && !fp.IsOut && !fp.IsBeingEaten &&
                            (fp.transform.position - me.transform.position).sqrMagnitude <= 15f * 15f) near++;
                    if (near >= 2) speed = 1.1f;
                }
                motor.PassiveSpeed = speed;
                motor.PassiveBoost = p == FishPassive.Strong ? 1.08f : 1f;
            }
            if (p == FishPassive.Aware)
            {
                bool heard = false;
                foreach (var fp in FishPlayer.All)
                    if (fp != null && fp.IsSharkBody && !fp.IsOut && (fp.transform.position - me.transform.position).sqrMagnitude <= 20f * 20f) heard = true;
                string t = heard ? "AWARE  HEARD" : "AWARE  QUIET";
                if (_passive.text != t) { _passive.text = t; _tabPassive.text = t; }
            }
        }

        void Fill(FishSkill s, FishPassive p)
        {
            _shownSkill = s;
            _shownPassive = p;
            var d = FishSkills.DefOf(s);
            var pd = FishSkills.DefOf(p);
            _name.text = d.name;
            _passive.text = pd.name;
            _cardSkillName.text = d.name;
            _cardSkillLine.text = d.line + Uses(d);
            _cardPassiveName.text = pd.name;
            _cardPassiveLine.text = pd.line;
            if (_tabBlock != null)
            {
                _tabName.text = d.name;
                _tabLine.text = d.line + Uses(d);
                _tabPassive.text = pd.name;
                _tabPassiveLine.text = pd.line;
            }
            _lastStatus = "";
        }

        static string Uses(FishSkills.Def d) =>
            d.charges > 0 ? $". {d.charges} uses a round" : $". Every {Mathf.RoundToInt(d.cooldown)} s";

        // ---- the same small builders FishGuide uses ----

        static VisualElement Box(VisualElement parent, params string[] cls)
        {
            var v = new VisualElement();
            foreach (var c in cls) v.AddToClassList(c);
            parent.Add(v);
            return v;
        }

        static ReefSlab Slab(VisualElement parent, string name, params string[] cls)
        {
            var s = new ReefSlab { name = name };
            s.AddToClassList("slab");
            foreach (var c in cls) s.AddToClassList(c);
            parent.Add(s);
            return s;
        }

        static Label Text(VisualElement parent, string text, params string[] cls)
        {
            var l = new Label(text);
            foreach (var c in cls) l.AddToClassList(c);
            parent.Add(l);
            return l;
        }
    }
}
