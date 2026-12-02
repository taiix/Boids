Extend(); Feed();
var c = new UnityEngine.Vector3(__CX__, __CY__, __CZ__);
var fwd = UnityEngine.Quaternion.Euler(0f, __ROT__, 0f) * UnityEngine.Vector3.forward * __SIDE__;
var camP = c + fwd * 26f; camP.y = UnityEngine.Mathf.Max(Ground(camP) + 3f, c.y - 2f);
FreeCam(camP, c, 60f);
var fish = c + fwd * 14f; fish.y = camP.y + 0.5f;
Freeze(false); Put(fish, c); Freeze(true);
return "ok";
