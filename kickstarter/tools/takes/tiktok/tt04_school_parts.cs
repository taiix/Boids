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
// TikTok AI school (#25): SHARK role. The shark swims straight through the middle of the school with no lunge,
// seen from a locked side camera, so the viewer watches how the flock reacts. CHECK THE RESULT: keep it only if the
// school visibly moves around the shark; if it doesn't, drop hook "ai1" in hooks.csv.
Calm();
Extend();
var s = BigSchool();
var from = s + new UnityEngine.Vector3(-18f, 0f, 0f);
Put(from, s);
Feed();
var c = Rec("tt04_school_parts", 9f, 0.6f);
c.hunt = true; c.throttle = 0.6f; c.boost = false; c.lungeRange = 0f; c.turnRate = 10f;
LockCam(s + new UnityEngine.Vector3(0f, 1f, -17f), s);
return "school parts: n=" + schoolSize;
