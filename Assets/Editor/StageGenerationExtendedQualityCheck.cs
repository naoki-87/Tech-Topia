using System.Collections.Generic;
using SteamEngineer;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SteamEngineer.EditorTools
{
    /// <summary>Extended generation statistics grouped by the three normal-stage indices.</summary>
    public static class StageGenerationExtendedQualityCheck
    {
        const string ProfilePath = "Assets/Data/Areas/WorkshopGenerationProfile.asset";
        const string AreaPath = "Assets/Data/Areas/Area_Workshop.asset";
        const int FirstRunSeed = 1000;
        const int RunSeedCount = 1000;
        const int RegressionRunSeed = 806796874;
        const int StageCount = 3;

        sealed class StageStats
        {
            public int processed;
            public int generated;
            public int auditPassed;
            public int fallbacks;
            public int generationFailures;
            public int auditFailures;
            public int overlapCells;
            public int deterministicMismatches;
            public readonly Dictionary<string, int> failureReasons = new Dictionary<string, int>();
            public readonly List<string> failureSeeds = new List<string>();
            public readonly List<string> mismatchSeeds = new List<string>();
            public readonly HashSet<string> sequences = new HashSet<string>();
            public readonly Dictionary<StagePartKind, SortedDictionary<int, int>> partHistograms =
                new Dictionary<StagePartKind, SortedDictionary<int, int>>();
        }

        [MenuItem("Tools/Tech×Topia/工房ステージ詳細品質チェック（1000 seed×3 stage）")]
        static void RunFromMenu() => Run();

        public static void RunWorkshopBatch() => Run();

        static void Run()
        {
            var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(ProfilePath);
            var area = AssetDatabase.LoadAssetAtPath<AreaData>(AreaPath);
            if (profile == null || area == null)
            {
                Debug.LogError($"[StageGenAudit] Missing asset: profile={profile != null} area={area != null}");
                return;
            }

            var stats = new StageStats[StageCount];
            for (int stageIndex = 0; stageIndex < StageCount; stageIndex++) stats[stageIndex] = new StageStats();
            bool globalRandomIsolationPassed = CheckGlobalRandomIsolation(profile);
            bool cancelled = false;
            try
            {
                int total = (RunSeedCount + 1) * StageCount;
                int processed = 0;
                for (int stageIndex = 0; stageIndex < StageCount && !cancelled; stageIndex++)
                {
                    for (int i = -1; i < RunSeedCount; i++)
                    {
                        int runSeed = i < 0 ? RegressionRunSeed : FirstRunSeed + i;
                        if (EditorUtility.DisplayCancelableProgressBar("工房ステージ詳細品質チェック",
                            $"stage {stageIndex}, runSeed {runSeed} ({processed + 1}/{total})", (float)processed / total))
                        {
                            cancelled = true;
                            break;
                        }
                        processed++;
                        CheckOne(profile, area, stats[stageIndex], runSeed, stageIndex);
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            for (int stageIndex = 0; stageIndex < StageCount; stageIndex++)
                Debug.Log(BuildStageReport(profile, stats[stageIndex], stageIndex, cancelled));

            string isolation = $"[StageGenAudit] globalRandomIsolation={(globalRandomIsolationPassed ? "PASS" : "FAIL")} " +
                "reachability=separate_Physics_check_required; cancelled=" + cancelled;
            if (globalRandomIsolationPassed) Debug.Log(isolation); else Debug.LogError(isolation);
        }

        static bool CheckGlobalRandomIsolation(StageGenerationProfile profile)
        {
            const int probeSeed = 348731;
            var previousState = Random.state;
            GameObject generated = null;
            try
            {
                Random.InitState(probeSeed);
                float expected = Random.value;
                Random.InitState(probeSeed);
                generated = StageGenerator.TryGenerate(profile, 912377, out _);
                float actual = Random.value;
                return generated != null && Mathf.Approximately(expected, actual);
            }
            finally
            {
                if (generated != null) Object.DestroyImmediate(generated);
                Random.state = previousState;
            }
        }

        static void CheckOne(StageGenerationProfile profile, AreaData area, StageStats stats, int runSeed, int stageIndex)
        {
            stats.processed++;
            int stageSeed = GetStageSeed(runSeed, stageIndex);
            string first = GenerateAndAudit(profile, stageSeed, stats, out string failure, out bool generationFailure);
            string second = GenerateAndAudit(profile, stageSeed, null, out string secondFailure, out _);
            if (!string.Equals(first, second, System.StringComparison.Ordinal) ||
                !string.Equals(failure, secondFailure, System.StringComparison.Ordinal))
            {
                stats.deterministicMismatches++;
                stats.mismatchSeeds.Add($"run{runSeed}/stage{stageSeed}");
            }

            if (generationFailure)
            {
                stats.generationFailures++;
                if (area.stagePrefabs != null && area.stagePrefabs.Length > 0) stats.fallbacks++;
            }
            if (failure != null)
            {
                if (!generationFailure) stats.auditFailures++;
                if (!stats.failureReasons.ContainsKey(failure)) stats.failureReasons[failure] = 0;
                stats.failureReasons[failure]++;
                if (stats.failureSeeds.Count < 3000) stats.failureSeeds.Add($"run{runSeed}/stage{stageSeed}:{failure}");
            }
        }

        static int GetStageSeed(int runSeed, int stageIndex)
        {
            // Matches StageLoader for the first area, where stagesCleared equals stageIndex.
            return unchecked(runSeed + (stageIndex + 1) * 10007 + stageIndex);
        }

        static string GenerateAndAudit(StageGenerationProfile profile, int seed, StageStats stats,
            out string failure, out bool generationFailure)
        {
            var generated = StageGenerator.TryGenerate(profile, seed, out var report);
            failure = report.failureReason;
            if (generated == null && failure == null) failure = "GENERATION_RETURNED_NULL";
            generationFailure = generated == null;
            if (generated != null)
            {
                if (stats != null) stats.generated++;
                if (stats != null)
                {
                    stats.sequences.Add(string.Join(",", report.chunkNames));
                    AddPartDistribution(stats, report);
                }
                if (failure == null) failure = ValidateGroundThickness(generated, profile.groundInteriorDepth);
                if (failure == null)
                {
                    int overlaps = CountFootprintOverlaps(generated, out string overlapDetails);
                    if (stats != null) stats.overlapCells += overlaps;
                    if (overlaps > 0) failure = "FOOTPRINT_OVERLAP:" + overlapDetails;
                }
                if (failure == null && stats != null)
                {
                    stats.auditPassed++;
                }
            }
            string signature = $"{string.Join(",", report.chunkNames)}|" +
                $"{report.enemyCount},{report.gimmickCount},{report.platformCount},{report.obstacleCount},{report.wallCount}|" +
                $"{string.Join(",", report.skippedSockets)}|{BuildPlacementSignature(generated)}|{failure}";
            if (generated != null) Object.DestroyImmediate(generated);
            return signature;
        }

        static string BuildPlacementSignature(GameObject generated)
        {
            if (generated == null) return "NO_STAGE";
            var placements = new List<string>();
            foreach (var part in generated.GetComponentsInChildren<StagePart>(true))
            {
                var chunk = part.GetComponentInParent<StageChunk>();
                Vector3 local = chunk != null ? chunk.transform.InverseTransformPoint(part.transform.position) : part.transform.position;
                placements.Add($"{chunk?.name ?? "?"}/{part.name}@{local.x:F3},{local.y:F3}/{part.footprintSize.x}x{part.footprintSize.y}");
            }
            return string.Join(";", placements);
        }

        static int CountFootprintOverlaps(GameObject generated, out string details)
        {
            int overlapCells = 0;
            var conflicts = new List<string>();
            foreach (var chunk in generated.GetComponentsInChildren<StageChunk>(true))
            {
                var occupied = new Dictionary<Vector2Int, string>();
                foreach (var part in chunk.GetComponentsInChildren<StagePart>(true))
                {
                    if (part.GetComponentInParent<StageChunk>() != chunk) continue;
                    Vector3 local = chunk.transform.InverseTransformPoint(part.transform.position);
                    var origin = new Vector2Int(Mathf.RoundToInt(local.x), Mathf.RoundToInt(local.y));
                    int width = Mathf.Max(1, part.footprintSize.x);
                    int height = Mathf.Max(1, part.footprintSize.y);
                    for (int x = origin.x; x < origin.x + width; x++)
                        for (int y = origin.y; y < origin.y + height; y++)
                        {
                            var cell = new Vector2Int(x, y);
                            if (occupied.TryGetValue(cell, out string other))
                            {
                                overlapCells++;
                                if (conflicts.Count < 5) conflicts.Add($"{chunk.name}:{other}/{part.name}@{cell}");
                            }
                            else occupied.Add(cell, part.name);
                        }
                }
            }
            details = string.Join("|", conflicts);
            return overlapCells;
        }

        static void AddPartDistribution(StageStats stats, StageGenerationReport report)
        {
            AddPartCount(stats, StagePartKind.Enemy, report.enemyCount);
            AddPartCount(stats, StagePartKind.Gimmick, report.gimmickCount);
            AddPartCount(stats, StagePartKind.Platform, report.platformCount);
            AddPartCount(stats, StagePartKind.Obstacle, report.obstacleCount);
            AddPartCount(stats, StagePartKind.Wall, report.wallCount);
        }

        static void AddPartCount(StageStats stats, StagePartKind kind, int count)
        {
            if (!stats.partHistograms.TryGetValue(kind, out var histogram))
            {
                histogram = new SortedDictionary<int, int>();
                stats.partHistograms.Add(kind, histogram);
            }
            histogram.TryGetValue(count, out int current);
            histogram[count] = current + 1;
        }

        static string BuildStageReport(StageGenerationProfile profile, StageStats stats, int stageIndex, bool cancelled)
        {
            int samples = RunSeedCount + 1;
            var reasons = new List<string>();
            foreach (var pair in stats.failureReasons) reasons.Add(pair.Key + "=" + pair.Value);
            reasons.Sort(System.StringComparer.Ordinal);
            var parts = new List<string>();
            foreach (var kind in new[] { StagePartKind.Enemy, StagePartKind.Gimmick, StagePartKind.Platform, StagePartKind.Obstacle, StagePartKind.Wall })
            {
                if (!stats.partHistograms.TryGetValue(kind, out var histogram)) continue;
                var values = new List<string>();
                foreach (var pair in histogram) values.Add(pair.Key + ":" + pair.Value);
                parts.Add(kind + "=" + string.Join("/", values));
            }
            int fallbackPercent = stats.fallbacks * 100 / samples;
            return $"[StageGenAudit] profile={profile.name} stage={stageIndex} runSeeds={FirstRunSeed}..{FirstRunSeed + RunSeedCount - 1} " +
                $"processed={stats.processed}/{samples} generated={stats.generated}/{stats.processed} auditPassed={stats.auditPassed}/{stats.processed} " +
                $"generationFailures={stats.generationFailures} auditFailures={stats.auditFailures} " +
                $"fallback={stats.fallbacks}/{samples}({fallbackPercent}%) footprintOverlapCells={stats.overlapCells} " +
                $"uniqueChunkSequences={stats.sequences.Count} partCounts=[{string.Join(",", parts)}] " +
                $"failureReasons=[{string.Join(",", reasons)}] failureSeeds=[{string.Join(",", stats.failureSeeds)}] " +
                $"deterministicMismatches={stats.deterministicMismatches} mismatchSeeds=[{string.Join(",", stats.mismatchSeeds)}] cancelled={cancelled}";
        }

        static string ValidateGroundThickness(GameObject generated, int depth)
        {
            foreach (var chunk in generated.GetComponentsInChildren<StageChunk>(true))
            {
                Transform grid = chunk.transform.Find("Grid");
                if (grid == null) return "CHUNK_GRID_MISSING:" + chunk.name;
                Tilemap surface = null;
                Tilemap interior = null;
                foreach (var map in chunk.GetComponentsInChildren<Tilemap>(true))
                {
                    if (map.transform.parent != grid) continue;
                    if (map.name == "Ground") surface = map;
                    else if (map.name == "GroundInterior") interior = map;
                }
                if (surface == null || (depth > 0 && interior == null)) return "GROUND_TILEMAP_MISSING:" + chunk.name;
                if (depth > 0)
                {
                    var interiorCollider = interior.GetComponent<TilemapCollider2D>();
                    var interiorComposite = interior.GetComponent<CompositeCollider2D>();
                    var interiorBody = interior.GetComponent<Rigidbody2D>();
                    if (interiorCollider == null || !interiorCollider.enabled || interiorComposite == null ||
                        !interiorComposite.enabled || interiorBody == null || interiorBody.bodyType != RigidbodyType2D.Static)
                        return "GROUND_INTERIOR_COLLIDER_MISSING:" + chunk.name;
                }
                for (int x = 0; x < chunk.gridSize.x; x++)
                {
                    Vector3 surfacePoint = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY - 0.5f, 0f));
                    bool hasSurface = surface.HasTile(surface.WorldToCell(surfacePoint));
                    bool isGap = IsDeclaredGap(chunk, x);
                    if (!hasSurface && !isGap) return $"GROUND_SURFACE_MISSING:{chunk.name}:x{x}";
                    for (int d = 1; d <= depth; d++)
                    {
                        Vector3 point = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY - 0.5f - d, 0f));
                        bool hasInterior = interior.HasTile(interior.WorldToCell(point));
                        if (hasSurface && !hasInterior) return $"GROUND_INTERIOR_TOO_THIN:{chunk.name}:x{x}:depth{d}";
                        if (!hasSurface && hasInterior) return $"GROUND_INTERIOR_BLOCKS_GAP:{chunk.name}:x{x}:depth{d}";
                    }
                }
            }
            return null;
        }

        static bool IsDeclaredGap(StageChunk chunk, int x)
        {
            if (chunk.routeGaps == null) return false;
            foreach (var gap in chunk.routeGaps)
                if (x >= gap.x && x < gap.x + gap.y) return true;
            return false;
        }
    }
}
