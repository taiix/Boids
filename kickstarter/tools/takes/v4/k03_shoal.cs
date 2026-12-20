// Fish uses its Shoal skill (Q) and an ink cloud blooms around it. Staged in the open reef at mid-depth.
Calm(); Extend(); Feed();
var me = Me();
me.ServerSkill = FishGame.FishSkill.Shoal; me.ServerSkillCharges = 3; me.ServerSkillReadyAt = 0f;
FishGame.FishSkills.OnDealt(FishGame.FishSkill.Shoal, FishGame.FishPassive.Herd, 3); FishGame.FishSkills.Mine.cardDone = true;
var s = BigSchool();
var from = s + new UnityEngine.Vector3(60f, 4f, -60f);
Put(from, s);
var c = Rec("v4_03_shoal", 8f, 0.6f);
c.hunt = false; c.throttle = 0.3f; c.boost = false; c.turnRate = 30f; c.freeYawFrom = 0f; c.freeYawTo = 120f; c.freePitch = 6f;
double t0 = UnityEditor.EditorApplication.timeSinceStartup; bool fired = false;
UnityEditor.EditorApplication.CallbackFunction cb = null;
cb = () => { if (!fired && UnityEditor.EditorApplication.timeSinceStartup - t0 > 1.5) { fired = true; FishGame.FishSkills.Request(Me()); UnityEditor.EditorApplication.update -= cb; } };
UnityEditor.EditorApplication.update += cb;
return "shoal take from " + from.ToString("F0");
