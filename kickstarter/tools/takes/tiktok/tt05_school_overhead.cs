// ---- locked camera helpers for the TikTok takes (append after prelude.cs) ----
UnityEngine.Camera GameCamTT()
{
    var oc = Cam();
    if (oc != null)
    {
        var cm = oc.GetComponent<UnityEngine.Camera>();
        if (cm == null) cm = oc.GetComponentInChildren<UnityEngine.Camera>();
        if (cm != null) return cm;
    }
    return UnityEngine.Camera.main;
}
// Take the game camera off the orbit rig and hold it at pos, looking at look. Run tt_rig.cs afterwards.
void LockCam(UnityEngine.Vector3 pos, UnityEngine.Vector3 look)
{
    var oc = Cam(); if (oc != null) oc.enabled = false;
    var cam = GameCamTT();
    cam.transform.SetPositionAndRotation(pos, UnityEngine.Quaternion.LookRotation(look - pos, UnityEngine.Vector3.up));
}
// TikTok overhead (#13): SHARK role. A locked camera 20 m above the school looks straight down while the shark
// hunts through it with sonar and a lunge.
Calm();
Extend();
var s = BigSchool();
var from = s + new UnityEngine.Vector3(-15f, 0f, -6f);
Put(from, s);
Feed();
var c = Rec("tt05_school_overhead", 10f, 0.6f);
c.hunt = true; c.throttle = 0.8f; c.boost = false; c.lungeRange = 8f; c.turnRate = 60f; c.sonarAt = 1.5f;
LockCam(s + new UnityEngine.Vector3(0.5f, 20f, 0.5f), s);
return "overhead: n=" + schoolSize;
