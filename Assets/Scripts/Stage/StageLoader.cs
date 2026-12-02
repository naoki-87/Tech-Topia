using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;
namespace SteamEngineer
{
    // Stage シーンに配置。エリアの通常ステージPrefab(ランダム)またはボスPrefabを生成し、"PlayerSpawn" にプレイヤーを出す
    public class StageLoader : MonoBehaviour
    {
        public GameObject playerPrefab;
        void Start()
        {
            var run = GameManager.Instance.Run; var area = run.current;
            Transform playerSpawn = null;
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = area.backgroundColor; }
            if (area.background != null && Camera.main != null)
            {
                var go = new GameObject("Background");
                go.transform.SetParent(Camera.main.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, 10f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = area.background; sr.sortingOrder = -10;
                go.AddComponent<ParallaxBackground>();
            }
            if (run.IsBossStage)
                Instantiate(area.bossStagePrefab);
            else
            {
                int seed = unchecked(run.generationSeed + (run.stagesCleared + 1) * 10007 + run.stageIndex);
                var timer = Stopwatch.StartNew();
                var report = new StageGenerationReport();
                GameObject generated = null;
                if (area.generatedStages != null)
                    generated = StageGenerator.TryGenerate(area.generatedStages, seed, out report);
                else
                    report.failureReason = "PROFILE_MISSING";

                string result;
                if (generated == null)
                {
                    if (area.stagePrefabs != null && area.stagePrefabs.Length > 0)
                    {
                        Instantiate(area.stagePrefabs[Random.Range(0, area.stagePrefabs.Length)]);
                        result = $"FALLBACK({report.failureReason ?? "GENERATION_FAILED"})";
                    }
                    else
                    {
                        result = $"FALLBACK({report.failureReason ?? "GENERATION_FAILED"}|NO_LEGACY_PREFAB)";
                        Debug.LogError($"Area {area.name} に通常ステージPrefabも生成プロファイルもありません");
                    }
                }
                else result = "OK";
                if (generated != null) playerSpawn = report.playerSpawn;

                timer.Stop();
                string chunks = string.Join(",", report.chunkNames);
                string skipped = string.Join(",", report.skippedSockets);
                Debug.Log($"[StageGen] runSeed={run.generationSeed} stageSeed={seed} area={area.name} stage={run.stageIndex} chunks=[{chunks}] parts={{Enemy:{report.enemyCount},Gimmick:{report.gimmickCount},Platform:{report.platformCount},Obstacle:{report.obstacleCount},Wall:{report.wallCount}}} optionalRewardRoutes={report.optionalRewardRouteCount} skipped=[{skipped}] result={result} ms={timer.ElapsedMilliseconds}");
            }
            Debug.Log($"[難易度] 装備パワー {run.EquipPower()} → 敵HP ×{GameManager.Instance.EnemyHpMul:0.00} / ダメージ +{GameManager.Instance.EnemyDmgBonus}");
            if (playerSpawn == null)
            {
                var spawn = GameObject.Find("PlayerSpawn");
                if (spawn != null) playerSpawn = spawn.transform;
            }
            Instantiate(playerPrefab, playerSpawn ? playerSpawn.position : Vector3.zero, Quaternion.identity);
        }
    }
}
