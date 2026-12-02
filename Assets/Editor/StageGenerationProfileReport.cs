using System.Collections.Generic;
using System.Linq;
using SteamEngineer;
using UnityEditor;
using UnityEngine;

namespace SteamEngineer.EditorTools
{
    /// <summary>Read-only summary of chunk difficulty, sockets, and available part pools.</summary>
    public static class StageGenerationProfileReport
    {
        [MenuItem("Tools/Tech×Topia/生成Profileレビュー表を出力")]
        static void ReportAllProfiles() => Run();

        public static void Run()
        {
            string[] guids = AssetDatabase.FindAssets("t:StageGenerationProfile");
            if (guids.Length == 0)
            {
                Debug.LogWarning("[StageGenProfile] StageGenerationProfileが見つかりません。");
                return;
            }

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(path);
                if (profile != null) ReportProfile(profile, path);
            }
        }

        static void ReportProfile(StageGenerationProfile profile, string path)
        {
            var lines = new List<string>
            {
                $"[StageGenProfile] profile={profile.name} path={path}",
                $"chunks.start={FormatChunks(profile.startChunks)}",
                $"chunks.middle={FormatChunks(profile.middleChunks)}",
                $"chunks.end={FormatChunks(profile.endChunks)}",
                $"environment.mainRouteLimits={profile.limitMainRouteEnvironment}," +
                    $"windHorizontal<={profile.maxMainRouteWindPush:0.##},windVerticalAccel<={profile.maxMainRouteVerticalWindAcceleration:0.##}," +
                    $"windRise<={profile.maxMainRouteWindRiseSpeed:0.##},cloudStay>={profile.minMainRouteCloudStayTime:0.##}"
            };

            var partsByKind = new Dictionary<StagePartKind, List<StagePart>>();
            if (profile.parts != null)
            {
                foreach (StagePart part in profile.parts)
                {
                    if (part == null) continue;
                    if (!partsByKind.TryGetValue(part.kind, out List<StagePart> list))
                    {
                        list = new List<StagePart>();
                        partsByKind.Add(part.kind, list);
                    }
                    list.Add(part);
                }
            }

            foreach (var pair in partsByKind.OrderBy(x => x.Key))
                lines.Add($"pool.{pair.Key}=count:{pair.Value.Count},weight:{pair.Value.Sum(x => x.weight):0.##}," +
                    $"parts:[{string.Join(",", pair.Value.Select(x => $"{x.name}(w{x.weight:0.##},fp{x.footprintSize},mainBlock{x.blocksMainRoute},special{x.requiresSpecialAction})"))}]");

            var uniqueChunks = new HashSet<StageChunk>();
            AddChunks(uniqueChunks, profile.startChunks);
            AddChunks(uniqueChunks, profile.middleChunks);
            AddChunks(uniqueChunks, profile.endChunks);
            foreach (StageChunk chunk in uniqueChunks.OrderBy(x => x.name))
                AppendChunkSocketReport(lines, chunk, partsByKind);

            Debug.Log(string.Join("\n", lines));
        }

        static string FormatChunks(StageChunk[] chunks)
        {
            if (chunks == null || chunks.Length == 0) return "[]";
            return "[" + string.Join(",", chunks.Where(x => x != null)
                .Select(x => $"{x.name}(difficulty:{x.difficulty},grid:{x.gridSize})")) + "]";
        }

        static void AddChunks(HashSet<StageChunk> destination, StageChunk[] chunks)
        {
            if (chunks == null) return;
            foreach (StageChunk chunk in chunks)
                if (chunk != null) destination.Add(chunk);
        }

        static void AppendChunkSocketReport(List<string> lines, StageChunk chunk,
            Dictionary<StagePartKind, List<StagePart>> partsByKind)
        {
            string prefabPath = AssetDatabase.GetAssetPath(chunk);
            if (string.IsNullOrEmpty(prefabPath))
            {
                lines.Add($"socketReport.{chunk.name}=SKIP(no prefab path)");
                return;
            }

            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(prefabPath);
                StagePartSocket[] sockets = contents.GetComponentsInChildren<StagePartSocket>(true);
                StageRouteDefinition[] routes = contents.GetComponentsInChildren<StageRouteDefinition>(true);
                foreach (var route in routes)
                    lines.Add($"route.{chunk.name}.{route.name}=type:{route.routeType},area:{route.requiredArea?.name ?? "none"}," +
                        $"equipment:{route.requiredEquipment?.name ?? "none"},access:{route.requiredAccess},reward:{route.rewardDescription ?? "none"}");
                foreach (var group in sockets.GroupBy(x => x.kind).OrderBy(x => x.Key))
                {
                    int required = group.Count(x => x.required);
                    float chance = group.Average(x => x.spawnChance);
                    int candidateCount = partsByKind.TryGetValue(group.Key, out List<StagePart> candidates)
                        ? candidates.Count : 0;
                    bool requiredPoolMissing = required > 0 && candidateCount == 0;
                    lines.Add($"socketReport.{chunk.name}.{group.Key}=count:{group.Count()},required:{required}," +
                        $"avgChance:{chance:0.##},poolCandidates:{candidateCount}," +
                        $"requiredPoolMissing:{requiredPoolMissing}");
                }
            }
            catch (System.SystemException exception)
            {
                lines.Add($"socketReport.{chunk.name}=ERROR({exception.GetType().Name}:{exception.Message})");
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
