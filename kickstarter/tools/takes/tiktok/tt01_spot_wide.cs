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
// TikTok "spot the player" (formats #1, #2): the fish blends into the big school, then a locked wide camera
// holds on the school for 10 s. The player is one fish among hundreds; the edit reveals it at the end.
Calm();
Extend();
var s = BigSchool();
var from = s + new UnityEngine.Vector3(2f, 0f, -2f);
Put(from, s);
Feed();
var c = Rec("tt01_spot_wide", 11f, 0.8f);
c.hunt = true; c.throttle = 0.5f; c.boost = false; c.turnRate = 40f; c.blendAt = 0.05f;
LockCam(s + new UnityEngine.Vector3(-14f, -1.5f, -8f), s);
return "spot wide: school n=" + schoolSize + " at " + s.ToString("F0");
