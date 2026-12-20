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

        readonly ReefSlab _chip, _card, _dock;     // the chip is only for ghosts now; the living fish use the dock
        readonly Label _name, _status, _passive;
        readonly Label _cardSkillName, _cardSkillLine, _cardPassiveName, _cardPassiveLine;
        readonly SkillGlyph _glyph, _cardGlyph;
        readonly VisualElement _pips, _hud;
        /// <summary>Held open by the Tab panel: the card stays up while the panel is expanded.</summary>
        public bool Pinned;
        bool _wasReady = true;
        int _wasCharges = -1;
        float _bumpAt = -10f;
        // the dealt card: 0 = hidden, 1 = showing, 2 = shrinking into the dock
        int _cardState;
        float _cardOutAt;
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

            // The dock: low centre. The glyph is the skill, its ring is the cooldown, the pips are the charges.
            _hud = hud;
            _dock = Slab(hud, "skilldock", "fg-dock");
            _dock.Add(InputGlyphs.Tile(GameInput.FishSkillKey, InputSet.Fish, "fg-dock-key"));
            _glyph = new SkillGlyph(); _glyph.AddToClassList("fg-dock-glyph"); _dock.Add(_glyph);
            _pips = Box(_dock, "fg-dock-pips");

            // The card: dealt at the start of the round, then it shrinks into the dock.
            _card = Slab(hud, "skillcard", "fg-brief", "fg-skillcard");
            _cardGlyph = new SkillGlyph(); _cardGlyph.AddToClassList("fg-card-glyph"); _card.Add(_cardGlyph);
            _cardSkillName = Text(_card, "", "fg-skillcol-name", "xb");
            _cardSkillLine = Text(_card, "", "fg-skillcol-line");
            var prow = Box(_card, "fg-keys", "fg-card-passive");
            Text(prow, "PASSIVE", "fg-skillcol-tag", "cb");
            _cardPassiveName = Text(prow, "", "fg-skillcol-name", "fg-skillcol-name--passive", "fg-card-passive-name", "xb");
            _cardPassiveLine = Text(_card, "", "fg-skillcol-line", "fg-card-passive-line");
            var foot = Box(_card, "fg-keys", "fg-skillcard-foot");
            MatchHud.FillKeys(foot, "Only you can see this.  {fish_skill} Use it", "fg-keys-text");

            _dock.EnableInClassList("hidden", true);
            _chip.EnableInClassList("hidden", true);
            _card.EnableInClassList("hidden", true);
        }

        /// <summary>The chip while this fish is a ghost: the action Q uses (E cycles it) and the team's ghost pool.</summary>
        public void TickGhost(FishPlayer me, MatchManager m, bool free)
        {
            bool can = m != null && m.RoundRunning &&
                       (me.Outcome == PlayerOutcome.Eaten || me.Outcome == PlayerOutcome.Died);
            if (!can) { Hide(); return; }
            _card.EnableInClassList("hidden", true);
            _dock.EnableInClassList("hidden", true);
            _cardState = 0;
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
            _chip.EnableInClassList("hidden", true);
            _dock.EnableInClassList("hidden", true);
            _card.EnableInClassList("hidden", true);
            _cardState = 0;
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
            if (status != _lastStatus) { _status.text = status; _lastStatus = status; }
            _chip.EnableInClassList("hidden", true);

            // the dock
            float frac = !ready && !out_ && d.cooldown > 0.5f ? Mathf.Clamp01(left / d.cooldown) : 0f;
            _glyph.Set(mine, ready, out_, frac);
            int charges = FishSkills.Mine.charges;
            if (_wasCharges >= 0 && (ready != _wasReady || charges != _wasCharges)) _bumpAt = Time.unscaledTime;
            _wasReady = ready; _wasCharges = charges;
            float bump = Mathf.Clamp01(1f - (Time.unscaledTime - _bumpAt) / 0.3f);
            _glyph.style.scale = new Scale(Vector2.one * (1f + 0.25f * bump));
            for (int i = 0; i < _pips.childCount; i++) _pips[i].EnableInClassList("fg-pip--off", i >= charges);
            _dock.EnableInClassList("hidden", false);

            TickCard(free);
        }

        // The card is dealt in (a little late, a little crooked), waits to be read, then shrinks into the dock.
        void TickCard(bool free)
        {
            bool want = free && (Pinned || (!FishSkills.Mine.cardDone && Time.unscaledTime - FishSkills.Mine.dealtAt < CardSeconds));
            if (want && _cardState != 1)
            {
                if (_cardState == 0) _cardIn = Time.unscaledTime;
                _cardState = 1;
            }
            else if (!want && _cardState == 1) { _cardState = free ? 2 : 0; _cardOutAt = Time.unscaledTime; }

            if (_cardState == 0) { _card.EnableInClassList("hidden", true); return; }
            _card.EnableInClassList("hidden", false);

            // Slide and fade only: scaling or turning the painted plate resamples its texture and it shimmers.
            float ty = 0f, op = 1f;
            if (_cardState == 1)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - _cardIn) / 0.3f);
                float e = 1f - (1f - k) * (1f - k);
                ty = (1f - e) * 90f; op = e;
            }
            else
            {
                float k = Mathf.Clamp01((Time.unscaledTime - _cardOutAt) / 0.35f);
                float e = k * k;
                float hudH = _hud.resolvedStyle.height, cardH = _card.resolvedStyle.height;
                ty = ((hudH - 70f) - (hudH * 0.58f + cardH * 0.5f)) * e; op = 1f - e;
                if (k >= 1f) { _cardState = 0; _card.EnableInClassList("hidden", true); _bumpAt = Time.unscaledTime; return; }
            }
            _card.style.translate = new Translate(Length.Percent(-50f), ty);
            _card.style.opacity = op;
        }

        float _cardIn;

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
                if (_passive.text != t) _passive.text = t;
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
            _cardGlyph.Set(s, true, false, 0f);
            _pips.Clear();
            for (int i = 0; i < d.charges; i++) Box(_pips, "fg-pip");
            _wasCharges = -1;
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
