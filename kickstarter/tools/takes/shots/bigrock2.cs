Calm(); Extend(); Feed(); HideUi(false);
var c = new UnityEngine.Vector3(-115f, -49f, -448f);
float side = __SIDE__;
var fwd = UnityEngine.Quaternion.Euler(0f, 20f, 0f) * UnityEngine.Vector3.forward * side;
var camP = c + fwd * 30f; camP.y = Ground(camP) + 3.5f;
var fish = c + fwd * 18f; fish.y = camP.y + 1.2f;
Put(fish, c); Freeze(true);
FreeCam(camP, new UnityEngine.Vector3(c.x, c.y - 1f, c.z), 60f);
return "cam " + camP.ToString("F1");
