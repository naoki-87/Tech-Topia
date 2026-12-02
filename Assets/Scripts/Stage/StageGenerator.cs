using System.Collections.Generic;
using SystemRandom = System.Random;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SteamEngineer
{
    public sealed class StageGenerationReport
    {
        public readonly List<string> chunkNames = new List<string>();
        public readonly List<string> skippedSockets = new List<string>();
        public int enemyCount;
        public int gimmickCount;
        public int platformCount;
        public int obstacleCount;
        public int wallCount;
        public int optionalRewardRouteCount;
        public string failureReason;
        public Transform playerSpawn;

        public bool Succeeded => string.IsNullOrEmpty(failureReason);
    }

    public static class StageGenerator
    {
        public static GameObject TryGenerate(StageGenerationProfile profile, int seed, out StageGenerationReport report)
        {
            return TryGenerateInternal(profile, seed, out report, false);
        }

        // Used only by the independent Collider/Physics2D audit. Keeps seeded room and part
        // selection, but bypasses the generator's tilemap-based reachability rejection rules.
        public static GameObject TryGenerateForPhysicsAudit(StageGenerationProfile profile, int seed, out StageGenerationReport report)
        {
            return TryGenerateInternal(profile, seed, out report, true);
        }

        static GameObject TryGenerateInternal(StageGenerationProfile profile, int seed, out StageGenerationReport report,
            bool bypassRouteValidation)
        {
            report = new StageGenerationReport();
            if (profile == null || profile.startChunks == null || profile.middleChunks == null || profile.endChunks == null)
                return Fail(report, "PROFILE_INVALID");
            if (profile.minMiddleChunks < 0 || profile.maxMiddleChunks < profile.minMiddleChunks)
                return Fail(report, "MIDDLE_COUNT_INVALID");

            var random = new SystemRandom(seed);
            var selected = new List<StageChunk>();
            var used = new HashSet<StageChunk>();
            var first = Pick(profile.startChunks, null, used, random);
            if (first == null) return Fail(report, "START_CHUNK_UNAVAILABLE");
            selected.Add(first); used.Add(first); report.chunkNames.Add(first.name);
            string socket = first.exitSocket;

            int count = random.Next(profile.minMiddleChunks, profile.maxMiddleChunks + 1);
            for (int i = 0; i < count; i++)
            {
                var chunk = Pick(profile.middleChunks, socket, profile.avoidRepeatingChunks ? used : null, random);
                if (chunk == null) return Fail(report, "MIDDLE_CHUNK_UNAVAILABLE");
                selected.Add(chunk); used.Add(chunk); socket = chunk.exitSocket; report.chunkNames.Add(chunk.name);
            }

            var last = Pick(profile.endChunks, socket, used, random);
            if (last == null) return Fail(report, "END_CHUNK_UNAVAILABLE");
            selected.Add(last);
            report.chunkNames.Add(last.name);

            var root = new GameObject("GeneratedStage");
            var instanceChunks = new List<StageChunk>(selected.Count);
            Vector3 cursor = Vector3.zero;
            float leftEdge = float.MaxValue;
            float rightEdge = float.MinValue;
            for (int i = 0; i < selected.Count; i++)
            {
                var source = selected[i];
                var instance = Object.Instantiate(source.gameObject, root.transform, false);
                var chunk = instance.GetComponent<StageChunk>();
                if (chunk == null || !chunk.IsValid)
                {
                    DiscardGeneratedRoot(root);
                    return Fail(report, "CHUNK_SOCKET_INVALID");
                }
                instanceChunks.Add(chunk);
                instance.transform.position += cursor - chunk.entry.position;
                leftEdge = Mathf.Min(leftEdge, chunk.entry.position.x);
                cursor = chunk.exit.position;
                rightEdge = Mathf.Max(rightEdge, chunk.exit.position.x);
                if (i == 0) report.playerSpawn = FindNamedTransform(instance.transform, "PlayerSpawn");
            }

            int spawnCount = CountNamedTransforms(root.transform, "PlayerSpawn");
            int goalCount = root.GetComponentsInChildren<StageGoal>(true).Length;
            if (report.playerSpawn == null || spawnCount != 1 || goalCount != 1)
            {
                DiscardGeneratedRoot(root);
                return Fail(report, "SPAWN_OR_GOAL_COUNT_INVALID");
            }
            if (!ValidateRouteDefinitions(root, report))
            {
                DiscardGeneratedRoot(root);
                return null;
            }
            string routeFailure = bypassRouteValidation ? null :
                ValidateStartAndGoalBasicRoute(instanceChunks[0], instanceChunks[instanceChunks.Count - 1], profile);
            if (routeFailure != null)
            {
                DiscardGeneratedRoot(root);
                return Fail(report, routeFailure);
            }
            if (!PlaceParts(root, profile, report, instanceChunks, bypassRouteValidation, random))
            {
                DiscardGeneratedRoot(root);
                return null;
            }

            ApplyMainRouteEnvironmentLimits(root, profile);
            if (!AddStageBounds(root, profile, report, leftEdge, rightEdge))
            {
                DiscardGeneratedRoot(root);
                return null;
            }
            CountParts(root, report);
            return root;
        }

        static bool ValidateRouteDefinitions(GameObject root, StageGenerationReport report)
        {
            foreach (var route in root.GetComponentsInChildren<StageRouteDefinition>(true))
            {
                if (!route.IsValid(out string reason))
                {
                    report.failureReason = reason;
                    return false;
                }
                if (route.routeType == StageRouteType.OptionalRewardRoute)
                {
                    if (route.entry == route.transform || route.exit == route.transform ||
                        !route.entry.IsChildOf(route.transform) || !route.exit.IsChildOf(route.transform))
                    { report.failureReason = "OPTIONAL_ROUTE_CONNECTOR_OUTSIDE_SECTION"; return false; }
                    report.optionalRewardRouteCount++;
                }
            }
            return true;
        }

        static void ApplyMainRouteEnvironmentLimits(GameObject root, StageGenerationProfile profile)
        {
            if (profile == null || !profile.limitMainRouteEnvironment) return;
            foreach (var wind in root.GetComponentsInChildren<AirCurrent>(true))
            {
                var route = wind.GetComponentInParent<StageRouteDefinition>();
                if (route != null && route.routeType == StageRouteType.OptionalRewardRoute) continue;
                wind.ApplyRouteLimits(profile.maxMainRouteWindPush, profile.maxMainRouteVerticalWindAcceleration, profile.maxMainRouteWindRiseSpeed);
            }
            foreach (var cloud in root.GetComponentsInChildren<CloudPlatform>(true))
            {
                var route = cloud.GetComponentInParent<StageRouteDefinition>();
                if (route != null && route.routeType == StageRouteType.OptionalRewardRoute) continue;
                cloud.EnsureMinimumStayTime(profile.minMainRouteCloudStayTime);
            }
        }

        static StageChunk Pick(StageChunk[] choices, string requiredEntry, HashSet<StageChunk> excluded, SystemRandom random)
        {
            if (choices == null || choices.Length == 0) return null;
            var valid = new List<StageChunk>();
            foreach (var c in choices)
            {
                if (c == null || !c.IsValid || (excluded != null && excluded.Contains(c))) continue;
                if (requiredEntry != null && c.entrySocket != requiredEntry) continue;
                valid.Add(c);
            }
            return valid.Count == 0 ? null : valid[random.Next(0, valid.Count)];
        }

        static string ValidateStartAndGoalBasicRoute(StageChunk start, StageChunk end, StageGenerationProfile profile)
        {
            var spawn = FindNamedTransform(start.transform, "PlayerSpawn");
            var goal = end.GetComponentInChildren<StageGoal>(true);
            var goalCollider = goal != null ? goal.GetComponentInChildren<Collider2D>(true) : null;
            if (spawn == null) return "PLAYER_SPAWN_MISSING";
            if (goal == null || goalCollider == null) return "STAGE_GOAL_OR_COLLIDER_MISSING";

            var spawnLocal = start.transform.InverseTransformPoint(spawn.position);
            int spawnCellX = Mathf.FloorToInt(spawnLocal.x);
            if (spawnCellX < 0 || spawnCellX >= start.gridSize.x) return "PLAYER_SPAWN_OUT_OF_CHUNK";
            if (spawnLocal.y < start.routeFloorY) return "PLAYER_SPAWN_BELOW_ROUTE";
            if (spawnLocal.y > start.routeFloorY + profile.maxBasicJumpRise + profile.basicPlayerBodyHeight * 0.5f)
                return "PLAYER_SPAWN_ABOVE_BASIC_REACH";
            if (!HasRouteFloor(FindGroundMaps(start), start, spawnCellX)) return "PLAYER_SPAWN_WITHOUT_GROUND";

            var goalLocal = end.transform.InverseTransformPoint(goal.transform.position);
            int goalCellX = Mathf.FloorToInt(goalLocal.x);
            float floorWorldY = end.transform.TransformPoint(new Vector3(0f, end.routeFloorY, 0f)).y;
            if (goalCellX < 0 || goalCellX >= end.gridSize.x) return "STAGE_GOAL_OUT_OF_CHUNK";
            if (!HasRouteFloor(FindGroundMaps(end), end, goalCellX)) return "STAGE_GOAL_WITHOUT_GROUND";
            if (goalCollider.bounds.max.y < floorWorldY) return "STAGE_GOAL_BELOW_ROUTE";
            if (goalCollider.bounds.min.y > floorWorldY + profile.maxBasicJumpRise + profile.basicPlayerBodyHeight)
                return "STAGE_GOAL_ABOVE_BASIC_REACH";
            return null;
        }

        static Transform FindNamedTransform(Transform root, string targetName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == targetName) return t;
            return null;
        }

        static int CountNamedTransforms(Transform root, string targetName)
        {
            int count = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == targetName) count++;
            return count;
        }

        static bool AddStageBounds(GameObject root, StageGenerationProfile profile, StageGenerationReport report, float leftEdge, float rightEdge)
        {
            if (profile.boundaryWallTile == null)
            {
                report.failureReason = "BOUNDARY_WALL_TILE_MISSING";
                return false;
            }

            if (!TryGetGroundExtent(root, out float lowestGroundTop, out int lowestGroundCellY))
            {
                report.failureReason = "GROUND_TILES_UNAVAILABLE";
                return false;
            }

            foreach (var oldZone in root.GetComponentsInChildren<KillZone>(true))
            {
                oldZone.enabled = false;
                var oldCollider = oldZone.GetComponent<Collider2D>();
                if (oldCollider != null) oldCollider.enabled = false;
            }

            ExpandBoundsToObjects(root, lowestGroundTop, ref leftEdge, ref rightEdge, out float highestY);
            int topWallCellY = Mathf.CeilToInt(highestY + 10f);
            int bottomWallCellY = lowestGroundCellY;
            if (topWallCellY <= bottomWallCellY) topWallCellY = bottomWallCellY + 1;
            AddBoundaryWallTilemap(root, profile.boundaryWallTile,
                Mathf.FloorToInt(leftEdge) - 1, Mathf.CeilToInt(rightEdge), bottomWallCellY, topWallCellY);

            var killZoneObject = new GameObject("StageKillZone", typeof(BoxCollider2D), typeof(KillZone));
            killZoneObject.transform.SetParent(root.transform, false);
            killZoneObject.transform.localPosition = new Vector3((leftEdge + rightEdge) * 0.5f, lowestGroundTop - 10f, 0f);
            var killZoneCollider = killZoneObject.GetComponent<BoxCollider2D>();
            killZoneCollider.isTrigger = true;
            killZoneCollider.size = new Vector2(Mathf.Max(1f, rightEdge - leftEdge + 20f), 1f);
            killZoneObject.GetComponent<KillZone>().respawnPoint = report.playerSpawn;
            return true;
        }

        static bool TryGetGroundExtent(GameObject root, out float lowestTop, out int lowestCellY)
        {
            lowestTop = float.MaxValue;
            lowestCellY = int.MaxValue;
            bool foundSurface = false;
            bool foundGroundCell = false;
            foreach (var chunk in root.GetComponentsInChildren<StageChunk>(true))
            {
                float surfaceY = chunk.transform.TransformPoint(new Vector3(0f, chunk.routeFloorY, 0f)).y;
                lowestTop = Mathf.Min(lowestTop, surfaceY);
                foundSurface = true;
            }

            foreach (var tilemap in root.GetComponentsInChildren<Tilemap>(true))
            {
                if (tilemap.gameObject.layer != 6 || (tilemap.name != "Ground" && tilemap.name != "GroundInterior")) continue;
                foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                {
                    if (!tilemap.HasTile(cell)) continue;
                    Vector3 cellBottom = tilemap.CellToWorld(cell);
                    lowestCellY = Mathf.Min(lowestCellY, Mathf.FloorToInt(cellBottom.y));
                    foundGroundCell = true;
                }
            }
            return foundSurface && foundGroundCell;
        }

        static void ExpandBoundsToObjects(GameObject root, float fallbackY, ref float leftEdge, ref float rightEdge, out float highestY)
        {
            highestY = fallbackY;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled) continue;
                var bounds = renderer.bounds;
                leftEdge = Mathf.Min(leftEdge, bounds.min.x);
                rightEdge = Mathf.Max(rightEdge, bounds.max.x);
                highestY = Mathf.Max(highestY, bounds.max.y);
            }
            foreach (var collider in root.GetComponentsInChildren<Collider2D>(true))
            {
                if (!collider.enabled) continue;
                var bounds = collider.bounds;
                leftEdge = Mathf.Min(leftEdge, bounds.min.x);
                rightEdge = Mathf.Max(rightEdge, bounds.max.x);
                highestY = Mathf.Max(highestY, bounds.max.y);
            }
        }

        static void AddBoundaryWallTilemap(GameObject root, TileBase wallTile, int leftWallX, int rightWallX, int bottomY, int topY)
        {
            var boundary = new GameObject("StageBoundaryWalls");
            boundary.transform.SetParent(root.transform, false);
            var gridObject = new GameObject("Grid", typeof(Grid));
            gridObject.transform.SetParent(boundary.transform, false);
            var ground = new GameObject("Ground", typeof(Tilemap), typeof(TilemapRenderer));
            ground.layer = 6;
            ground.transform.SetParent(gridObject.transform, false);
            var map = ground.GetComponent<Tilemap>();
            map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            ground.GetComponent<TilemapRenderer>().sortingOrder = 0;
            for (int y = bottomY; y < topY; y++)
            {
                map.SetTile(new Vector3Int(leftWallX, y, 0), wallTile);
                map.SetTile(new Vector3Int(rightWallX, y, 0), wallTile);
            }
            ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var tileCollider = ground.AddComponent<TilemapCollider2D>();
            var composite = ground.AddComponent<CompositeCollider2D>();
            tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            composite.geometryType = CompositeCollider2D.GeometryType.Outlines;
        }

        static bool PlaceParts(GameObject root, StageGenerationProfile profile, StageGenerationReport report,
            List<StageChunk> orderedChunks, bool bypassRouteValidation, SystemRandom random)
        {
            var sockets = new List<StagePartSocket>(root.GetComponentsInChildren<StagePartSocket>(true));
            sockets.Sort((a, b) => SocketPriority(a).CompareTo(SocketPriority(b)));
            var occupied = new Dictionary<StageChunk, HashSet<Vector2Int>>();
            var routeBlocked = new Dictionary<StageChunk, HashSet<int>>();
            foreach (var chunk in root.GetComponentsInChildren<StageChunk>(true))
            {
                occupied[chunk] = new HashSet<Vector2Int>();
                routeBlocked[chunk] = new HashSet<int>();
                var groundMaps = FindGroundMaps(chunk);
                if (groundMaps.Length == 0) { report.failureReason = "ROUTE_GROUND_UNVERIFIABLE"; return false; }
                if (Mathf.Abs(chunk.entry.localPosition.x) > 0.01f ||
                    Mathf.Abs(chunk.exit.localPosition.x - chunk.gridSize.x) > 0.01f ||
                    Mathf.Abs(chunk.entry.localPosition.y - chunk.routeFloorY) > profile.maxBasicJumpRise ||
                    Mathf.Abs(chunk.exit.localPosition.y - chunk.routeFloorY) > profile.maxBasicJumpRise)
                {
                    report.failureReason = "CONNECTOR_OUTSIDE_BASIC_ROUTE";
                    return false;
                }

                for (int x = 0; x < chunk.gridSize.x; x++)
                {
                    bool hasFloor = HasRouteFloor(groundMaps, chunk, x);
                    if (!hasFloor) routeBlocked[chunk].Add(x);
                    if (HasBaseRouteObstacle(groundMaps, chunk, x, profile, out bool obstacleTooHigh))
                    {
                        if (obstacleTooHigh && !bypassRouteValidation) { report.failureReason = "BASE_ROUTE_OBSTACLE_TOO_HIGH"; return false; }
                        routeBlocked[chunk].Add(x);
                    }
                }
                if (!bypassRouteValidation && (!HasRouteFloor(groundMaps, chunk, 0) || !HasRouteFloor(groundMaps, chunk, chunk.gridSize.x - 1)))
                {
                    report.failureReason = "ROUTE_EDGE_FLOOR_MISSING";
                    return false;
                }

                if (chunk.routeGaps != null)
                {
                    foreach (var gap in chunk.routeGaps)
                    {
                        if (gap.x < 0 || gap.y < 1 || gap.x + gap.y > chunk.gridSize.x || (!bypassRouteValidation && gap.y > profile.maxBasicJumpGap))
                        {
                            report.failureReason = "BASE_ROUTE_GAP_UNSAFE";
                            return false;
                        }
                        for (int x = gap.x; x < gap.x + gap.y; x++) routeBlocked[chunk].Add(x);
                    }
                }
                if (chunk.routeSteps != null)
                    foreach (var step in chunk.routeSteps)
                        if (step.x < 0 || step.x >= chunk.gridSize.x || step.y < 1 || (!bypassRouteValidation && step.y > profile.maxBasicJumpRise))
                        {
                            report.failureReason = "BASE_ROUTE_STEP_UNSAFE";
                            return false;
                        }
                if (!bypassRouteValidation && LongestRun(routeBlocked[chunk]) > profile.maxBasicJumpGap)
                {
                    report.failureReason = "BASE_ROUTE_GAP_UNSAFE";
                    return false;
                }
            }
            if (!bypassRouteValidation && !ValidateJoinedBasicRoute(orderedChunks, routeBlocked, profile, report)) return false;

            foreach (var socket in sockets)
            {
                if (!socket.required && random.NextDouble() > socket.spawnChance)
                {
                    report.skippedSockets.Add(socket.name + ":CHANCE");
                    continue;
                }

                var chunk = socket.GetComponentInParent<StageChunk>();
                if (chunk == null)
                {
                    if (socket.required) { report.failureReason = "SOCKET_WITHOUT_CHUNK"; return false; }
                    report.skippedSockets.Add(socket.name + ":NO_CHUNK");
                    continue;
                }

                Vector3 localPosition = chunk.transform.InverseTransformPoint(socket.transform.position);
                var origin = new Vector2Int(Mathf.RoundToInt(localPosition.x), Mathf.RoundToInt(localPosition.y));
                string rejectReason = "NO_CANDIDATE";
                bool placed = false;
                foreach (var part in WeightedPartOrder(profile.parts, socket.kind, random))
                {
                    var size = new Vector2Int(Mathf.Max(1, part.footprintSize.x), Mathf.Max(1, part.footprintSize.y));
                    if (!FitsChunk(chunk, origin, size)) { rejectReason = "OUT_OF_BOUNDS"; continue; }
                    if (Overlaps(occupied[chunk], origin, size)) { rejectReason = "OVERLAP"; continue; }
                    if (!bypassRouteValidation && !KeepsRouteSafe(chunk, profile, part, origin, size, routeBlocked[chunk])) { rejectReason = "UNSAFE_ROUTE"; continue; }
                    if (!bypassRouteValidation && !KeepsJoinedRouteSafe(orderedChunks, routeBlocked, chunk, profile, part, origin, size))
                    {
                        rejectReason = "UNSAFE_JOINED_ROUTE";
                        continue;
                    }

                    var instance = Object.Instantiate(part.gameObject, chunk.transform, false);
                    instance.transform.SetPositionAndRotation(socket.transform.position, socket.transform.rotation);
                    instance.name = $"{part.name}_Placed";
                    Reserve(occupied[chunk], origin, size);
                    ReserveRoute(chunk, profile, part, origin, size, routeBlocked[chunk]);
                    placed = true;
                    break;
                }

                if (!placed)
                {
                    if (socket.required) { report.failureReason = "REQUIRED_" + rejectReason; return false; }
                    report.skippedSockets.Add(socket.name + ":" + rejectReason);
                }
            }
            return true;
        }

        static bool ValidateJoinedBasicRoute(List<StageChunk> chunks, Dictionary<StageChunk, HashSet<int>> routeBlocked,
            StageGenerationProfile profile, StageGenerationReport report)
        {
            int blockedRun = 0;
            for (int i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                if (i > 0)
                {
                    var previous = chunks[i - 1];
                    if (Vector2.Distance(previous.exit.position, chunk.entry.position) > 0.01f)
                    {
                        report.failureReason = "CHUNK_CONNECTORS_NOT_ALIGNED";
                        return false;
                    }

                    float previousFloorY = previous.transform.TransformPoint(new Vector3(0f, previous.routeFloorY, 0f)).y;
                    float currentFloorY = chunk.transform.TransformPoint(new Vector3(0f, chunk.routeFloorY, 0f)).y;
                    if (Mathf.Abs(currentFloorY - previousFloorY) > profile.maxBasicJumpRise)
                    {
                        report.failureReason = "CHUNK_ROUTE_HEIGHT_DISCONTINUITY";
                        return false;
                    }
                }

                for (int x = 0; x < chunk.gridSize.x; x++)
                {
                    if (routeBlocked[chunk].Contains(x))
                    {
                        blockedRun++;
                        if (blockedRun > profile.maxBasicJumpGap)
                        {
                            report.failureReason = "JOINED_ROUTE_GAP_UNSAFE";
                            return false;
                        }
                    }
                    else blockedRun = 0;
                }
            }
            return true;
        }

        static bool HasRouteFloor(Tilemap[] groundMaps, StageChunk chunk, int x)
        {
            Vector3 sample = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY - 0.5f, 0f));
            foreach (var map in groundMaps)
                if (map.HasTile(map.WorldToCell(sample))) return true;
            return false;
        }

        static bool HasBaseRouteObstacle(Tilemap[] groundMaps, StageChunk chunk, int x, StageGenerationProfile profile, out bool tooHigh)
        {
            tooHigh = false;
            bool found = false;
            int cellsHigh = Mathf.CeilToInt(profile.maxBasicJumpRise) + 1;
            for (int offsetY = 0; offsetY < cellsHigh; offsetY++)
            {
                Vector3 sample = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY + offsetY + 0.5f, 0f));
                foreach (var map in groundMaps)
                {
                    if (!map.HasTile(map.WorldToCell(sample))) continue;
                    found = true;
                    float obstacleTop = chunk.routeFloorY + offsetY + 1f;
                    if (obstacleTop > chunk.routeFloorY + profile.maxBasicJumpRise) tooHigh = true;
                }
            }
            return found;
        }

        static Tilemap[] FindGroundMaps(StageChunk chunk)
        {
            var maps = new List<Tilemap>();
            foreach (var map in chunk.GetComponentsInChildren<Tilemap>(true))
                if (map.gameObject.layer == 6 && map.name == "Ground")
                {
                    var route = map.GetComponentInParent<StageRouteDefinition>();
                    if (route == null || route.routeType != StageRouteType.OptionalRewardRoute) maps.Add(map);
                }
            return maps.ToArray();
        }

        static int SocketPriority(StagePartSocket socket)
        {
            if (socket.required) return -10;
            switch (socket.kind)
            {
                case StagePartKind.Enemy: return 0;
                case StagePartKind.Gimmick: return 1;
                case StagePartKind.Platform: return 2;
                case StagePartKind.Obstacle: return 3;
                default: return 4;
            }
        }

        static List<StagePart> WeightedPartOrder(StagePart[] parts, StagePartKind kind, SystemRandom random)
        {
            var remaining = new List<StagePart>();
            if (parts == null) return remaining;
            foreach (var part in parts)
            {
                if (part != null && part.kind == kind && part.weight > 0f) remaining.Add(part);
            }
            var ordered = new List<StagePart>(remaining.Count);
            while (remaining.Count > 0)
            {
                float total = 0f;
                foreach (var part in remaining) total += part.weight;
                float roll = (float)random.NextDouble() * total;
                int chosen = remaining.Count - 1;
                for (int i = 0; i < remaining.Count; i++)
                {
                    roll -= remaining[i].weight;
                    if (roll <= 0f) { chosen = i; break; }
                }
                ordered.Add(remaining[chosen]);
                remaining.RemoveAt(chosen);
            }
            return ordered;
        }

        static bool FitsChunk(StageChunk chunk, Vector2Int origin, Vector2Int size)
        {
            return origin.x >= 0 && origin.y >= 0 &&
                   origin.x + size.x <= chunk.gridSize.x && origin.y + size.y <= chunk.gridSize.y;
        }

        static bool Overlaps(HashSet<Vector2Int> occupied, Vector2Int origin, Vector2Int size)
        {
            for (int x = origin.x; x < origin.x + size.x; x++)
                for (int y = origin.y; y < origin.y + size.y; y++)
                    if (occupied.Contains(new Vector2Int(x, y))) return true;
            return false;
        }

        static bool KeepsRouteSafe(StageChunk chunk, StageGenerationProfile profile, StagePart part, Vector2Int origin, Vector2Int size, HashSet<int> blocked)
        {
            float routeTop = chunk.routeFloorY + profile.maxBasicJumpRise;
            if (!part.blocksMainRoute || origin.y >= routeTop || origin.y + size.y <= chunk.routeFloorY) return true;
            if (part.requiresSpecialAction || origin.y + size.y > chunk.routeFloorY + profile.maxBasicJumpRise || size.x > profile.maxBasicJumpGap) return false;
            var candidate = new HashSet<int>(blocked);
            for (int x = origin.x; x < origin.x + size.x; x++) candidate.Add(x);
            return LongestRun(candidate) <= profile.maxBasicJumpGap;
        }

        static bool KeepsJoinedRouteSafe(List<StageChunk> chunks, Dictionary<StageChunk, HashSet<int>> routeBlocked,
            StageChunk targetChunk, StageGenerationProfile profile, StagePart part, Vector2Int origin, Vector2Int size)
        {
            var candidate = new Dictionary<StageChunk, HashSet<int>>(routeBlocked);
            candidate[targetChunk] = new HashSet<int>(routeBlocked[targetChunk]);
            ReserveRoute(targetChunk, profile, part, origin, size, candidate[targetChunk]);
            int blockedRun = 0;
            foreach (var chunk in chunks)
                for (int x = 0; x < chunk.gridSize.x; x++)
                {
                    if (candidate[chunk].Contains(x))
                    {
                        if (++blockedRun > profile.maxBasicJumpGap) return false;
                    }
                    else blockedRun = 0;
                }
            return true;
        }

        static int LongestRun(HashSet<int> cells)
        {
            int longest = 0;
            foreach (int start in cells)
            {
                if (cells.Contains(start - 1)) continue;
                int length = 1;
                while (cells.Contains(start + length)) length++;
                if (length > longest) longest = length;
            }
            return longest;
        }

        static void Reserve(HashSet<Vector2Int> occupied, Vector2Int origin, Vector2Int size)
        {
            for (int x = origin.x; x < origin.x + size.x; x++)
                for (int y = origin.y; y < origin.y + size.y; y++) occupied.Add(new Vector2Int(x, y));
        }

        static void ReserveRoute(StageChunk chunk, StageGenerationProfile profile, StagePart part, Vector2Int origin, Vector2Int size, HashSet<int> blocked)
        {
            float routeTop = chunk.routeFloorY + profile.maxBasicJumpRise;
            if (!part.blocksMainRoute || origin.y >= routeTop || origin.y + size.y <= chunk.routeFloorY) return;
            for (int x = origin.x; x < origin.x + size.x; x++) blocked.Add(x);
        }

        static void CountParts(GameObject root, StageGenerationReport report)
        {
            foreach (var part in root.GetComponentsInChildren<StagePart>(true))
            {
                switch (part.kind)
                {
                    case StagePartKind.Enemy: report.enemyCount++; break;
                    case StagePartKind.Gimmick: report.gimmickCount++; break;
                    case StagePartKind.Platform: report.platformCount++; break;
                    case StagePartKind.Obstacle: report.obstacleCount++; break;
                    case StagePartKind.Wall: report.wallCount++; break;
                }
            }
        }

        static GameObject Fail(StageGenerationReport report, string reason)
        {
            report.failureReason = reason;
            return null;
        }

        static void DiscardGeneratedRoot(GameObject root)
        {
            if (root == null) return;
            if (Application.isPlaying) Object.Destroy(root);
            else Object.DestroyImmediate(root);
        }
    }
}
