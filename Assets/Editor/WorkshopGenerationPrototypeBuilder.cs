#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SteamEngineer.EditorTools
{
    public static class WorkshopGenerationPrototypeBuilder
    {
        const string Folder = "Assets/Prefabs/Stages/Generated";
        const string ProfilePath = "Assets/Data/Areas/WorkshopGenerationProfile.asset";
        const string WorkshopPath = "Assets/Data/Areas/Area_Workshop.asset";

        [MenuItem("Tools/TechTopia/Build Workshop Generation Prototype")]
        public static void Build()
        {
            var area = AssetDatabase.LoadAssetAtPath<AreaData>(WorkshopPath);
            var tile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Tiles/Square.asset");
            var goal = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Other/Goal.prefab");
            var enemy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/prototype/Enemy_Walker.prefab");
            var repair = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gimmicks/prototype/Machine_Repair.prefab");
            if (area == null || tile == null || goal == null || enemy == null || repair == null)
                throw new InvalidOperationException("Workshop area, Square tile, Goal, Walker, or repair machine prefab is missing.");

            EnsureFolder("Assets/Prefabs/Stages", "Generated");
            var walkerPart = BuildWrapperPart("WorkshopPart_Walker", enemy, StagePartKind.Enemy, Vector3.zero, new Vector2Int(1, 2), false);
            var repairPart = BuildWrapperPart("WorkshopPart_RepairMachine", repair, StagePartKind.Gimmick, new Vector3(0.5f, 0.5f, 0f), Vector2Int.one, true);
            var blockPart = BuildTilePart("WorkshopPart_Block", tile, StagePartKind.Obstacle, new[] { new Vector3Int(0, 0, 0) }, true);
            var platformPart = BuildTilePart("WorkshopPart_RaisedPlatform", tile, StagePartKind.Platform, new[]
            {
                new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 0), new Vector3Int(2, 0, 0)
            }, true);
            var wallPart = BuildTilePart("WorkshopPart_Wall", tile, StagePartKind.Wall, new[]
            {
                new Vector3Int(0, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, 2, 0)
            }, true);

            var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<StageGenerationProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            if (profile.groundSurfaceTile == null) profile.groundSurfaceTile = tile;
            if (profile.groundInteriorTile == null) profile.groundInteriorTile = tile;
            profile.groundInteriorDepth = 4;

            var start = BuildChunk("Workshop_Start", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Start, 0);
            var startB = BuildChunk("Workshop_Start_B", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Start, 1);
            var middleA = BuildChunk("Workshop_Middle_A", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Middle, 0);
            var middleB = BuildChunk("Workshop_Middle_B", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Middle, 1);
            var middleC = BuildChunk("Workshop_Middle_C", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Middle, 2);
            var middleD = BuildChunk("Workshop_Middle_D", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Middle, 3);
            var middleE = BuildChunk("Workshop_Middle_E", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Middle, 4);
            var middleF = BuildChunk("Workshop_Middle_F", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.Middle, 5);
            var end = BuildChunk("Workshop_End", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.End, 0);
            var endB = BuildChunk("Workshop_End_B", profile.groundSurfaceTile, profile.groundInteriorTile, profile.groundInteriorDepth, goal, ChunkKind.End, 1);
            profile.startChunks = new[] { start.GetComponent<StageChunk>(), startB.GetComponent<StageChunk>() };
            profile.middleChunks = new[]
            {
                middleA.GetComponent<StageChunk>(), middleB.GetComponent<StageChunk>(), middleC.GetComponent<StageChunk>(),
                middleD.GetComponent<StageChunk>(), middleE.GetComponent<StageChunk>(), middleF.GetComponent<StageChunk>()
            };
            profile.endChunks = new[] { end.GetComponent<StageChunk>(), endB.GetComponent<StageChunk>() };
            profile.parts = new[]
            {
                walkerPart.GetComponent<StagePart>(), repairPart.GetComponent<StagePart>(), blockPart.GetComponent<StagePart>(),
                platformPart.GetComponent<StagePart>(), wallPart.GetComponent<StagePart>()
            };
            profile.boundaryWallTile = tile;
            profile.maxBasicJumpRise = 2f;
            profile.maxBasicJumpGap = 4f;
            profile.basicPlayerBodyHeight = 1.4f;
            profile.minMiddleChunks = 2;
            profile.maxMiddleChunks = 3;
            profile.avoidRepeatingChunks = true;
            area.generatedStages = profile;
            EditorUtility.SetDirty(profile);
            EditorUtility.SetDirty(area);
            AssetDatabase.SaveAssets();
            if (!StageChunkValidationTool.ValidateWorkshopCatalog(profile))
                throw new InvalidOperationException("Generated Workshop chunk catalog failed validation. See StageChunkCheck logs.");
            Debug.Log("[ステージ生成] Workshop 10 chunk prefabs (2 start, 6 middle, 2 end), modular parts and profile created.");
        }

        enum ChunkKind { Start, Middle, End }

        static Vector2Int[] GetRouteGaps(ChunkKind kind, int layout)
        {
            if (kind == ChunkKind.Start && layout == 1) return new[] { new Vector2Int(8, 1) };
            if (kind == ChunkKind.End && layout == 1) return new[] { new Vector2Int(4, 1) };
            if (kind != ChunkKind.Middle) return Array.Empty<Vector2Int>();
            switch (layout)
            {
                case 1: return new[] { new Vector2Int(5, 2) };
                case 3: return new[] { new Vector2Int(2, 2) };
                case 4: return new[] { new Vector2Int(7, 2) };
                case 5: return new[] { new Vector2Int(3, 1), new Vector2Int(8, 1) };
                default: return Array.Empty<Vector2Int>();
            }
        }

        static bool IsGap(Vector2Int[] gaps, int x)
        {
            foreach (var gap in gaps)
                if (x >= gap.x && x < gap.x + gap.y) return true;
            return false;
        }

        static GameObject BuildChunk(string name, TileBase surfaceTile, TileBase interiorTile, int interiorDepth,
            GameObject goalPrefab, ChunkKind kind, int layout)
        {
            string path = $"{Folder}/{name}.prefab";
            var root = new GameObject(name);
            try
            {
                var chunk = root.AddComponent<StageChunk>();
                chunk.entry = Marker(root.transform, "Entry", new Vector3(0f, 0f, 0f));
                chunk.exit = Marker(root.transform, "Exit", new Vector3(12f, 0f, 0f));
                chunk.entrySocket = "Ground";
                chunk.exitSocket = "Ground";
                chunk.difficulty = layout;

                var gridRoot = new GameObject("Grid", typeof(Grid));
                gridRoot.transform.SetParent(root.transform, false);
                var ground = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer));
                ground.layer = 6; // Existing PlayerController groundMask targets the Ground layer.
                ground.transform.SetParent(gridRoot.transform, false);
                var map = ground.GetComponent<Tilemap>();
                map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
                var renderer = ground.GetComponent<TilemapRenderer>();
                renderer.sortingOrder = 0;

                var interior = new GameObject("GroundInterior", typeof(Tilemap), typeof(TilemapRenderer));
                interior.layer = 6;
                interior.transform.SetParent(gridRoot.transform, false);
                var interiorMap = interior.GetComponent<Tilemap>();
                interiorMap.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
                interior.GetComponent<TilemapRenderer>().sortingOrder = 0;

                // Keep the underground fill solid as well as visible. Its separate
                // static composite follows the same gap pattern as the surface.
                var interiorBody = interior.AddComponent<Rigidbody2D>();
                interiorBody.bodyType = RigidbodyType2D.Static;
                var interiorTileCollider = interior.AddComponent<TilemapCollider2D>();
                var interiorComposite = interior.AddComponent<CompositeCollider2D>();
                interiorTileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
                interiorComposite.geometryType = CompositeCollider2D.GeometryType.Outlines;

                var body = ground.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Static;
                var tileCollider = ground.AddComponent<TilemapCollider2D>();
                var composite = ground.AddComponent<CompositeCollider2D>();
                tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
                composite.geometryType = CompositeCollider2D.GeometryType.Outlines;

                var gaps = GetRouteGaps(kind, layout);
                chunk.routeGaps = gaps;
                for (int x = 0; x < 12; x++)
                {
                    if (IsGap(gaps, x)) continue;
                    map.SetTile(new Vector3Int(x, -1, 0), surfaceTile);
                    for (int depth = 1; depth <= interiorDepth; depth++)
                        interiorMap.SetTile(new Vector3Int(x, -1 - depth, 0), interiorTile);
                }
                if (kind == ChunkKind.Start)
                    Marker(root.transform, "PlayerSpawn", new Vector3(layout == 0 ? 1.5f : 2.5f, 1f, 0f));
                if (kind == ChunkKind.End)
                {
                    var goal = (GameObject)PrefabUtility.InstantiatePrefab(goalPrefab);
                    goal.transform.SetParent(root.transform, false);
                    goal.transform.localPosition = new Vector3(layout == 0 ? 10.5f : 9.5f, 3f, 0f);
                }
                if (kind == ChunkKind.Middle)
                {
                    PartSocket(root.transform, "EnemySocket", StagePartKind.Enemy, new Vector3(8f, 1f, 0f), true, 1f);
                    if (layout == 0)
                    {
                        PartSocket(root.transform, "PlatformSocket", StagePartKind.Platform, new Vector3(4f, 0f, 0f), false, 0.65f);
                        PartSocket(root.transform, "ObstacleSocket", StagePartKind.Obstacle, new Vector3(9f, 0f, 0f), false, 0.6f);
                        PartSocket(root.transform, "WallSocket", StagePartKind.Wall, new Vector3(2f, 4f, 0f), false, 0.75f);
                    }
                    else if (layout == 1)
                        PartSocket(root.transform, "ObstacleSocket", StagePartKind.Obstacle, new Vector3(3f, 0f, 0f), false, 0.5f);
                    else if (layout == 2)
                    {
                        PartSocket(root.transform, "PlatformSocket", StagePartKind.Platform, new Vector3(3f, 0f, 0f), false, 0.7f);
                        PartSocket(root.transform, "GimmickSocket", StagePartKind.Gimmick, new Vector3(5f, 0f, 0f), false, 0.55f);
                        PartSocket(root.transform, "ObstacleSocket", StagePartKind.Obstacle, new Vector3(10f, 0f, 0f), false, 0.45f);
                    }
                    else if (layout == 4)
                        PartSocket(root.transform, "GimmickSocket", StagePartKind.Gimmick, new Vector3(5f, 0f, 0f), false, 0.45f);
                    else if (layout == 5)
                        PartSocket(root.transform, "WallSocket", StagePartKind.Wall, new Vector3(2f, 4f, 0f), false, 0.45f);
                }

                var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (saved == null) throw new InvalidOperationException("Failed to save room prefab: " + path);
                return saved;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static GameObject BuildWrapperPart(string name, GameObject source, StagePartKind kind, Vector3 childOffset, Vector2Int footprint, bool blocksMainRoute)
        {
            var root = new GameObject(name);
            try
            {
                var part = root.AddComponent<StagePart>();
                part.kind = kind;
                part.footprintSize = footprint;
                part.blocksMainRoute = blocksMainRoute;
                var child = (GameObject)PrefabUtility.InstantiatePrefab(source);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = childOffset;
                child.transform.localRotation = Quaternion.identity;
                child.transform.localScale = Vector3.one;
                var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{name}.prefab");
                if (saved == null) throw new InvalidOperationException("Failed to save part prefab: " + name);
                return saved;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static GameObject BuildTilePart(string name, TileBase tile, StagePartKind kind, Vector3Int[] cells, bool blocksMainRoute)
        {
            var root = new GameObject(name);
            try
            {
                var part = root.AddComponent<StagePart>();
                part.kind = kind;
                part.blocksMainRoute = blocksMainRoute;
                int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
                foreach (var cell in cells)
                {
                    minX = Mathf.Min(minX, cell.x); minY = Mathf.Min(minY, cell.y);
                    maxX = Mathf.Max(maxX, cell.x); maxY = Mathf.Max(maxY, cell.y);
                }
                part.footprintSize = new Vector2Int(maxX - minX + 1, maxY - minY + 1);
                var gridRoot = new GameObject("Grid", typeof(Grid));
                gridRoot.transform.SetParent(root.transform, false);
                var ground = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer));
                ground.layer = 6;
                ground.transform.SetParent(gridRoot.transform, false);
                var map = ground.GetComponent<Tilemap>();
                map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
                foreach (var cell in cells) map.SetTile(cell, tile);
                ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
                var tileCollider = ground.AddComponent<TilemapCollider2D>();
                ground.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Outlines;
                tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
                var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{name}.prefab");
                if (saved == null) throw new InvalidOperationException("Failed to save part prefab: " + name);
                return saved;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static void PartSocket(Transform parent, string name, StagePartKind kind, Vector3 position, bool required, float chance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var socket = go.AddComponent<StagePartSocket>();
            socket.kind = kind; socket.required = required; socket.spawnChance = chance;
        }

        static Transform Marker(Transform parent, string name, Vector3 position)
        {
            var marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = position;
            return marker.transform;
        }

        static void EnsureFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
