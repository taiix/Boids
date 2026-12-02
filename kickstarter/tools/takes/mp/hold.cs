// Keep the round going, events off, both players fed.
Calm(); Extend(900);
foreach (var conn in Mirror.NetworkServer.connections.Values)
{
    if (conn?.identity == null) continue;
    var v = conn.identity.GetComponent<FishGame.FishVitals>(); if (v == null) continue;
    Set(v, "_hunger", Get(v, "maxHunger")); Set(v, "_health", Get(v, "maxHealth"));
}
return "held";
