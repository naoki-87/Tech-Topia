using System.Collections.Generic;
using SteamEngineer;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SteamEngineer.EditorTools
{
    public static class StageChunkValidationTool
    {
        const string ProfilePath = "Assets/Data/Areas/WorkshopGenerationProfile.asset";
        const int RequiredInteriorDepth = 4;

        [MenuItem("Tools/Tech×Topia/選択したステージ部屋Prefabを検証")]
        static void ValidateSelectedPrefab()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError("[StageChunkCheck] ProjectウィンドウでStageChunk付きのPrefabを1つ選択してください。");
                return;
            }

            var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(ProfilePath);
            if (profile == null)
            {
                Debug.LogError($"[StageChunkCheck] Profile not found: {ProfilePath}");
                return;
            }

            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(path);
                var chunk = contents.GetComponent<StageChunk>();
                if (chunk == null)
                {
                    Debug.LogError($"[StageChunkCheck] {path}: rootにStageChunkがありません。");
                    return;
                }

                var errors = new List<string>();
                var notes = new List<string>();
                ValidateConnectors(chunk, profile, errors);
                ValidateRouteMetadata(chunk, profile, errors);
                ValidateGround(chunk, profile.groundInteriorDepth, errors);
                ValidateMarkers(contents, chunk, errors, notes);
                int killZones = contents.GetComponentsInChildren<KillZone>(true).Length;
                if (killZones > 0) errors.Add($"room KillZoneが{killZones}個あります。KillZoneは生成stage側に1つ置きます。");

                string status = errors.Count == 0 ? "OK" : "FAIL";
                Debug.Log($"[StageChunkCheck] result={status} prefab={path} grid={chunk.gridSize} " +
                    $"entry={(chunk.entry != null ? chunk.transform.InverseTransformPoint(chunk.entry.position).ToString("F2") : "missing")} " +
                    $"exit={(chunk.exit != null ? chunk.transform.InverseTransformPoint(chunk.exit.position).ToString("F2") : "missing")} " +
                    $"gaps={FormatRanges(chunk.routeGaps)} steps={FormatRanges(chunk.routeSteps)} " +
                    $"spawnCount={CountNamed(contents.transform, "PlayerSpawn")} goalCount={contents.GetComponentsInChildren<StageGoal>(true).Length} " +
                    $"killZones={killZones} errors=[{string.Join(" | ", errors)}] notes=[{string.Join(" | ", notes)}]");
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        public static bool ValidateWorkshopCatalog(StageGenerationProfile profile)
        {
            bool countOk = profile != null && profile.startChunks != null && profile.startChunks.Length == 2 &&
                profile.middleChunks != null && profile.middleChunks.Length == 6 &&
                profile.endChunks != null && profile.endChunks.Length == 2;
            if (!countOk)
            {
                Debug.LogError($"[StageChunkCatalogCheck] Expected 2/6/2 rooms, got {profile?.startChunks?.Length ?? 0}/{profile?.middleChunks?.Length ?? 0}/{profile?.endChunks?.Length ?? 0}");
                return false;
            }

            var unique = new HashSet<StageChunk>();
            bool valid = ValidateGroup(profile.startChunks, profile, "Start", unique);
            valid &= ValidateGroup(profile.middleChunks, profile, "Middle", unique);
            valid &= ValidateGroup(profile.endChunks, profile, "End", unique);
            Debug.Log($"[StageChunkCatalogCheck] result={(valid ? "PASS" : "FAIL")} start=2 middle=6 end=2 unique={unique.Count}");
            return valid;
        }

        static bool ValidateGroup(StageChunk[] chunks, StageGenerationProfile profile, string role, HashSet<StageChunk> unique)
        {
            bool valid = true;
            foreach (var chunk in chunks)
            {
                if (chunk == null || !unique.Add(chunk))
                {
                    Debug.LogError($"[StageChunkCatalogCheck] {role}: null or duplicate chunk reference.");
                    valid = false;
                    continue;
                }

                string path = AssetDatabase.GetAssetPath(chunk.gameObject);
                GameObject contents = null;
                try
                {
                    contents = PrefabUtility.LoadPrefabContents(path);
                    var prefabChunk = contents.GetComponent<StageChunk>();
                    var errors = new List<string>();
                    if (prefabChunk == null) errors.Add("root StageChunk missing");
                    else
                    {
                        ValidateConnectors(prefabChunk, profile, errors);
                        ValidateRouteMetadata(prefabChunk, profile, errors);
                        ValidateGround(prefabChunk, profile.groundInteriorDepth, errors);
                        ValidateMarkers(contents, prefabChunk, errors, new List<string>());
                        if (prefabChunk.name.IndexOf(role, System.StringComparison.OrdinalIgnoreCase) < 0)
                            errors.Add($"room name does not match category {role}");
                    }
                    int killZones = contents.GetComponentsInChildren<KillZone>(true).Length;
                    if (killZones > 0) errors.Add($"room KillZone count={killZones}; generated stage owns the single KillZone");
                    if (errors.Count > 0)
                    {
                        Debug.LogError($"[StageChunkCheck] result=FAIL role={role} prefab={path} errors=[{string.Join(" | ", errors)}]");
                        valid = false;
                    }
                    else Debug.Log($"[StageChunkCheck] result=OK role={role} prefab={path} grid={prefabChunk.gridSize} gaps={FormatRanges(prefabChunk.routeGaps)} steps={FormatRanges(prefabChunk.routeSteps)}");
                }
                finally
                {
                    if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
                }
            }
            return valid;
        }

        static void ValidateConnectors(StageChunk chunk, StageGenerationProfile profile, List<string> errors)
        {
            if (chunk.entry == null || chunk.exit == null)
            {
                errors.Add("入口または出口のTransformがありません。");
                return;
            }
            Vector3 entry = chunk.transform.InverseTransformPoint(chunk.entry.position);
            Vector3 exit = chunk.transform.InverseTransformPoint(chunk.exit.position);
            if (Mathf.Abs(entry.x) > 0.01f) errors.Add($"入口X={entry.x:F2}。chunk左端X=0に合わせてください。");
            if (Mathf.Abs(exit.x - chunk.gridSize.x) > 0.01f) errors.Add($"出口X={exit.x:F2}。grid幅{chunk.gridSize.x}に合わせてください。");
            if (Mathf.Abs(entry.y - chunk.routeFloorY) > profile.maxBasicJumpRise ||
                Mathf.Abs(exit.y - chunk.routeFloorY) > profile.maxBasicJumpRise)
                errors.Add("入口／出口の高さがルート床から基本ジャンプ上限を超えています。");
            if (!string.Equals(chunk.entrySocket, chunk.exitSocket, System.StringComparison.Ordinal))
                errors.Add($"接続socket名が一致しません: {chunk.entrySocket}/{chunk.exitSocket}");
        }

        static void ValidateRouteMetadata(StageChunk chunk, StageGenerationProfile profile, List<string> errors)
        {
            foreach (var route in chunk.GetComponentsInChildren<StageRouteDefinition>(true))
            {
                if (!route.IsValid(out string reason)) errors.Add($"ルート定義{route.name}が不正です: {reason}");
                if (route.routeType == StageRouteType.OptionalRewardRoute &&
                    (route.entry == null || route.exit == null || route.entry == route.transform || route.exit == route.transform ||
                     !route.entry.IsChildOf(route.transform) || !route.exit.IsChildOf(route.transform)))
                    errors.Add($"任意報酬ルート{route.name}の入口／出口は、そのルート領域内の子Transformにしてください。");
            }

            var occupiedGapCells = new HashSet<int>();
            if (chunk.routeGaps != null)
                foreach (var gap in chunk.routeGaps)
                {
                    if (gap.x < 0 || gap.y < 1 || gap.x + gap.y > chunk.gridSize.x)
                    {
                        errors.Add($"穴の範囲外または幅が不正です: {gap}");
                        continue;
                    }
                    if (gap.y > profile.maxBasicJumpGap) errors.Add($"穴幅{gap.y}が基本ジャンプ上限{profile.maxBasicJumpGap:F1}を超えています。");
                    for (int x = gap.x; x < gap.x + gap.y; x++)
                        if (!occupiedGapCells.Add(x)) errors.Add($"穴の定義が重複しています: x={x}");
                }
            if (chunk.routeSteps != null)
                foreach (var step in chunk.routeSteps)
                    if (step.x < 0 || step.x >= chunk.gridSize.x || step.y < 1 || step.y > profile.maxBasicJumpRise)
                        errors.Add($"段差の位置または高さが基本ジャンプ上限を超えています: {step}");
        }

        static void ValidateGround(StageChunk chunk, int configuredDepth, List<string> errors)
        {
            if (configuredDepth != RequiredInteriorDepth)
                errors.Add($"Profileの地面内部厚みが{configuredDepth}。仕様値は{RequiredInteriorDepth}セルです。");
            Transform grid = chunk.transform.Find("Grid");
            if (grid == null)
            {
                errors.Add("直下のGridがありません。");
                return;
            }
            Tilemap surface = null;
            Tilemap interior = null;
            foreach (var map in chunk.GetComponentsInChildren<Tilemap>(true))
            {
                if (map.transform.parent != grid) continue;
                if (map.name == "Ground") surface = map;
                if (map.name == "GroundInterior") interior = map;
            }
            if (surface == null || interior == null)
            {
                errors.Add("Grid直下にGroundとGroundInteriorのTilemapが必要です。");
                return;
            }
            var interiorCollider = interior.GetComponent<TilemapCollider2D>();
            var interiorComposite = interior.GetComponent<CompositeCollider2D>();
            var interiorBody = interior.GetComponent<Rigidbody2D>();
            if (interiorCollider == null || !interiorCollider.enabled || interiorComposite == null || !interiorComposite.enabled ||
                interiorBody == null || interiorBody.bodyType != RigidbodyType2D.Static)
                errors.Add("GroundInteriorに有効なTilemapCollider2D／CompositeCollider2DとStatic Rigidbody2Dが必要です。");
            for (int x = 0; x < chunk.gridSize.x; x++)
            {
                Vector3 surfacePoint = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY - 0.5f, 0f));
                bool hasSurface = surface.HasTile(surface.WorldToCell(surfacePoint));
                bool declaredGap = IsDeclaredGap(chunk, x);
                if (hasSurface == declaredGap)
                    errors.Add(declaredGap ? $"穴x={x}に表面tileがあります。" : $"ルート床x={x}の表面tileがありません。");
                for (int d = 1; d <= RequiredInteriorDepth; d++)
                {
                    Vector3 point = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY - 0.5f - d, 0f));
                    bool hasInterior = interior.HasTile(interior.WorldToCell(point));
                    if (hasSurface && !hasInterior) errors.Add($"地面内部が薄い: x={x}, depth={d}");
                    if (!hasSurface && hasInterior) errors.Add($"穴の下に内部tileがあります: x={x}, depth={d}");
                }
            }
        }

        static void ValidateMarkers(GameObject root, StageChunk chunk, List<string> errors, List<string> notes)
        {
            int spawnCount = CountNamed(root.transform, "PlayerSpawn");
            int goalCount = root.GetComponentsInChildren<StageGoal>(true).Length;
            if (spawnCount > 1) errors.Add($"PlayerSpawnが複数あります: {spawnCount}");
            if (goalCount > 1) errors.Add($"StageGoalが複数あります: {goalCount}");
            string name = chunk.name;
            bool isStart = name.IndexOf("Start", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isEnd = name.IndexOf("End", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (isStart && spawnCount != 1) errors.Add("開始部屋にはPlayerSpawnが1つ必要です。");
            if (isStart && goalCount != 0) errors.Add("開始部屋にStageGoalは置かず、終了部屋に配置してください。");
            if (isEnd && goalCount != 1) errors.Add("終了部屋にはStageGoalが1つ必要です。");
            if (isEnd && spawnCount != 0) errors.Add("終了部屋にPlayerSpawnは置かず、開始部屋に配置してください。");
            if (!isStart && !isEnd && (spawnCount != 0 || goalCount != 0))
                errors.Add("中間部屋にはPlayerSpawn／StageGoalを置かないでください。");
            notes.Add($"Spawn={spawnCount}, Goal={goalCount}");
        }

        static int CountNamed(Transform root, string target)
        {
            int count = 0;
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == target) count++;
            return count;
        }

        static bool IsDeclaredGap(StageChunk chunk, int x)
        {
            if (chunk.routeGaps == null) return false;
            foreach (var gap in chunk.routeGaps)
                if (x >= gap.x && x < gap.x + gap.y) return true;
            return false;
        }

        static string FormatRanges(Vector2Int[] ranges)
        {
            if (ranges == null || ranges.Length == 0) return "none";
            var values = new List<string>();
            foreach (var range in ranges) values.Add($"{range.x}+{range.y}");
            return string.Join("/", values);
        }
    }
}
