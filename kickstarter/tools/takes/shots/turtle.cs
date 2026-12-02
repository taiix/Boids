Extend(); Feed(); HideUi(true);
var list = new System.Collections.Generic.List<UnityEngine.Transform>();
foreach (var sw in UnityEngine.Object.FindObjectsByType<FishGame.TurtleSwimmer>(UnityEngine.FindObjectsSortMode.None))
    if (sw.name.StartsWith("TangledTurtle")) list.Add(sw.transform);
list.Sort((a, b) => a.position.x.CompareTo(b.position.x));
var t = list[__IDX__].position;
var dir = UnityEngine.Quaternion.Euler(0f, __YAW__, 0f) * UnityEngine.Vector3.forward;
var camP = t + dir * __D__; camP.y = Ground(camP) + __H__;
var look = t; look.y = Ground(t) + 0.3f;
FreeCam(camP, look, 58f);
var cam = GameCam();
var fish = cam.ViewportPointToRay(new UnityEngine.Vector3(0.40f, 0.40f, 0f)).GetPoint(__FD__);
var to = t - fish; to.y = 0f;
Freeze(false); Put(fish, fish + to.normalized); Freeze(true);
return "turtles " + list.Count + " at " + t.ToString("F0");
