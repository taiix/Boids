// Client: hide the fish in the school, camera looking away from the shark side (the client's copy of the shark is frozen).
var s = new UnityEngine.Vector3(__SX__f, __SY__f, __SZ__f);
var sharkAt = new UnityEngine.Vector3(__HX__f, __HY__f, __HZ__f);
var away = s + (s - sharkAt).normalized * 5f;
Put(s, away);
return "fish at " + s.ToString("F0");
