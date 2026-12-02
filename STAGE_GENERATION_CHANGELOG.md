# ステージ生成 更新履歴

このファイルは進捗の履歴を記録する。現在の状態と作業手順は [CLAUDE_STAGE_GENERATION_HANDOFF.md](CLAUDE_STAGE_GENERATION_HANDOFF.md)、全体状況は [PROJECT_STATUS.md](PROJECT_STATUS.md) を参照。

## 2026-12-02

- Unity Play Modeで拡張版`StageGenerationPhysicsReachabilityCheck`を実行。回帰run seed `806796874`とrun seed `1000..1999`をstage 0〜2別に処理し、各1,001/1,001生成。全stageで`unreachable=0`、`missingGeometry=0`、`environmentFailures=0`、`failureSeeds=[]`、`unreachableSeeds=[]`、`cancelled=False`。手法は`ColliderSurfaceGraph+BoxCastJumpDoubleJumpDashEnergyRecoveryAndWind`。ユーザーが実ステージ進行も想定どおりと確認。
- Unity Editorから`Tools/Tech×Topia/生成Profileレビュー表を出力`を実行。工房Profileは開始2／中間6／終了2部屋、全室12×8セル、難易度値0〜5。部品候補はEnemy／Gimmick／Obstacle／Platform／Wall各1種類。出力された全必須socketで`poolCandidates=1`、`requiredPoolMissing=False`。負荷スコア自体は算出しない。
- ユーザーが飛行船ステージの上昇気流を確認し、すべて正常に機能すると報告。工房生成Profileの風・雲上限は引き続き無効。
- Claudeから任意報酬ルート仕様案を受領。未承認の提案資料としてプロジェクトへ保存。報酬ポケット方式、属性ゲート、初期報酬、出現率、R1〜R4検査案はユーザー合意前のため決定事項へ入れず、コード変更もしない。
- M0コード確認：`StageRouteDefinition`は宣言データの検証と装備参照までで、ゲーム内ゲート／報酬処理は未実装。`ElementGimmick`は一度だけ起動しUnityEventを呼ぶ一方、既定で素材3を付与する。SteamBoostはelement／energyCost／cooldown／radius、WindBlastはelement／energyCost／cooldown／reach／radiusをScriptableObjectから読む。`RunState.AddStageMaterial`はAreaModとパッシブ倍率を適用するため、AreaMod倍率なしの報酬案には呼び分け設計が必要。
- `StageRouteDefinition`配下のColliderは現在、独立到達性検査で全て一時無効化される。閉じたドアの基本ルート妨害を検出できず、報酬専用足場を基本ルートの踏み台に利用する検査もできない。Claude案のCollider役割分離は未承認で、実装案として記録する。
- 技術確認：`PlayerController`のジャンプ回数は地上1回＋空中追加1回で固定。`EquipmentData.jumpBonus`はジャンプ性能倍率で回数を増やさない。現在の進化安全靴表示「ジャンプ+5%」は高さ倍率を指し、空中ジャンプ回数表示は1回。

## 2026-12-01

- `EnemyAttackCycle`相遷移イベント追加後、Windows Player（`Builds/Win_0.5.0_final/TechTopia.exe`）とMac Universal Player（`Builds/Mac_0.5.0_final.app`）を再ビルドし、両方成功。Windows最終Playerを起動して出発ボーナス→工房選択→stage 0を表示。Player.log: `runSeed=1062266440 stageSeed=1062276447 area=Area_Workshop stage=0 chunks=[Workshop_Start,Workshop_Middle_E,Workshop_Middle_C,Workshop_End_B] parts={Enemy:2,Gimmick:2,Platform:0,Obstacle:1,Wall:0} skipped=[PlatformSocket:OVERLAP] result=OK ms=19`。Goal到達の通し確認ではない。Mac実機はユーザーの手元にないため起動確認は対象外。
- 工房の部屋難易度・socket・part poolを一覧化するEditorレポート`StageGenerationProfileReport`を追加。batchmodeはLicense IPC named pipe競合で終了。GUI起動もLicenseClient接続拒否とWMI初期化assertionでEditor終了となり、コンパイル・出力は未確認。
- 飛行船の風・雲条件、壁と報酬ルート、難易度予算案を`STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md`に未確定提案として整理。
- ユーザーが`EnemyDiver`の挙動確認完了を報告。ステージ構成の詳細と敵ごとの具体的な挙動は、基本システムがある程度固まった時点で共同決定する方針を確認。現時点で具体仕様は未決定として維持。
- `EnemyAttackCycle`に相遷移イベントを追加し、`EnemyDiver.AttackPhaseChanged`から通知を購読可能にした。個別の視覚演出・アニメーションは未指定のため追加せず、後続で状態に接続できる汎用フックとした。Unity 6000.4.1f1 C#コンパイル成功。

## 2026-11-30

- ロードマップStep7に向けて`EnemyAttackCycle`と`IEnemyAttackCycleBehaviour`を追加し、`EnemyDiver`を共通の待機・予兆・攻撃・帰還サイクルへ移行。敵固有のホバリング、照準、急降下、ホームへの復帰は`EnemyDiver`側に残した。Walker／Flyer／Bossは未変更。Unity 6000.4.1f1 batchmode C#コンパイル成功、Play Mode未確認。
- ユーザーがUnity EditorのメニューからWorkshop Generation Prototype Builderを実行し、GroundInterior collider付きPrefabを再生成。
- ユーザーが修正後Prefabで穴の落下と床下地形全体の当たり判定をPlay Modeで確認し、両方正常と報告。
- Collider欠落検査を追加した詳細監査をbatchmodeで実行。回帰seed＋1000〜1999、stage 0〜2別に各1001/1001合格、failure／fallback／footprint重複／同seed不一致0、globalRandomIsolation=PASS。ログ：`Temp/StageGenerationAuditAfterCollider.log`。
- 修正版Windows Playerをビルド・起動し、工房ステージ生成を確認。runSeed=97321353、stageSeed=97331360、chunks=Workshop_Start→Workshop_Middle_D→Workshop_Middle_B→Workshop_Middle_C→Workshop_End_B、`result=OK ms=25`。Mac Universal Playerも再ビルド成功したが、Mac実機での起動は未確認。
- ユーザーが20 seedのPlay Mode確認を実施し、全て正常に生成されたと報告。床下3セル目付近からColliderがなくなる点と、ステージが殺風景で今後作り込みたい点を共有。
- 原因調査でBuilderがGround surface TilemapにだけColliderを追加し、GroundInteriorは描画専用であると確認。BuilderへGroundInterior用Static Composite Colliderを追加し、Prefabカタログ検査と1000 seed監査にCollider欠落検出を追加。初回batchmodeではLicensing初期化によりBuilderが完了しなかったが、その後ユーザーがUnity Editorで再生成に成功。

## 2026-11-29

- Unity batchmodeから`StageGenerationExtendedQualityCheck.RunWorkshopBatch`を実行し、回帰seed＋1000〜1999の1001件をstage 0〜2ごとに監査。全stageで1001/1001生成・監査合格、generationFailures=0、auditFailures=0、fallback=0、footprintOverlapCells=0、deterministicMismatches=0、globalRandomIsolation=PASS。ログ：`Temp/StageGenerationAudit.log`。
- この自動監査は生成データの決定性・地面厚み・部品重複等を確認するもの。Play ModeのPhysics到達性やPlayer Buildの実操作検証とは別。
- Windows Player（`Builds/Win_0.5.0_check/TechTopia.exe`）とMac Player（`Builds/Mac_0.5.0_check.app`）のビルド成功を確認。Windowsはタイトル画面まで起動したが、Computer Useがユーザーの物理Escapeで停止されたため、ステージ生成は未確認。Player.logにも`[StageGen]`行はない。MacはWindows上で起動確認できないため未確認。
- `PLAYMODE_CHECKLIST.md`に複数seed 1000〜1019の確認表を用意。手動確認は未実施。
- Claudeレビュー後の資料更新に続き、Player Build結果と残作業を`PROJECT_STATUS.md`、`STAGE_GENERATION_PLAN.md`、引継ぎ資料へ反映。
- N3の頭上クリアランス検査が正常化。回帰seed＋128 seed、129 stage、12,324列で`blockedColumns=0`、失敗seedなし。
- N2床Colliderのみ検査をユーザー実行。129 stage、902方向で`stalledSeams=0`、`incompletePasses=0`。
- N8工房部屋カタログを開始2／中間6／終了2の10種類へ拡張。各chunkの穴を`routeGaps`として記録し、4セル内部地形、Spawn／Goal、KillZoneなしを含めPrefabを検証する。
- Unity 6000.4.1f1 batchmode Builderを実行。部屋Prefab10/10の`result=OK`、Catalog `start=2 middle=6 end=2 unique=10`、終了コード0、C#コンパイルエラーなし。
- N5としてStageGeneratorの部屋・部品抽選を`System.Random(seed)`へ移行。N4で`globalRandomIsolation=PASS`、同seed配置比較の不一致0を確認。
- N4詳細監査を実行。stage 0〜2の各1001件すべて生成・監査合格、fallback 0、footprint重複0、failureSeeds空、deterministicMismatches 0。異なるchunk列は330／400／402種類。部品分布をstage別に記録。
- 最新ProfileでN1をstage別に各1001ケース実行し、unreachable=0／missingGeometry=0。N2は129 stage／904方向でstalled=0／incomplete=0、N3は129 stage／11,654クリアランス列でblocked=0。
- Play Modeでseed `1326233371` の工房生成を確認。部屋列はStart、Middle_C、Middle_F、End_B、`result=OK`。ユーザーがGoal到達後にガレージへ正常遷移したことを確認。
- N1独立Physics検査をstage 0〜2別の1001ケースへ拡張し、最新状態でN1〜N3を再検査。N4/N8/N5/N7と合わせ、今回の依頼票作業を完了。
- N7のため、現在状態と過去の履歴を引継ぎ資料と本更新履歴へ分離。実装上の注意点の番号重複を解消。
- Claudeレビューに基づき、最新のN1〜N4実績・中間部屋6種・専用乱数方式・Prefab Builder上書き注意を資料へ同期。両端壁の実装下端と部品socket原点をコードに合わせて明記し、壁部品／エネルギー報酬ルートはユーザー決定待ちとして記録。Step4a確認済みとStep4b未確認を区別し、完了済みPlay Mode確認を引継ぎ依頼から除去。

## 2026-11-28

- N2境界速度検査を床Colliderのみに絞り、停止と未完了を分けた。ユーザー実行で902方向すべてを通過。

## 2026-11-27

- N1独立Physics2D到達性検査を追加し、回帰seedと1000 seedで`unreachable=0`を確認。
- N2の初回測定は床以外のColliderも含んでいたため、停止数を実際の継ぎ目問題と判断しないことにした。
- N3の初回測定はGround床をジャンプ空間ブロッカーと誤認。計測方式を頭上クリアランス列へ変更し、後続のユーザー実行で`blockedColumns=0`。
- 工房の地面表面下4セル、穴、KillZone、修理ギミックはユーザーPlay Mode確認済み。
- seed overrideがユーザーのPlay Mode確認で正常動作。

## それ以前

- chunk接続型の工房自動生成を導入。生成ログ、fallback、KillZone、Spawn参照、部品footprintと地面厚み検査を段階的に整備。
- 生成共通ルールは [STAGE_GENERATION_RULES.md](STAGE_GENERATION_RULES.md) を仕様の基準とする。
