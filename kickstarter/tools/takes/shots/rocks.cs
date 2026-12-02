var me = Me(); me.Species = 1; FishGame.FishSpecies.ApplyToPlayer(me.transform, 0);
var sb = new System.Text.StringBuilder();
foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.Transform>(UnityEngine.FindObjectsInactive.Exclude))
    if (t.name.StartsWith("Rock Formation") || t.name.StartsWith("Reef ") || t.name.StartsWith("Forest") || t.name == "SeaRift")
    {
        var b = new UnityEngine.Bounds(t.position, UnityEngine.Vector3.zero);
        foreach (var r in t.GetComponentsInChildren<UnityEngine.Renderer>()) b.Encapsulate(r.bounds);
        sb.Append(t.name + " pos" + t.position.ToString("F0") + " c" + b.center.ToString("F0") + " size" + b.size.ToString("F0") + " rot" + t.eulerAngles.y.ToString("F0") + "\n");
    }
return sb.ToString();
