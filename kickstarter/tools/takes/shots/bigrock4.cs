var cam = GameCam();
var ray = cam.ViewportPointToRay(new UnityEngine.Vector3(0.415f, 0.40f, 0f));
var camP = cam.transform.position;
// Step back along the new line a little and raise for a slightly downward view, like the original.
var dir = ray.direction; dir.y = 0.06f; dir.Normalize();
camP -= dir * 2f; camP.y += 0.3f;
FreeCam(camP, camP + dir * 20f, 60f);
var fish = camP + dir * 9.5f + UnityEngine.Vector3.up * 0.2f;
Freeze(false); Put(fish, fish + dir * 5f); Freeze(true);
return "ok";
