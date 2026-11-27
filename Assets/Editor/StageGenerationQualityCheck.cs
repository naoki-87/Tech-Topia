using System.Collections.Generic;
using SteamEngineer;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SteamEngineer.EditorTools
{
    public static class StageGenerationQualityCheck
    {
        const string WorkshopProfilePath = "Assets/Data/Areas/WorkshopGenerationProfile.asset";
        const int SeedCount = 128;
        const int FirstSeed = 1000;
        const int RegressionSeed = 806796874;

        [MenuItem("Tools/Tech×Topia/工房ステージ生成品質チェック（128 seed）")]
        static void RunWorkshopFromMenu()
        {
            RunWorkshopCheck();
        }

        public static void RunWorkshopBatch()
        {
            RunWorkshopCheck();
        }

        static int RunWorkshopCheck()
        {
            var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(WorkshopProfilePath);
            if (profile == null)
            {
                Debug.LogError($"[StageGenCheck] Profile not found: {WorkshopProfilePath}");
                return 1;
            }
            if (profile.groundSurfaceTile == null || profile.groundInteriorTile == null || profile.groundInteriorDepth != 4)
            {
                Debug.LogError($"[StageGenCheck] Ground profile invalid: surface={profile.groundSurfaceTile != null} " +
                               $"interior={profile.groundInteriorTile != null} depth={profile.groundInteriorDepth} expected=4");
                return 1;
            }

            int generatedCount = 0;
            int failedCount = 0;
            int mismatchCount = 0;
            var failureReasons = new Dictionary<string, int>();
            var failureSeeds = new List<string>();
            var mismatchSeeds = new List<int>();
            CheckSeed(profile, RegressionSeed, failureReasons, failureSeeds, mismatchSeeds,
                ref generatedCount, ref failedCount, ref mismatchCount);

            for (int i = 0; i < SeedCount; i++)
            {
                CheckSeed(profile, FirstSeed + i, failureReasons, failureSeeds, mismatchSeeds,
                    ref generatedCount, ref failedCount, ref mismatchCount);
            }

            var reasons = new List<string>();
            foreach (var pair in failureReasons) reasons.Add(pair.Key + "=" + pair.Value);
            reasons.Sort(System.StringComparer.Ordinal);

            bool passed = failedCount == 0 && mismatchCount == 0;
            string message = $"[StageGenCheck] profile={profile.name} regressionSeed={RegressionSeed} " +
                             $"seeds={FirstSeed}..{FirstSeed + SeedCount - 1} generated={generatedCount}/{SeedCount + 1} " +
                             $"failureReasons=[{string.Join(",", reasons)}] " +
                             $"failureSeeds=[{string.Join(",", failureSeeds)}] " +
                             $"mismatchSeeds=[{string.Join(",", mismatchSeeds)}]";
            if (passed) Debug.Log(message);
            else Debug.LogError(message);
            return passed ? 0 : 1;
        }

        static void CheckSeed(StageGenerationProfile profile, int seed, Dictionary<string, int> failureReasons,
            List<string> failureSeeds, List<int> mismatchSeeds, ref int generatedCount, ref int failedCount, ref int mismatchCount)
        {
            string firstSignature = GenerateSignature(profile, seed, out string firstFailure);
            string secondSignature = GenerateSignature(profile, seed, out string secondFailure);

            if (firstFailure == null) generatedCount++;
            else
            {
                failedCount++;
                if (!failureReasons.ContainsKey(firstFailure)) failureReasons[firstFailure] = 0;
                failureReasons[firstFailure]++;
                if (failureSeeds.Count < 12) failureSeeds.Add(seed + ":" + firstFailure);
            }

            if (!string.Equals(firstSignature, secondSignature, System.StringComparison.Ordinal) ||
                !string.Equals(firstFailure, secondFailure, System.StringComparison.Ordinal))
            {
                mismatchCount++;
                if (mismatchSeeds.Count < 12) mismatchSeeds.Add(seed);
            }
        }

        static string GenerateSignature(StageGenerationProfile profile, int seed, out string failure)
        {
            var generated = StageGenerator.TryGenerate(profile, seed, out var report);
            failure = report.failureReason;
            if (failure == null && generated != null)
                failure = ValidateGroundThickness(generated, profile.groundInteriorDepth);
            string signature = $"{string.Join(",", report.chunkNames)}|" +
                               $"{report.enemyCount},{report.gimmickCount},{report.platformCount},{report.obstacleCount},{report.wallCount}|" +
                               $"{string.Join(",", report.skippedSockets)}|{failure}";
            if (generated != null) Object.DestroyImmediate(generated);
            return signature;
        }

        static string ValidateGroundThickness(GameObject generated, int depth)
        {
            foreach (var chunk in generated.GetComponentsInChildren<StageChunk>(true))
            {
                Transform chunkGrid = chunk.transform.Find("Grid");
                if (chunkGrid == null) return $"CHUNK_GRID_MISSING:{chunk.name}";
                Tilemap surface = null;
                Tilemap interior = null;
                foreach (var tilemap in chunk.GetComponentsInChildren<Tilemap>(true))
                {
                    if (tilemap.transform.parent != chunkGrid) continue;
                    if (tilemap.name == "Ground") surface = tilemap;
                    else if (tilemap.name == "GroundInterior") interior = tilemap;
                }
                if (surface == null || (depth > 0 && interior == null)) return $"GROUND_TILEMAP_MISSING:{chunk.name}";

                for (int x = 0; x < chunk.gridSize.x; x++)
                {
                    Vector3 surfaceSample = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY - 0.5f, 0f));
                    bool hasSurface = surface.HasTile(surface.WorldToCell(surfaceSample));
                    if (!hasSurface && !IsDeclaredGap(chunk, x)) return $"GROUND_SURFACE_MISSING:{chunk.name}:x{x}";
                    for (int d = 1; d <= depth; d++)
                    {
                        Vector3 interiorSample = chunk.transform.TransformPoint(new Vector3(x + 0.5f, chunk.routeFloorY - 0.5f - d, 0f));
                        bool hasInterior = interior.HasTile(interior.WorldToCell(interiorSample));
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
