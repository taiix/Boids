// Host: pick the big school, put the shark __DIST__ m off it at the same depth, facing it. Returns the fish spot.
Calm(); Extend(900);
var s = BigSchool();
var dir = new UnityEngine.Vector3(1f, 0f, 0.4f).normalized;
var sharkAt = s + dir * __DIST__f;
Put(sharkAt, s);
foreach (var conn in Mirror.NetworkServer.connections.Values)
{ var v = conn?.identity?.GetComponent<FishGame.FishVitals>(); if (v != null) { Set(v, "_hunger", Get(v, "maxHunger")); Set(v, "_health", Get(v, "maxHealth")); } }
return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F2} {1:F2} {2:F2} {3:F2} {4:F2} {5:F2} n={6}", s.x, s.y, s.z, sharkAt.x, sharkAt.y, sharkAt.z, schoolSize);
