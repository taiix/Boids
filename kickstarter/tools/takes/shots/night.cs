Extend(); Feed(); HideUi(true);
if (FishGame.MatchManager.Instance.Event != FishGame.WorldEventKind.Nightfall) Event(FishGame.WorldEventKind.Nightfall);
UnityEngine.Vector3 sc = UnityEngine.Vector3.zero; foreach (var bm in BoidsManager.All) if (bm != null && bm.name == "_BoidsManager (1)") { var s = UnityEngine.Vector3.zero; int n = 0; foreach (var f in bm.allFish) if (f != null && f.activeInHierarchy) { s += f.transform.position; n++; } sc = s / n; }
var dir = UnityEngine.Quaternion.Euler(0f, __YAW__, 0f) * UnityEngine.Vector3.forward;
var shark = sc - dir * __D__; shark.y = UnityEngine.Mathf.Max(Ground(shark) + 3f, sc.y - 6f);
Freeze(false); Put(shark, sc); Freeze(true);
var cam = Cam(); RigCam();
return "school " + sc.ToString("F0") + " ground " + Ground(sc).ToString("F0");
