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
        [Header("Main Route Environment Limits")]
        [Tooltip("Generated stages only: cap ambient forces and give required cloud platforms this minimum lifetime.")]
        public bool limitMainRouteEnvironment;
        [Tooltip("Maximum horizontal wind velocity added to the player's movement.")]
        [Min(0f)] public float maxMainRouteWindPush = 1.5f;
        [Tooltip("Maximum vertical wind acceleration for a required route.")]
        [Min(0f)] public float maxMainRouteVerticalWindAcceleration = 4.4f;
        [Tooltip("Maximum upward vertical velocity given by an updraft.")]
        [Min(0f)] public float maxMainRouteWindRiseSpeed = 2f;
        [Tooltip("Required-route CloudPlatform stayTime is raised to at least this value.")]
        [Min(0f)] public float minMainRouteCloudStayTime = 1.2f;
        [Min(0.1f)] public float maxBasicJumpRise = 2f;
        [Min(0.1f)] public float maxBasicJumpGap = 4f;
        [Min(0.1f)] public float basicPlayerBodyHeight = 1.4f;
        [Min(0)] public int minMiddleChunks = 2;
        [Min(0)] public int maxMiddleChunks = 4;
        public bool avoidRepeatingChunks = true;
    }
}
