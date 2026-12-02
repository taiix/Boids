Extend(); Feed();
var cam = GameCam();
var dir = cam.transform.forward; dir.y = 0f; dir.Normalize();
var camP = cam.transform.position + dir * 6f; camP.y = Ground(camP) + 1.6f;
var look = camP + dir * 20f; look.y = camP.y + 2.2f;
FreeCam(camP, look, 62f);
var fish = camP + dir * 6f; fish.y = camP.y + 0.9f;
Freeze(false); Put(fish, fish + dir * 5f); Freeze(true);
return "ok " + camP.ToString("F1");
