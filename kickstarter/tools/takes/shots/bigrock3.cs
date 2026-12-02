Calm(); Extend(); Feed(); HideUi(false);
var c = new UnityEngine.Vector3(-115f, -49f, -448f);
var fwd = UnityEngine.Quaternion.Euler(0f, 20f, 0f) * UnityEngine.Vector3.back;
var camP = c + fwd * __D__; camP.y = UnityEngine.Mathf.Max(Ground(camP) + 2.5f, c.y - 3f);
var fish = c + fwd * (__D__ - 6.5f); fish.y = camP.y + 0.6f;
Put(fish, c); Freeze(true);
FreeCam(camP, new UnityEngine.Vector3(c.x, c.y + 1f, c.z), 60f);
return "cam " + camP.ToString("F1") + " ground " + Ground(camP).ToString("F1");
