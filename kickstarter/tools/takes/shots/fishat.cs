Extend(); Feed();
var cam = GameCam();
var ray = cam.ViewportPointToRay(new UnityEngine.Vector3(__VX__, __VY__, 0f));
var fish = ray.GetPoint(__FD__);
var d = cam.transform.forward; d.y = 0f;
Freeze(false); Put(fish, fish + d.normalized * __FACE__); Freeze(true);
var oc = Cam(); if (oc != null) oc.enabled = false;
return "fish " + fish.ToString("F1");
