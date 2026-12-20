// Fish: swims slowly up to a tangled turtle (the rescue task), so its rope prompt shows.
Calm();
UnityEngine.Transform best = null; float bd = float.MaxValue;
var me0 = Me().transform.position;
foreach (var sw in UnityEngine.Object.FindObjectsByType<FishGame.TurtleSwimmer>(UnityEngine.FindObjectsSortMode.None))
    if (sw.name.StartsWith("TangledTurtle") && (sw.transform.position - me0).sqrMagnitude < bd) { bd = (sw.transform.position - me0).sqrMagnitude; best = sw.transform; }
if (best == null) return "no tangled turtle";
var t = best.position;
// Approach from the open side: away from the nearest school so the turtle isn't hidden behind fish.
var away = t - School(t); away.y = 0f; if (away.sqrMagnitude < 0.01f) away = UnityEngine.Vector3.forward; away.Normalize();
var side = UnityEngine.Vector3.Cross(UnityEngine.Vector3.up, away);
var from = t + away * 5.5f + side * 1.2f + UnityEngine.Vector3.up * 1.4f;
Put(from, t);
Feed();
Set(Cam(), "distance", 3f); Set(Cam(), "height", 0.9f);
var c = Rec("v6_37_fish_turtle", 6f, 0.8f);
c.goal = t + UnityEngine.Vector3.up * 1.0f; c.throttle = 0.22f; c.turnRate = 40f;
return "tangled turtle at " + t.ToString("F0") + " from " + from.ToString("F0");

