using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// What the chase pillars are built from. One asset at Resources/Reef/ReefPieces; swap any of it in its Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Reef Run/Reef Pieces", fileName = "ReefPieces")]
    public class ReefPieces : ScriptableObject
    {
        [Tooltip("Rocks stood on end for the pillar's body (their longest side becomes the height). Closed meshes only: standing on end turns the underside to the side.")]
        public GameObject[] columns;
        [Tooltip("Height of a pillar's body in metres (before each pillar's own size).")]
        public Vector2 columnHeight = new Vector2(11f, 15f);
        [Tooltip("Chunky rocks set on top, so it doesn't end in a flat stump.")]
        public GameObject[] caps;
        [Tooltip("Caves (ReefCaveBuilder): big rocks for the walls either side of a passage, and heaped on top.")]
        public GameObject[] caveWalls;
        [Tooltip("Caves: slab-ish rocks laid across a passage for its roof, and heaped on it. Closed meshes only: these are seen from below (rock_large/rock_medium/rocks_small have no underside).")]
        public GameObject[] caveRoofs;
        [Tooltip("How wide and tall a cave passage is (metres): the shark is ~1 m thick and needs room to turn.")]
        public Vector2 caveBore = new Vector2(6.5f, 6.5f);
        [Tooltip("Small rocks round the foot.")]
        public GameObject[] rubble;
        [Tooltip("How many rubble rocks round each foot.")]
        public Vector2Int rubbleCount = new Vector2Int(2, 4);
        [Tooltip("How far each pillar sinks into the sand (metres), so no edge hangs over a dip.")]
        public float sink = 1.2f;
        [Tooltip("Layer for the colliders (3 = Terrain: fish can't swim through, and they block the shark's sight).")]
        public int layer = 3;
    }
}
