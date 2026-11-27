using UnityEngine;

namespace SteamEngineer
{
    // Reusable room prefab. Place the socket transforms at the walkable floor edge.
    public class StageChunk : MonoBehaviour
    {
        public Transform entry;
        public Transform exit;
        public string entrySocket = "Ground";
        public string exitSocket = "Ground";
        [Min(0)] public int difficulty = 1;
        [Min(1)] public Vector2Int gridSize = new Vector2Int(12, 8);
        [Tooltip("Height of the flat main route floor surface in chunk-local units.")]
        public float routeFloorY;
        // Each entry is (start X cell, gap width in cells); the main route is at floor level.
        public Vector2Int[] routeGaps = System.Array.Empty<Vector2Int>();
        // Each entry is (X cell, step rise in cells) for authored route transitions.
        public Vector2Int[] routeSteps = System.Array.Empty<Vector2Int>();

        public bool IsValid => entry != null && exit != null;

        void OnDrawGizmosSelected()
        {
            if (entry != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(entry.position, 0.2f);
                Gizmos.DrawLine(entry.position, entry.position + Vector3.up * 0.8f);
            }
            if (exit != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawSphere(exit.position, 0.2f);
                Gizmos.DrawLine(exit.position, exit.position + Vector3.up * 0.8f);
            }
        }
    }
}
