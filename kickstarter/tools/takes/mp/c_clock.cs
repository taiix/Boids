// Client: match the host's extended clock so the fish HUD doesn't show a red, nearly-out timer.
var M = FishGame.MatchManager.Instance;
var f = typeof(FishGame.MatchManager).GetField("_roundEndTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
f.SetValue(M, FishGame.MatchManager.Now + 400.0);
return "client left=" + M.RemainingSeconds.ToString("0");
