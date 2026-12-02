using System.Collections.Generic;
using SteamEngineer;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SteamEngineer.EditorTools
{
    /// <summary>
    /// Independent sampled-physics reachability check. It reads live Ground-layer colliders
    /// from generated stages and never calls StageGenerator's route-validation helpers.
    /// </summary>
    public static class StageGenerationPhysicsReachabilityCheck
    {
        const string ProfilePath = "Assets/Data/Areas/WorkshopGenerationProfile.asset";
        const string PlayerPath = "Assets/Prefabs/Player/Player.prefab";
        const int FirstSeed = 1000;
        const int SeedCount = 1000;
        const int RegressionSeed = 806796874;
        const int SeamSeedCount = 128;
        const int ClearanceSeedCount = 128;
        const float SurfaceSampleStep = 0.5f;
        const float Clearance = 0.03f;
        const float MaxFlightTime = 1.25f;
        const float MaxActionFlightTime = 2.5f;
        const float ReleaseInterval = 0.08f;

        sealed class SurfaceNode
        {
            public Vector2 point;
            public Collider2D collider;
        }

        sealed class WindZone
        {
            public Collider2D trigger;
            public Vector2 push;
            public float maxHorizontalPush;
            public float maxVerticalAcceleration;
            public float maxRise;
        }

        [MenuItem("Tools/Tech×Topia/工房ステージ独立到達性チェック（1000 seed×3 stage）")]
        static void RunFromMenu() => RunWorkshopCheck();

        [MenuItem("Tools/Tech×Topia/工房ステージ境界速度チェック（128 seed）")]
        static void RunBoundaryCheckFromMenu() => RunWorkshopBoundaryCheck();

        [MenuItem("Tools/Tech×Topia/工房ステージジャンプ空間チェック（128 seed）")]
        static void RunClearanceCheckFromMenu() => RunWorkshopClearanceCheck();

        public static void RunWorkshopBatch() => RunWorkshopCheck();

        static void RunWorkshopClearanceCheck()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[StageGenClearance] この検査はPlay Mode中に実行してください。先にPlayを押し、再生中にメニューを選んでください。");
                return;
            }

            var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(ProfilePath);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var controller = playerPrefab != null ? playerPrefab.GetComponent<PlayerController>() : null;
            var playerCollider = playerPrefab != null ? playerPrefab.GetComponent<BoxCollider2D>() : null;
            if (profile == null || controller == null || playerCollider == null)
            {
                Debug.LogError($"[StageGenClearance] Missing profile/player collider: profile={profile != null} player={playerCollider != null}");
                return;
            }

            float gravity = Physics2D.gravity.y * controller.gravity;
            if (gravity >= 0f || controller.jumpSpeed <= 0f || controller.moveSpeed <= 0f)
            {
                Debug.LogError("[StageGenClearance] Invalid PlayerController jump or movement values.");
                return;
            }

            int playerLayer = playerPrefab.layer;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int collisionMask = 0;
            for (int layer = 0; layer < 32; layer++)
                if (layer != playerLayer && layer != enemyLayer && !Physics2D.GetIgnoreLayerCollision(playerLayer, layer))
                    collisionMask |= 1 << layer;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(collisionMask);
            filter.useTriggers = false;

            var testScene = SceneManager.CreateScene("StageGenClearancePhysics",
                new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            var physics = testScene.GetPhysicsScene2D();
            if (!physics.IsValid())
            {
                SceneManager.UnloadSceneAsync(testScene);
                Debug.LogError("[StageGenClearance] Could not create an isolated Physics2D scene.");
                return;
            }

            int generatedStages = 0;
            int checkedClearanceColumns = 0;
            int blockedColumns = 0;
            int skippedGapSamples = 0;
            int skippedBoundarySamples = 0;
            int processedSeeds = 0;
            bool cancelled = false;
            var failures = new List<string>();
            var blocked = new List<string>();
            try
            {
                for (int i = 0; i <= ClearanceSeedCount; i++)
                {
                    int seed = i == 0 ? RegressionSeed : 1000 + i - 1;
                    if (EditorUtility.DisplayCancelableProgressBar("工房ステージジャンプ空間チェック",
                        $"seed {seed} ({i + 1}/{ClearanceSeedCount + 1})", (float)i / (ClearanceSeedCount + 1)))
                    {
                        cancelled = true;
                        break;
                    }
                    processedSeeds++;
                    var generated = StageGenerator.TryGenerateForPhysicsAudit(profile, seed, out var report);
                    if (generated == null)
                    {
                        if (failures.Count < 30) failures.Add(seed + ":" + (report.failureReason ?? "GENERATION_FAILED"));
                        continue;
                    }

                    generatedStages++;
                    SceneManager.MoveGameObjectToScene(generated, testScene);
                    Physics2D.SyncTransforms();
                    physics.Simulate(Time.fixedDeltaTime);
                    var chunks = generated.GetComponentsInChildren<StageChunk>(true);
                    var overlapBuffer = new Collider2D[64];
                    var routeGroundColliders = new HashSet<Collider2D>();
                    foreach (var chunk in chunks)
                    {
                        Transform grid = chunk.transform.Find("Grid");
                        Transform ground = grid != null ? grid.Find("Ground") : null;
                        if (ground == null) continue;
                        foreach (var groundCollider in ground.GetComponents<Collider2D>())
                            if (groundCollider) routeGroundColliders.Add(groundCollider);
                    }
                    foreach (var chunk in chunks)
                    {
                        float floorY = chunk.transform.TransformPoint(new Vector3(0f, chunk.routeFloorY, 0f)).y;
                        float leftX = chunk.transform.TransformPoint(Vector3.zero).x;
                        float rightX = leftX + chunk.gridSize.x;
                        for (float startX = leftX + SurfaceSampleStep * 0.5f; startX < rightX; startX += SurfaceSampleStep)
                        {
                            float playerHalfWidth = playerCollider.size.x * 0.5f;
                            if (startX < leftX + playerHalfWidth + 0.05f || startX > rightX - playerHalfWidth - 0.05f)
                            {
                                skippedBoundarySamples++;
                                continue;
                            }
                            if (IsRouteGap(chunk, startX - leftX))
                            {
                                skippedGapSamples++;
                                continue;
                            }
                            checkedClearanceColumns++;
                            if (HasJumpClearanceBlocker(physics, filter, playerCollider, overlapBuffer, routeGroundColliders,
                                startX, floorY, controller.jumpSpeed, gravity,
                                out string blocker, out float blockedAtHeight))
                            {
                                blockedColumns++;
                                if (blocked.Count < 30)
                                    blocked.Add($"{seed}:{chunk.name}:x{startX:F1}:{blocker}@y{blockedAtHeight:F2}");
                            }
                        }
                    }
                    Object.DestroyImmediate(generated);
                    Physics2D.SyncTransforms();
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                SceneManager.UnloadSceneAsync(testScene);
            }

            string result = $"[StageGenClearance] profile={profile.name} seeds={ClearanceSeedCount + 1} " +
                $"processed={processedSeeds}/{ClearanceSeedCount + 1} generated={generatedStages}/{ClearanceSeedCount + 1} " +
                $"checkedClearanceColumns={checkedClearanceColumns} blockedColumns={blockedColumns} " +
                $"skippedGapSamples={skippedGapSamples} skippedBoundarySamples={skippedBoundarySamples} " +
                $"failureSeeds=[{string.Join(",", failures)}] blocked=[{string.Join(",", blocked)}] cancelled={cancelled} " +
                $"body={playerCollider.size} jumpRise={controller.jumpSpeed * controller.jumpSpeed / (2f * -gravity):F2} " +
                $"method=OverheadClearanceColumn_StandingHeadToJumpApex_StagePartsAndGeometry";
            if (cancelled || processedSeeds != ClearanceSeedCount + 1 || blockedColumns > 0 || failures.Count > 0) Debug.LogError(result);
            else Debug.Log(result);
        }

        static bool IsRouteGap(StageChunk chunk, float localX)
        {
            if (chunk.routeGaps == null) return false;
            int cellX = Mathf.FloorToInt(localX);
            foreach (var gap in chunk.routeGaps)
                if (cellX >= gap.x && cellX < gap.x + gap.y) return true;
            return false;
        }

        static bool HasJumpClearanceBlocker(PhysicsScene2D physics,
            ContactFilter2D filter, BoxCollider2D template, Collider2D[] hits, HashSet<Collider2D> routeGroundColliders,
            float startX, float floorY, float jumpSpeed, float gravity,
            out string blockerName, out float blockedAtHeight)
        {
            blockerName = null;
            blockedAtHeight = 0f;
            float jumpRise = jumpSpeed * jumpSpeed / (2f * -gravity);
            if (jumpRise <= 0f) return false;

            // Check only the headroom above a standing player. The route floor and
            // low obstacles below the player's standing head are not ceiling blockers.
            float standingHeadY = floorY + template.size.y + 0.08f;
            float columnHeight = jumpRise;
            var center = new Vector2(startX, standingHeadY + columnHeight * 0.5f);
            int count = physics.OverlapBox(center, new Vector2(template.size.x, columnHeight), 0f, filter, hits);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit || routeGroundColliders.Contains(hit) || hit.isTrigger || hit.GetComponentInParent<Health>() != null ||
                    (hit.attachedRigidbody != null && hit.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic)) continue;
                blockerName = hit.name;
                blockedAtHeight = hit.bounds.min.y;
                return true;
            }
            return false;
        }

        static void RunWorkshopBoundaryCheck()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[StageGenSeamCheck] この検査はPlay Mode中に実行してください。先にPlayを押し、再生中にメニューを選んでください。");
                return;
            }

            var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(ProfilePath);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var controller = playerPrefab != null ? playerPrefab.GetComponent<PlayerController>() : null;
            var sourceCollider = playerPrefab != null ? playerPrefab.GetComponent<BoxCollider2D>() : null;
            if (profile == null || controller == null || sourceCollider == null)
            {
                Debug.LogError($"[StageGenSeamCheck] Missing profile/player collider: profile={profile != null} player={sourceCollider != null}");
                return;
            }

            int playerLayer = playerPrefab.layer;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int collisionMask = 0;
            for (int layer = 0; layer < 32; layer++)
                if (layer != playerLayer && layer != enemyLayer && !Physics2D.GetIgnoreLayerCollision(playerLayer, layer))
                    collisionMask |= 1 << layer;

            var testScene = SceneManager.CreateScene("StageGenBoundaryPhysics",
                new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            var physics = testScene.GetPhysicsScene2D();
            if (!physics.IsValid())
            {
                SceneManager.UnloadSceneAsync(testScene);
                Debug.LogError("[StageGenSeamCheck] Could not create an isolated Physics2D scene.");
                return;
            }

            int generatedStages = 0;
            int seamTests = 0;
            int stalledSeams = 0;
            int incompletePasses = 0;
            int skippedNonLevel = 0;
            int maxSlowFrames = 0;
            int processedSeeds = 0;
            bool cancelled = false;
            var failures = new List<string>();
            var stalls = new List<string>();
            var incomplete = new List<string>();
            try
            {
                for (int i = 0; i <= SeamSeedCount; i++)
                {
                    int seed = i == 0 ? RegressionSeed : 1000 + i - 1;
                    if (EditorUtility.DisplayCancelableProgressBar("工房ステージ境界速度チェック",
                        $"seed {seed} ({i + 1}/{SeamSeedCount + 1})", (float)i / (SeamSeedCount + 1)))
                    {
                        cancelled = true;
                        break;
                    }
                    processedSeeds++;

                    var generated = StageGenerator.TryGenerateForPhysicsAudit(profile, seed, out var report);
                    if (generated == null)
                    {
                        if (failures.Count < 30) failures.Add(seed + ":" + (report.failureReason ?? "GENERATION_FAILED"));
                        continue;
                    }

                    generatedStages++;
                    SceneManager.MoveGameObjectToScene(generated, testScene);
                    Physics2D.SyncTransforms();
                    physics.Simulate(Time.fixedDeltaTime);
                    var chunks = generated.GetComponentsInChildren<StageChunk>(true);
                    DisableNonChunkFloorColliders(generated, chunks);
                    for (int c = 0; c < chunks.Length - 1; c++)
                    {
                        var left = chunks[c];
                        var right = chunks[c + 1];
                        float leftFloor = left.transform.TransformPoint(new Vector3(0f, left.routeFloorY, 0f)).y;
                        float rightFloor = right.transform.TransformPoint(new Vector3(0f, right.routeFloorY, 0f)).y;
                        if (Mathf.Abs(leftFloor - rightFloor) > 0.05f || HasGapAtEdge(left, false) || HasGapAtEdge(right, true))
                        {
                            skippedNonLevel++;
                            continue;
                        }

                        float seamX = left.exit.position.x;
                        foreach (int direction in new[] { -1, 1 })
                        {
                            seamTests++;
                            if (!MeasureSeamPass(physics, testScene, sourceCollider, playerLayer,
                                controller.moveSpeed, controller.gravity, seamX, leftFloor, direction,
                                out int slowFrames, out bool crossed))
                            {
                                string detail = $"{seed}:seam{c}:{(direction < 0 ? "RtoL" : "LtoR")}:slow{slowFrames}";
                                if (slowFrames >= 2)
                                {
                                    stalledSeams++;
                                    if (stalls.Count < 30) stalls.Add(detail);
                                }
                                else
                                {
                                    incompletePasses++;
                                    if (incomplete.Count < 30) incomplete.Add(detail + $":crossed{crossed}");
                                }
                            }
                            maxSlowFrames = Mathf.Max(maxSlowFrames, slowFrames);
                        }
                    }
                    Object.DestroyImmediate(generated);
                    Physics2D.SyncTransforms();
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                SceneManager.UnloadSceneAsync(testScene);
            }

            string result = $"[StageGenSeamCheck] profile={profile.name} seeds={SeamSeedCount + 1} processed={processedSeeds}/{SeamSeedCount + 1} " +
                      $"generated={generatedStages}/{SeamSeedCount + 1} seamTests={seamTests} stalledSeams={stalledSeams} " +
                      $"incompletePasses={incompletePasses} skippedNonLevel={skippedNonLevel} maxSlowFrames={maxSlowFrames} " +
                      $"failureSeeds=[{string.Join(",", failures)}] stalled=[{string.Join(",", stalls)}] incomplete=[{string.Join(",", incomplete)}] " +
                      $"cancelled={cancelled} threshold=2consecutiveFramesBelowHalfSpeed method=DynamicPlayerBoxColliderBot_FloorOnly";
            if (cancelled || processedSeeds != SeamSeedCount + 1 || stalledSeams > 0 || incompletePasses > 0 || failures.Count > 0) Debug.LogError(result);
            else Debug.Log(result);
        }

        static bool HasGapAtEdge(StageChunk chunk, bool leftEdge)
        {
            if (chunk.routeGaps == null) return false;
            int edgeX = leftEdge ? 0 : chunk.gridSize.x - 1;
            foreach (var gap in chunk.routeGaps)
                if (edgeX >= gap.x && edgeX < gap.x + gap.y) return true;
            return false;
        }

        static void DisableNonChunkFloorColliders(GameObject generated, StageChunk[] chunks)
        {
            var floorColliders = new HashSet<Collider2D>();
            foreach (var chunk in chunks)
            {
                Transform grid = chunk.transform.Find("Grid");
                Transform ground = grid != null ? grid.Find("Ground") : null;
                if (ground == null) continue;
                foreach (var collider in ground.GetComponents<Collider2D>())
                    if (collider) floorColliders.Add(collider);
            }

            foreach (var collider in generated.GetComponentsInChildren<Collider2D>(true))
                if (collider && !floorColliders.Contains(collider)) collider.enabled = false;
        }

        static bool MeasureSeamPass(PhysicsScene2D physics, Scene scene, BoxCollider2D template,
            int playerLayer, float speed, float gravityScale, float seamX, float floorY,
            int direction, out int maxSlowFrames, out bool crossed)
        {
            const int maxFrames = 90;
            const float halfSpeedRatio = 0.5f;
            const int stallFrames = 2;
            var bot = new GameObject("StageGenSeamBot");
            SceneManager.MoveGameObjectToScene(bot, scene);
            bot.layer = playerLayer;
            var body = bot.AddComponent<Rigidbody2D>();
            body.gravityScale = gravityScale;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var collider = bot.AddComponent<BoxCollider2D>();
            collider.size = template.size;
            collider.offset = template.offset;
            collider.sharedMaterial = template.sharedMaterial;
            float y = floorY + collider.size.y * 0.5f + 0.08f - collider.offset.y;
            body.position = new Vector2(seamX - direction * 1.5f, y);
            Physics2D.SyncTransforms();

            int consecutiveSlow = 0;
            maxSlowFrames = 0;
            crossed = false;
            float dt = Mathf.Max(0.005f, Time.fixedDeltaTime);
            for (int frame = 0; frame < maxFrames; frame++)
            {
                var velocity = body.linearVelocity;
                body.linearVelocity = new Vector2(direction * speed, velocity.y);
                physics.Simulate(dt);
                float x = body.position.x;
                if (Mathf.Abs(x - seamX) <= 0.75f)
                {
                    if (Mathf.Abs(body.linearVelocity.x) < speed * halfSpeedRatio)
                    {
                        consecutiveSlow++;
                        maxSlowFrames = Mathf.Max(maxSlowFrames, consecutiveSlow);
                    }
                    else consecutiveSlow = 0;
                }
                if (direction * (x - seamX) >= 0.75f) { crossed = true; break; }
                if (direction * (x - seamX) < -2f) break;
            }

            bool passed = crossed && maxSlowFrames < stallFrames;
            Object.DestroyImmediate(bot);
            Physics2D.SyncTransforms();
            return passed;
        }

        static void RunWorkshopCheck()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[StageGenReachability] この検査はPlay Mode中に実行してください。先にPlayを押し、再生中にメニューを選んでください。");
                return;
            }

            var profile = AssetDatabase.LoadAssetAtPath<StageGenerationProfile>(ProfilePath);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            if (profile == null || playerPrefab == null)
            {
                Debug.LogError($"[StageGenReachability] Missing profile/player: profile={profile != null} player={playerPrefab != null}");
                return;
            }

            var controller = playerPrefab.GetComponent<PlayerController>();
            var body = playerPrefab.GetComponent<BoxCollider2D>();
            var rigidbody = playerPrefab.GetComponent<Rigidbody2D>();
            if (controller == null || body == null || rigidbody == null)
            {
                Debug.LogError("[StageGenReachability] Player requires PlayerController, BoxCollider2D and Rigidbody2D.");
                return;
            }

            var physicsSceneObject = SceneManager.CreateScene("StageGenReachabilityPhysics",
                new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            var physics = physicsSceneObject.GetPhysicsScene2D();
            if (!physics.IsValid())
            {
                SceneManager.UnloadSceneAsync(physicsSceneObject);
                Debug.LogError("[StageGenReachability] Could not create an isolated Physics2D scene.");
                return;
            }

            int collisionMask = 0;
            int playerLayer = playerPrefab.layer;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            for (int layer = 0; layer < 32; layer++)
                if (layer != playerLayer && layer != enemyLayer && !Physics2D.GetIgnoreLayerCollision(playerLayer, layer))
                    collisionMask |= 1 << layer;
            var collisionFilter = new ContactFilter2D();
            collisionFilter.SetLayerMask(collisionMask);
            collisionFilter.useTriggers = false;
            const int stageCount = 3;
            var failures = new List<string>[stageCount];
            var unreachable = new List<string>[stageCount];
            var generatedCount = new int[stageCount];
            var unreachableCount = new int[stageCount];
            var missingGeometryCount = new int[stageCount];
            var environmentFailureCount = new int[stageCount];
            var processedCount = new int[stageCount];
            bool cancelled = false;
            for (int stageIndex = 0; stageIndex < stageCount; stageIndex++)
            {
                failures[stageIndex] = new List<string>();
                unreachable[stageIndex] = new List<string>();
            }
            try
            {
                int samplesPerStage = SeedCount + 1;
                int total = samplesPerStage * stageCount;
                int overallProcessed = 0;
                for (int stageIndex = 0; stageIndex < stageCount && !cancelled; stageIndex++)
                {
                    for (int i = -1; i < SeedCount; i++)
                    {
                        int runSeed = i < 0 ? RegressionSeed : FirstSeed + i;
                        int stageSeed = unchecked(runSeed + (stageIndex + 1) * 10007 + stageIndex);
                        if (EditorUtility.DisplayCancelableProgressBar("工房ステージ独立到達性チェック",
                            $"stage {stageIndex}, runSeed {runSeed} ({overallProcessed + 1}/{total})", (float)overallProcessed / total))
                        {
                            cancelled = true;
                            break;
                        }
                        CheckSeed(profile, physicsSceneObject, physics, collisionMask, collisionFilter, controller, body, rigidbody,
                            stageSeed, $"run{runSeed}/stageSeed{stageSeed}", ref generatedCount[stageIndex],
                            ref unreachableCount[stageIndex], ref missingGeometryCount[stageIndex],
                            ref environmentFailureCount[stageIndex], failures[stageIndex], unreachable[stageIndex]);
                        processedCount[stageIndex]++;
                        overallProcessed++;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                SceneManager.UnloadSceneAsync(physicsSceneObject);
            }

            for (int stageIndex = 0; stageIndex < stageCount; stageIndex++)
            {
                string result = $"[StageGenReachability] profile={profile.name} stage={stageIndex} " +
                    $"regressionRunSeed={RegressionSeed} runSeeds={FirstSeed}..{FirstSeed + SeedCount - 1} processed={processedCount[stageIndex]}/{SeedCount + 1} " +
                    $"generated={generatedCount[stageIndex]} unreachable={unreachableCount[stageIndex]} " +
                    $"missingGeometry={missingGeometryCount[stageIndex]} environmentFailures={environmentFailureCount[stageIndex]} " +
                    $"failureSeeds=[{string.Join(",", failures[stageIndex])}] " +
                    $"unreachableSeeds=[{string.Join(",", unreachable[stageIndex])}] cancelled={cancelled} " +
                    $"method=ColliderSurfaceGraph+BoxCastJumpDoubleJumpDashEnergyRecoveryAndWind";
                if (!cancelled && processedCount[stageIndex] == SeedCount + 1 && unreachableCount[stageIndex] == 0 &&
                    missingGeometryCount[stageIndex] == 0 && environmentFailureCount[stageIndex] == 0 &&
                    generatedCount[stageIndex] == SeedCount + 1) Debug.Log(result);
                else Debug.LogError(result);
            }
        }

        static void CheckSeed(StageGenerationProfile profile, Scene physicsSceneObject, PhysicsScene2D physics,
            int collisionMask, ContactFilter2D collisionFilter,
            PlayerController controller, BoxCollider2D playerCollider, Rigidbody2D playerBody, int seed, string seedLabel,
            ref int generatedCount, ref int unreachableCount, ref int missingGeometryCount,
            ref int environmentFailureCount, List<string> failures, List<string> unreachableSeeds)
        {
            GameObject generated = StageGenerator.TryGenerateForPhysicsAudit(profile, seed, out var report);
            if (generated == null)
            {
                if (failures.Count < 30) failures.Add(seedLabel + ":" + (report.failureReason ?? "GENERATION_FAILED"));
                return;
            }

            SceneManager.MoveGameObjectToScene(generated, physicsSceneObject);
            Physics2D.SyncTransforms();
            physics.Simulate(Time.fixedDeltaTime);
            var colliders = generated.GetComponentsInChildren<Collider2D>(true);
            var goal = generated.GetComponentInChildren<StageGoal>(true);
            var goalCollider = goal != null ? goal.GetComponentInChildren<Collider2D>(true) : null;
            var spawn = report.playerSpawn;
            if (goalCollider == null || spawn == null)
            {
                missingGeometryCount++;
                if (failures.Count < 30) failures.Add(seedLabel + ":SPAWN_OR_GOAL_MISSING");
                Object.DestroyImmediate(generated);
                return;
            }

            var windZones = new List<WindZone>();
            bool enforceEnvironmentLimits = profile.limitMainRouteEnvironment;
            foreach (var route in generated.GetComponentsInChildren<StageRouteDefinition>(true))
            {
                if (route.routeType != StageRouteType.OptionalRewardRoute) continue;
                foreach (var optionalCollider in route.GetComponentsInChildren<Collider2D>(true))
                {
                    if (optionalCollider == null || !optionalCollider.enabled) continue;
                    optionalCollider.enabled = false;
                }
            }
            Physics2D.SyncTransforms();
            foreach (var current in generated.GetComponentsInChildren<AirCurrent>(true))
            {
                var trigger = current.GetComponent<Collider2D>();
                var routeSection = current.GetComponentInParent<StageRouteDefinition>();
                bool isOptional = routeSection != null && routeSection.routeType == StageRouteType.OptionalRewardRoute;
                if (enforceEnvironmentLimits && !isOptional &&
                    (current.maxHorizontalPush > profile.maxMainRouteWindPush + 0.001f ||
                     current.maxVerticalAcceleration > profile.maxMainRouteVerticalWindAcceleration + 0.001f ||
                     current.maxRise > profile.maxMainRouteWindRiseSpeed + 0.001f))
                {
                    environmentFailureCount++;
                    if (failures.Count < 30) failures.Add(seedLabel + ":MAIN_ROUTE_WIND_LIMIT_EXCEEDED_" + current.name);
                }
                if (trigger != null && trigger.isTrigger && !isOptional)
                    windZones.Add(new WindZone
                    {
                        trigger = trigger,
                        push = current.push,
                        maxHorizontalPush = current.maxHorizontalPush,
                        maxVerticalAcceleration = current.maxVerticalAcceleration,
                        maxRise = current.maxRise
                    });
            }
            if (enforceEnvironmentLimits)
            {
                foreach (var cloud in generated.GetComponentsInChildren<CloudPlatform>(true))
                {
                    var routeSection = cloud.GetComponentInParent<StageRouteDefinition>();
                    if (routeSection != null && routeSection.routeType == StageRouteType.OptionalRewardRoute) continue;
                    var cloudCollider = cloud.GetComponent<Collider2D>();
                    float width = cloudCollider != null ? cloudCollider.bounds.size.x : 0f;
                    float requiredStay = Mathf.Max(profile.minMainRouteCloudStayTime, width / Mathf.Max(0.1f, controller.moveSpeed) + 0.25f);
                    if (cloud.stayTime + 0.001f < requiredStay)
                    {
                        environmentFailureCount++;
                        if (failures.Count < 30) failures.Add(seedLabel + $":MAIN_ROUTE_CLOUD_STAY_TOO_SHORT_{cloud.name}_{cloud.stayTime:F2}LT{requiredStay:F2}");
                    }
                }
            }
            var solids = new List<Collider2D>();
            Bounds bounds = new Bounds();
            bool hasBounds = false;
            foreach (var collider in colliders)
            {
                var routeSection = collider ? collider.GetComponentInParent<StageRouteDefinition>() : null;
                if (routeSection != null && routeSection.routeType == StageRouteType.OptionalRewardRoute) continue;
                if (!collider || !collider.enabled || !collider.gameObject.activeInHierarchy || collider.isTrigger ||
                (collisionMask & (1 << collider.gameObject.layer)) == 0 || collider.GetComponentInParent<Health>() != null ||
                (collider.attachedRigidbody != null && collider.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic)) continue;
                solids.Add(collider);
                if (!hasBounds) { bounds = collider.bounds; hasBounds = true; }
                else bounds.Encapsulate(collider.bounds);
            }

            var result = hasBounds
                ? IsGoalReachable(physics, solids, bounds, goalCollider.bounds, spawn.position,
                    playerCollider.size, controller.moveSpeed, controller.jumpSpeed,
                    Physics2D.gravity.y * playerBody.gravityScale, collisionFilter,
                    controller.dashSpeed, controller.dashTime, controller.dashCost, controller.airJumpCost,
                    controller.GetComponent<Energy>() != null ? controller.GetComponent<Energy>().max : 100f,
                    controller.GetComponent<Energy>() != null ? controller.GetComponent<Energy>().regenPerSec : 20f,
                    controller.GetComponent<Energy>() != null ? controller.GetComponent<Energy>().regenDelay : 0.6f,
                    windZones)
                : (false, false);
            generatedCount++;
            if (!result.Item2) missingGeometryCount++;
            else if (!result.Item1)
            {
                unreachableCount++;
                if (unreachableSeeds.Count < 30) unreachableSeeds.Add(seedLabel);
            }
            Object.DestroyImmediate(generated);
            Physics2D.SyncTransforms();
        }

        static (bool reachable, bool geometryValid) IsGoalReachable(PhysicsScene2D physics,
            List<Collider2D> solids, Bounds bounds, Bounds goal, Vector2 spawn,
            Vector2 bodySize, float moveSpeed, float jumpSpeed, float gravity, ContactFilter2D collisionFilter,
            float dashSpeed, float dashTime, float dashCost, float airJumpCost,
            float energyCapacity, float energyRegen, float energyRegenDelay, List<WindZone> windZones)
        {
            if (solids.Count == 0 || bodySize.x <= 0f || bodySize.y <= 0f || gravity >= 0f) return (false, false);
            float castDistance = bounds.size.y + bodySize.y + 8f;
            var hitBuffer = new RaycastHit2D[64];
            var nodes = new List<SurfaceNode>();
            for (float x = bounds.min.x + SurfaceSampleStep * 0.5f; x < bounds.max.x; x += SurfaceSampleStep)
            {
                int count = physics.Raycast(new Vector2(x, bounds.max.y + 1f), Vector2.down, castDistance, collisionFilter, hitBuffer);
                for (int h = 0; h < count; h++)
                {
                    var hit = hitBuffer[h];
                    if (!hit.collider || hit.normal.y < 0.65f) continue;
                    if (FindNode(nodes, hit.collider, x, hit.point.y, SurfaceSampleStep * 0.25f) == null)
                        nodes.Add(new SurfaceNode { point = new Vector2(x, hit.point.y), collider = hit.collider });
                }
            }
            if (nodes.Count == 0) return (false, false);

            int startHitCount = physics.Raycast(spawn + Vector2.up * bodySize.y, Vector2.down, castDistance, collisionFilter, hitBuffer);
            RaycastHit2D startHit = startHitCount > 0 ? hitBuffer[0] : default;
            if (!startHit.collider || startHit.normal.y < 0.65f) return (false, false);
            var start = FindNode(nodes, startHit.collider, spawn.x, startHit.point.y, SurfaceSampleStep);
            if (start == null) return (false, false);

            float halfHeight = bodySize.y * 0.5f;
            var queue = new Queue<SurfaceNode>();
            var visited = new HashSet<SurfaceNode>();
            queue.Enqueue(start); visited.Add(start);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                var standCenter = new Vector2(current.point.x, current.point.y + halfHeight + Clearance);
                if (TouchesGoal(standCenter, bodySize, goal)) return (true, true);
                bool ordinaryRouteAdvanced = false;
                foreach (var next in nodes)
                {
                    if (visited.Contains(next) ||
                        Mathf.Abs(next.point.y - current.point.y) > 0.04f ||
                        Mathf.Abs(next.point.x - current.point.x) > SurfaceSampleStep + 0.001f) continue;
                    var delta = new Vector2(next.point.x - current.point.x, 0f);
                    if (delta.sqrMagnitude > 0f && !IsBlocked(physics, standCenter, bodySize, delta, collisionFilter, hitBuffer))
                    { visited.Add(next); queue.Enqueue(next); ordinaryRouteAdvanced = true; }
                }

                for (int dir = -1; dir <= 1; dir += 2)
                {
                    for (float release = 0f; release <= jumpSpeed / -gravity; release += ReleaseInterval)
                    {
                        var landing = TraceJump(physics, current, dir, release, goal, bodySize,
                            moveSpeed, jumpSpeed, gravity, collisionFilter, bounds, nodes, hitBuffer, windZones);
                        if (landing == null || visited.Contains(landing)) continue;
                        visited.Add(landing); queue.Enqueue(landing); ordinaryRouteAdvanced = true;
                    }
                }

                // A character can wait on a stable surface for energy regeneration. Every
                // sampled action sequence is capped by base energy, so this stays valid even
                // for the least upgraded equipment set. The graph allows waiting between edges.
                if (!ordinaryRouteAdvanced && energyCapacity > 0f && energyRegen > 0f && energyRegenDelay >= 0f)
                {
                    float[] airJumpTimes = { 0.35f, 0.65f };
                    float[] dashTimes = { 0.15f, 0.40f };
                    float[] releaseTimes = { 0f, 0.12f, 0.24f, 0.40f };
                    for (int dir = -1; dir <= 1; dir += 2)
                    foreach (float release in releaseTimes)
                    {
                        TryActionLanding(-1f, -1f, 0f);
                        if (airJumpCost <= energyCapacity)
                            foreach (float airAt in airJumpTimes) TryActionLanding(airAt, -1f, airJumpCost);
                        if (dashCost <= energyCapacity)
                            foreach (float dashAt in dashTimes) TryActionLanding(-1f, dashAt, dashCost);
                        if (airJumpCost + dashCost <= energyCapacity)
                            foreach (float airAt in airJumpTimes)
                            foreach (float dashAt in dashTimes)
                                if (Mathf.Abs(airAt - dashAt) > dashTime)
                                    TryActionLanding(airAt, dashAt, airJumpCost + dashCost);

                        void TryActionLanding(float airAt, float dashAt, float energyCost)
                        {
                            if (energyCost > energyCapacity) return;
                            var landing = TraceJumpWithActions(physics, current, dir, release, airAt, dashAt,
                                goal, bodySize, moveSpeed, jumpSpeed, gravity, dashSpeed, dashTime,
                                collisionFilter, bounds, nodes, hitBuffer, windZones);
                            if (landing == null || visited.Contains(landing)) return;
                            visited.Add(landing); queue.Enqueue(landing);
                        }
                    }
                }
            }
            return (false, true);
        }

        static SurfaceNode TraceJump(PhysicsScene2D physics, SurfaceNode source, int direction, float releaseAt,
            Bounds goal, Vector2 bodySize, float moveSpeed, float jumpSpeed, float gravity, ContactFilter2D collisionFilter,
            Bounds stageBounds, List<SurfaceNode> nodes, RaycastHit2D[] hitBuffer, List<WindZone> windZones)
        {
            float dt = Mathf.Max(0.005f, Time.fixedDeltaTime);
            float halfHeight = bodySize.y * 0.5f;
            var previous = new Vector2(source.point.x, source.point.y + halfHeight + Clearance);
            float y = previous.y;
            float vy = jumpSpeed;
            bool released = false;
            for (float t = 0f; t < MaxFlightTime; t += dt)
            {
                if (!released && t >= releaseAt) { vy *= 0.5f; released = true; }
                Vector2 wind = WindAt(previous, windZones, out float windMaxRise);
                vy += (gravity + wind.y) * dt;
                if (wind.y > 0f) vy = Mathf.Min(vy, windMaxRise);
                y += vy * dt;
                var next = new Vector2(previous.x + (direction * moveSpeed + wind.x) * dt, y);
                if (next.x < stageBounds.min.x - 1f || next.x > stageBounds.max.x + 1f) return null;
                var delta = next - previous;
                float distance = delta.magnitude;
                if (distance > 0f)
                {
                    int count = physics.BoxCast(previous, bodySize, 0f, delta / distance, distance, collisionFilter, hitBuffer);
                    if (count > 0)
                    {
                        var hit = hitBuffer[0];
                        if (hit.collider && hit.normal.y > 0.65f && vy <= 0f)
                        {
                            var landing = FindNode(nodes, hit.collider, hit.centroid.x, hit.point.y, SurfaceSampleStep * 1.1f);
                            if (landing == null)
                            {
                                landing = new SurfaceNode { point = new Vector2(hit.centroid.x, hit.point.y), collider = hit.collider };
                                nodes.Add(landing);
                            }
                            return landing;
                        }
                        return null;
                    }
                }
                if (TouchesGoal(next, bodySize, goal)) return new SurfaceNode { point = next, collider = null };
                previous = next;
            }
            return null;
        }

        static SurfaceNode TraceJumpWithActions(PhysicsScene2D physics, SurfaceNode source, int direction,
            float releaseAt, float airJumpAt, float dashAt, Bounds goal, Vector2 bodySize,
            float moveSpeed, float jumpSpeed, float gravity, float dashSpeed, float dashTime,
            ContactFilter2D collisionFilter, Bounds stageBounds, List<SurfaceNode> nodes, RaycastHit2D[] hitBuffer,
            List<WindZone> windZones)
        {
            float dt = Mathf.Max(0.005f, Time.fixedDeltaTime);
            float halfHeight = bodySize.y * 0.5f;
            var previous = new Vector2(source.point.x, source.point.y + halfHeight + Clearance);
            float y = previous.y;
            float vy = jumpSpeed;
            float dashRemaining = 0f;
            float currentJumpReleaseAt = releaseAt;
            bool jumpReleased = false;
            bool airJumpUsed = false;
            bool dashUsed = false;

            for (float t = 0f; t < MaxActionFlightTime; t += dt)
            {
                if (dashAt >= 0f && !dashUsed && t >= dashAt)
                {
                    dashUsed = true;
                    dashRemaining = dashTime;
                    vy = 0f;
                }
                if (dashRemaining <= 0f && airJumpAt >= 0f && !airJumpUsed && t >= airJumpAt)
                {
                    airJumpUsed = true;
                    vy = jumpSpeed;
                    currentJumpReleaseAt = t + 0.12f;
                    jumpReleased = false;
                }

                float deltaX;
                if (dashRemaining > 0f)
                {
                    deltaX = direction * dashSpeed * dt;
                    dashRemaining = Mathf.Max(0f, dashRemaining - dt);
                }
                else
                {
                    if (!jumpReleased && t >= currentJumpReleaseAt)
                    {
                        vy *= 0.5f;
                        jumpReleased = true;
                    }
                    Vector2 wind = WindAt(previous, windZones, out float windMaxRise);
                    vy += (gravity + wind.y) * dt;
                    if (wind.y > 0f) vy = Mathf.Min(vy, windMaxRise);
                    y += vy * dt;
                    deltaX = (direction * moveSpeed + wind.x) * dt;
                }

                var next = new Vector2(previous.x + deltaX, y);
                if (next.x < stageBounds.min.x - 1f || next.x > stageBounds.max.x + 1f) return null;
                var delta = next - previous;
                float distance = delta.magnitude;
                if (distance > 0f)
                {
                    int count = physics.BoxCast(previous, bodySize, 0f, delta / distance, distance, collisionFilter, hitBuffer);
                    if (count > 0)
                    {
                        var hit = hitBuffer[0];
                        if (hit.collider && hit.normal.y > 0.65f && vy <= 0f)
                        {
                            var landing = FindNode(nodes, hit.collider, hit.centroid.x, hit.point.y, SurfaceSampleStep * 1.1f);
                            if (landing == null)
                            {
                                landing = new SurfaceNode { point = new Vector2(hit.centroid.x, hit.point.y), collider = hit.collider };
                                nodes.Add(landing);
                            }
                            return landing;
                        }
                        return null;
                    }
                }
                if (TouchesGoal(next, bodySize, goal)) return new SurfaceNode { point = next, collider = null };
                previous = next;
            }
            return null;
        }

        static Vector2 WindAt(Vector2 position, List<WindZone> windZones, out float maxRise)
        {
            Vector2 wind = Vector2.zero;
            maxRise = 8f;
            foreach (var zone in windZones)
            {
                if (zone.trigger == null || !zone.trigger.bounds.Contains(position)) continue;
                wind.x += Mathf.Clamp(zone.push.x, -zone.maxHorizontalPush, zone.maxHorizontalPush);
                wind.y += Mathf.Clamp(zone.push.y, -zone.maxVerticalAcceleration, zone.maxVerticalAcceleration);
                maxRise = Mathf.Min(maxRise, zone.maxRise);
            }
            return wind;
        }

        static bool IsBlocked(PhysicsScene2D physics, Vector2 origin, Vector2 size, Vector2 delta,
            ContactFilter2D filter, RaycastHit2D[] hits)
        {
            float distance = delta.magnitude;
            if (distance <= 0f) return false;
            return physics.BoxCast(origin, size, 0f, delta / distance, distance, filter, hits) > 0;
        }

        static SurfaceNode FindNode(List<SurfaceNode> nodes, Collider2D collider, float x, float y, float tolerance)
        {
            SurfaceNode best = null;
            float bestDistance = float.MaxValue;
            foreach (var node in nodes)
            {
                if (node.collider != collider) continue;
                float dx = Mathf.Abs(node.point.x - x);
                float dy = Mathf.Abs(node.point.y - y);
                if (dx > tolerance || dy > 0.12f) continue;
                float distance = dx + dy;
                if (distance < bestDistance) { best = node; bestDistance = distance; }
            }
            return best;
        }

        static bool TouchesGoal(Vector2 center, Vector2 bodySize, Bounds goal)
        {
            var player = new Bounds(center, bodySize);
            return player.Intersects(goal);
        }
    }
}
