var sb = new System.Text.StringBuilder();
var me = Me(); sb.Append("me " + me.transform.position.ToString("F0") + " species=" + Get(me, "Species") + "\n");
string[] keys = { "Rock", "Formation", "Arch", "Kelp", "Coral", "Turtle", "Trash", "Station", "Net", "Leak", "Hole", "Ammonite", "Reef" };
var counts = new System.Collections.Generic.Dictionary<string,int>();
foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.Transform>(UnityEngine.FindObjectsInactive.Exclude))
{
    if (t.parent != null && t.parent.name.Contains(t.name.Split(' ')[0])) continue;
    foreach (var k in keys)
        if (t.name.Contains(k)) {
            counts.TryGetValue(k, out var n); counts[k] = n + 1;
            if (n < 6 && (t.parent == null || !t.parent.name.Contains(k))) sb.Append(k + ": " + t.name + " @" + t.position.ToString("F0") + " parent=" + (t.parent ? t.parent.name : "-") + "\n");
            break;
        }
}
foreach (var kv in counts) sb.Append(kv.Key + "=" + kv.Value + " ");
return sb.ToString();
