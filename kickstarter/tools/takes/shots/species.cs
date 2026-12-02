var lib = FishGame.FishSpecies.Instance; var sb = new System.Text.StringBuilder();
for (int i = 0; i < 12; i++) { var s = lib.Get(i); if (s == null) break; sb.Append(i + "=" + Get(s, "name") + "/" + Get(s, "displayName") + " "); }
return sb.ToString() + " cam=" + GameCam().name + " fov=" + GameCam().fieldOfView;
