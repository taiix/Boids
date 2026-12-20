// Fish swims through the centre cave of the procedural reef (longest ReefCave passage).
Calm(); Extend(); Feed();
FishGame.ReefCave best = null; float bl = 0f;
foreach (var rc in FishGame.ReefCave.All) { if (rc.line.Count < 2) continue; float l = (rc.line[0].at - rc.line[rc.line.Count-1].at).magnitude; if (l > bl) { bl = l; best = rc; } }
if (best == null) return "no cave";
var a = best.line[0].at; var z = best.line[best.line.Count-1].at;
var dir = (z - a); dir.y = 0; dir.Normalize();
var from = a - dir * 22f; from.y = a.y + 3f;
Put(from, a);
var c = Rec("v4_02_cave", 9f, 0.6f);
c.hunt = false; c.goal = z; c.throttle = 0.45f; c.boost = false; c.turnRate = 40f;
return "cave len=" + bl.ToString("F0") + " pts=" + best.line.Count + " from " + from.ToString("F0") + " to " + z.ToString("F0");
