using UnityEngine;
using UnityEngine.Tilemaps;

namespace SteamEngineer
{
    [CreateAssetMenu(menuName = "SteamEngineer/Stage Generation Profile")]
    public class StageGenerationProfile : ScriptableObject
    {
        public StageChunk[] startChunks;
        public StageChunk[] middleChunks;
        public StageChunk[] endChunks;
        public StagePart[] parts;
        public TileBase groundSurfaceTile;
        public TileBase groundInteriorTile;
        [Tooltip("Interior tile rows below each walkable surface. Project rule: 4 cells.")]
        [Min(0)] public int groundInteriorDepth = 4;
        public TileBase boundaryWallTile;
        [Min(0.1f)] public float maxBasicJumpRise = 2f;
        [Min(0.1f)] public float maxBasicJumpGap = 4f;
        [Min(0.1f)] public float basicPlayerBodyHeight = 1.4f;
        [Min(0)] public int minMiddleChunks = 2;
        [Min(0)] public int maxMiddleChunks = 4;
        public bool avoidRepeatingChunks = true;
    }
}
