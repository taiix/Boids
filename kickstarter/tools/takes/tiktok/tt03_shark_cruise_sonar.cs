// TikTok shark POV (#5, #7): needs the SHARK role, so run t_swap.cs first. The shark cruises at the school,
// pings sonar at 1.2 s, and the camera swings from behind to its flank. No lunge: this is the "sizing it up" shot.
Calm();
Extend();
var s = BigSchool();
var from = s + new UnityEngine.Vector3(-16f, 1.5f, -14f);
Put(from, s);
Feed();
var c = Rec("tt03_shark_cruise_sonar", 10f, 0.6f);
c.hunt = true; c.throttle = 0.45f; c.boost = false; c.lungeRange = 0f; c.turnRate = 25f; c.sonarAt = 1.2f;
c.freeYawFrom = 0f; c.freeYawTo = -70f; c.freePitch = 5f;
return "shark cruise from " + from.ToString("F0") + " n=" + schoolSize;
