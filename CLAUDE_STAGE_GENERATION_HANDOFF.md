# Claude向け引き継ぎ：ステージ自動生成

## 依頼の目的

Tech×Topiaのステージを、壁・床・足場・障害物・ギミック・敵などの部品を組み合わせて自動生成できるようにする。ユーザーはエリアやステージを増やす前に、この生成方式を先に進めたい。まず工房エリアを試作対象にしている。

この資料を受け取ったら、最初に現在のUnityプロジェクトとこの資料内の現状を確認する。Play Mode確認がまだなら、生成コードを大きく拡張する前に、既存の工房生成を動かして不具合・重なり・通行性を確認する。その後、確認結果に基づいてユーザーの希望に沿って改善する。

生成共通ルール（Spawn/Goal、基本ルートの通常移動・通常ジャンプ（地上で1回、空中で追加1回の合計2回）・ダッシュ、任意報酬ルートのエリア固有能力、飛行船の消える雲と弱い風、両端の上端+10セル壁、最低地面-10セルの全幅KillZone）は [STAGE_GENERATION_RULES.md](STAGE_GENERATION_RULES.md) を基準にする。

## ゲーム概要

- スチームパンク×ローグライト×横スクロールアクション。主人公はエンジニア。
- 1ステージは短く、複数ステージとボスでエリアを進行する。クリア後に次のエリアを選ぶ。
- 通常ステージは部屋の組み合わせで変化させ、ボスは当面手作りPrefabにする。
- エネルギーを使うダッシュ、追加ジャンプ、装備アクションがある。生成部屋の接続はジャンプ可能距離や着地点の安全性を考慮する必要がある。
- Unity Editor 6000.4.1f1、URP 2D。

## 現在の方式

地形をセル単位で無制約にランダム生成するのではなく、通行可能性を作り手が確認する部屋Prefab（chunk）を接続する。そのあと各部屋のソケット位置へ、対応する部品Prefabを配置する。

```text
開始部屋 → 中間部屋を2〜3個選択 → 終了部屋
   各部屋内のStagePartSocketへ種別の合うStagePartを配置
```

- 部屋同士は出口・入口の座標と接続名（現状は`Ground`）を使って横につなぐ。
- 出発run seedとステージ番号からステージseedを作る。同じseedなら同じ選択を再現する意図。
- 任意ソケットは出現率でスキップされ、部品候補は`weight`による重み付き抽選。
- 必須部品（工房では敵）が配置できなければ生成失敗にして、従来の`stagePrefabs`へフォールバック。
- `AreaData.generatedStages`がある通常ステージだけ自動生成する。ボスは既存Prefab。

## 方針

ハイブリッド方式で進める。各room chunkの通路、穴、重要ギミックの位置を手作りし、通行確認済みchunkを自動接続する。部品の自動配置はfootprintと通路チェックを通るものに限る。全面手作りへ戻すかは、chunk制作コストと複数seedでの品質を比較してから判断する。

当面の設計目標は、1ステージあたり4〜5部屋（48〜60ユニット）、1エリアあたり開始2・中間6・終了2種類の計10部屋Prefab。まず工房の部屋制作を進めて品質を固めてから、他エリアへの展開を判断する。

## 主なファイル

| ファイル | 役割 |
|---|---|
| `Assets/Scripts/Stage/StageChunk.cs` | 部屋Prefabの入口・出口・接続名・難易度 |
| `Assets/Scripts/Stage/StageGenerationProfile.cs` | 開始／中間／終了部屋、部品候補、中間部屋数の設定 |
| `Assets/Scripts/Stage/StagePart.cs` | 配置するPrefabの分類と抽選weight |
| `Assets/Scripts/Stage/StagePartSocket.cs` | 部品の種類、必須指定、出現確率、Scene Gizmo |
| `Assets/Scripts/Stage/StageGenerator.cs` | seedに基づく部屋選択・接続・部品配置 |
| `Assets/Editor/StageGenerationQualityCheck.cs` | 既知seed＋128 seedで成功率と再現性を集計するEditor品質チェック |
| `Assets/Editor/StageGenerationExtendedQualityCheck.cs` | stage 0〜2別に1001 run seedの成功・fallback・部品分布・部屋列・占有重複・再現性を集計 |
| `Assets/Editor/StageGenerationPhysicsReachabilityCheck.cs` | N1到達性、N2境界速度、N3頭上クリアランスの独立Physicsチェック |
| `Assets/Editor/StageChunkValidationTool.cs` | 選択Prefabと工房カタログの接続・地面・穴・Spawn／Goal・KillZone検証 |
| `Assets/Editor/StageGenerationProfileReport.cs` | 部屋難易度、部品プール、socketを読み取り専用で一覧化（Unity Editorで出力確認済み。負荷スコア計算はしない） |
| `Assets/Scripts/Stage/StageLoader.cs` | 通常ステージ生成呼び出し、従来Prefabへのfallback、PlayerSpawn |
| `Assets/Scripts/Enemies/EnemyBase.cs` | 敵共通のHP連携、死亡時報酬、ノックバック |
| `Assets/Scripts/Enemies/EnemyAttackCycle.cs` | 待機・予兆・攻撃・帰還の相を管理する再利用可能な敵AIサイクル |
| `Assets/Scripts/Enemies/EnemyDiver.cs` | 鳥型の急降下敵。共通サイクルを実装した最初の利用者 |
| `Assets/Scripts/Core/AreaData.cs` | エリアの生成Profile参照 |
| `Assets/Scripts/Core/RunState.cs` / `GameManager.cs` | 周回seedとラン状態 |
| `Assets/Editor/WorkshopGenerationPrototypeBuilder.cs` | 工房の部屋・部品PrefabとProfileをUnity Editorで生成 |
| `Assets/Data/Areas/WorkshopGenerationProfile.asset` | 工房の生成候補設定 |
| `Assets/Data/Areas/Area_Workshop.asset` | 工房エリア。`generatedStages`参照を持つ |
| `Assets/Prefabs/Stages/Generated/` | 工房部屋10種（開始2／中間6／終了2）と部品Prefab |
| `STAGE_GENERATION_PLAN.md` | 方式と試作、確認項目の設計メモ |
| `STAGE_GENERATION_RULES.md` | Spawn／Goal、基本到達性、境界壁、KillZoneの共通仕様 |
| `STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md` | 飛行船生成、壁・エネルギー報酬ルート、難易度予算の未確定案 |
| `CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md` | Claudeから受領した任意報酬ルート仕様案。ユーザー合意前の提案で、確定仕様ではない |
| `STAGE_GENERATION_CHANGELOG.md` | 実装・検査の履歴 |
| `PROJECT_STATUS.md` | プロジェクト全体の引き継ぎ状況 |

## 現在ある工房アセット

工房Profileは開始2・中間6・終了2の計10部屋。全室12ユニット幅で、4セル厚のGroundInteriorを持つ。部屋の穴はrouteGapsに記録し、表面と内部地形をともに開ける。StartにはPlayerSpawn、EndにはStageGoal、中間部屋には各1つの必須Enemy socketを設定。部屋PrefabにはKillZoneを置かず、生成stageに1つ作る。中間部屋は2〜3個選び、同じstage内で重複させない。

部品Prefabは以下の5種。

- WorkshopPart_Walker：歩行敵wrapper。
- WorkshopPart_RepairMachine：修理機械wrapper。
- WorkshopPart_Block：1セル障害物。
- WorkshopPart_RaisedPlatform：横3セル足場。
- WorkshopPart_Wall：縦3セル壁。

2026-11-29のUnity batchmodeで部屋Prefab／Profileを再生成。検証ログは10/10 result=OK、Catalog start=2 middle=6 end=2 unique=10。batchmode終了コード0、C#コンパイルエラーなし。

## 現在の確認状況

### 確認済み

- ユーザーPlay Modeでステージ生成、KillZone、修理ギミック、4セル地面と穴を確認済み。
- 従来品質チェックは回帰seed 806796874＋1000..1127で129/129生成、失敗理由・同seed不一致なし。
- N1従来検査は1001ケースでunreachable=0、missingGeometry=0。
- N2修正版は129 stage／902方向でstalledSeams=0、incompletePasses=0。
- 最新カタログでN1をstage 0〜2別に再検査し、各1001/1001 generated、unreachable=0、missingGeometry=0、失敗なし。
- 最新カタログでN2は129 stage／904方向、stalledSeams=0、incompletePasses=0。N3は129 stage／11,654列、blockedColumns=0、失敗なし。
- N8 Builderは終了コード0、コンパイルエラーなし。10部屋すべてPrefab検証OK。
- N4詳細監査：stage 0〜2それぞれprocessed/generated/auditPassed=1001/1001、generationFailures=0、auditFailures=0、fallback=0、footprintOverlapCells=0、failureSeeds空、deterministicMismatches=0。異なるseedのchunk列はstage別に330／400／402種類。globalRandomIsolation=PASS。
- 2026-11-29にUnity batchmodeでN4詳細監査を再実行。回帰seed＋1000〜1999、stage 0〜2の各1001件で同じく全件合格。ログは`Temp/StageGenerationAudit.log`（Temp配下なのでUnity再起動や掃除で消える可能性あり）。このバッチ監査はEditor上の生成データ確認であり、Play Mode物理操作やPlayer Build上の挙動は検証しない。
- 2026-11-30にGroundInterior Collider欠落検査を加えた監査を再実行。回帰seed＋1000〜1999、stage 0〜2の各1001件で全件合格、failure／fallback／footprint重複／同seed不一致は0、globalRandomIsolation=PASS。ログ：`Temp/StageGenerationAuditAfterCollider.log`。
- N5はStageGeneratorの乱数をSystem.Random(seed)へ移行。N4でglobalRandomIsolation=PASS、同seed配置を含むdeterministicMismatches=0を確認。
- 代表プレイのseed `1326233371` で生成されたステージを、ユーザーがGoalまで進み、ガレージへ正常に遷移したことを確認（2026-11-29）。
- ユーザーが20 seedのPlay Mode確認を行い、生成に問題なしと報告（2026-11-30）。個別のseedログは未共有。
- GroundInterior colliderを追加したPrefabをユーザーがEditorで再生成し、床下地形全体の衝突判定と穴からの落下が正常なことをPlay Modeで確認。
- 修正版Windows Playerを起動し、工房選択後の生成ログ`runSeed=97321353 stageSeed=97331360 ... result=OK ms=25`を確認（2026-11-30）。Mac Universal Playerも同日ビルド成功したが、Mac環境での実行は未確認。
- ロードマップStep7の共通サイクルを追加し、`EnemyDiver`を待機→予兆→攻撃→帰還の`EnemyAttackCycle`に統合。相の切替イベントを公開し、将来の演出接続用にした。Unity 6000.4.1f1でC#コンパイル成功。ユーザーが挙動確認完了を報告。具体的な評価や数値変更の報告はない。Walker／Flyer／Bossは変更していない。
- 2026-12-01にイベント追加後のWindows／Mac Playerを再ビルドし、両方のBuild Finished: Successと出力ファイルを確認。Windows最終Playerでタイトル→出発ボーナス→工房選択→ステージ表示を確認。Player.log: `runSeed=1062266440 stageSeed=1062276447 area=Area_Workshop stage=0 chunks=[Workshop_Start,Workshop_Middle_E,Workshop_Middle_C,Workshop_End_B] parts={Enemy:2,Gimmick:2,Platform:0,Obstacle:1,Wall:0} skipped=[PlatformSocket:OVERLAP] result=OK ms=19`。Goal到達の通し確認ではない。
- 工房部屋難易度・socket・part poolを出力する`StageGenerationProfileReport`を追加。batchmodeはUnity License IPC named pipe競合で終了。GUI起動も初回はLicenseClient接続拒否とWMI初期化assertionで終了したが、2026-12-02にUnity Editorでレポート出力を確認済み。
- 基本ルートは全装備共通の通常ジャンプ（地上で1回、空中で追加1回の合計2回）・エネルギーダッシュを想定。エリア固有装備の特殊アクション／パッシブは任意報酬ルートのみで使う。飛行船は消える雲を配置し、横風・上昇気流は操作妨害程度にする方針。ジャンプと既存飛行船の上昇気流はユーザー確認済み。AirCurrentの共通上昇速度上限は旧値8、共通Prefab水平押し上限は3へ復元し、既存ステージ個別の30前後の上昇値を維持。工房の独立Physics検査は2026-12-02に各stage 1,001件で全指標0異常。生成Profileの上限値は未有効化。
- 2026-12-02に`StageGenerationProfileReport`をUnity Editorで実行。工房は開始2・中間6・終了2部屋、全室12×8、難易度値0〜5。部品poolはEnemy／Gimmick／Obstacle／Platform／Wall各1候補で、ログに出た必須socketの候補不足なし。レポートは負荷スコアを計算しないため、負荷予算は部屋・敵の詳細設計時にユーザーと決める。
- git diff --checkを実行済み。

### 今回の依頼票で未確認の項目

- Mac Universal Playerの実機起動・工房生成確認は、ユーザーの手元にMac実機がないため実施できない。最新成果物`Builds/Mac_0.5.0_final.app`はビルド成功済みで、実機確認は作業範囲外。
- 工房Profileレポートの実行は完了。総合負荷スコアはレポート対象外。部屋ごとの負荷点とステージ上限は、詳細な部屋構成を決める段階で設定する。
- ユーザーは飛行船の上昇気流がすべて問題なく機能すると確認。生成Profileの風・雲上限は未有効化であり、飛行船を自動生成する場合に別途検証する。
- 共通サイクルを別の敵へ適用する実装は未完了。ステージ構成と各敵の具体的行動仕様は、ユーザー希望により基盤が固まった後に共同で決定する。
- 個別の20 seedログはチェックリストに未転記。ユーザー報告上、全20 seedで生成に問題はなかった。
- ステージの見た目は殺風景で、今後の制作で地形、背景、装飾、ギミックや敵を作り込む。

### N6完了

- GameManagerのseedOverride（0ならランダム）は、ユーザーのPlay Mode確認済み。

生成コードやEditorビルダーの実行成功は、ゲーム内での動作確認を意味しない。資料ではこの区別を保つこと。

## 実装上の注意点・レビュー観点

1. StageGeneratorはchunk接続、床高、穴・障害幅、部品footprintを検査する。Collider形状や全操作軌道の完全証明ではない。
2. 部品PrefabはsocketのTransformに合わせる。Tilemap部品のroot原点とsocketのセル座標をそろえる。
3. Middle_CのPlatform／Gimmick socketは近い。配置優先順位とfootprint重複検査を維持する。
4. 新規chunkはrouteGapsとrouteStepsを記録し、地面表面・内部タイルを共に仕様どおり作る。
5. 歩行敵wrapperはroot／childのlayer・初期化・AI・通行性をPlay Modeで確認する。
6. 生成器はSystem.Random(seed)を使う。globalRandomIsolationと同seed再現性を再確認する。
7. avoidRepeatingChunks有効時は中間部屋候補数が必要数を満たすことを確認する。
8. StageLoaderは生成成功時にreportのSpawn参照を使用し、失敗時は従来stagePrefabsへfallbackする。
9. 現状は横方向Ground接続。縦分岐とエリア別Profileは未実装。報酬ルートは`StageRouteDefinition`の宣言と基本ルート検査除外のみで、実データ、装備条件別の到達性検査、報酬処理は未実装。
10. StageChunkValidationToolでPrefab／Catalogの接続、穴、4セル地面、Spawn／Goal、KillZoneを検証する。
11. コード変更前に作業ツリーを確認し、既存差分を上書きしない。
12. 工房の部屋Prefabは`WorkshopGenerationPrototypeBuilder`から再生成する。Prefabを直接編集するとBuilder再実行で変更が失われるため、レイアウト修正はBuilderへ反映してから再生成・検証する。

## Claude・Codex・ユーザーの役割

- Claude：企画・生成ルールの整理、選択肢やバランス案、Unityでの操作手順と確認観点、既存実装の設計レビューを担当する。Claude環境からプロジェクトへ直接アクセスできる場合は、作業前にパスと現状を確認する。アクセスできなければ、確認できたふりをせず、Codexへ渡す具体的な変更仕様・パッチ手順を作る。
- Codex：共有プロジェクトのコード調査・編集、Editorビルダーとアセット作成、Unityコンパイル／生成ログ確認、進捗記録を担当する。
- ユーザー：ゲーム体験・企画方針の最終決定をする。合意前のClaude/Codex提案は未確定案として扱う。
- 作業がどちらの環境で行われても、実装後に`PROJECT_STATUS.md`、この資料、`STAGE_GENERATION_PLAN.md`を同期して引き継ぎ可能にする。

## 次の作業手順

1. Claudeの仕様案は[CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md](CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md)に保存済み。次はユーザーが案の5項目を判断する。合意まではコードと確定ルールを変更しない。
2. 合意後、Codexが装備条件ゲート、経路の入退場、素材／回復報酬、装備別到達性検査を順に実装する。
3. Unity検査に合格した後、最初の任意報酬ポケットをユーザーと共同設計する。具体的な部屋レイアウト、敵の攻撃内容、難易度値はその段階で決める。
4. 飛行船の自動生成Profile／部屋カタログは、既存気流の確認済み値と消える雲を含めて別途設計する。基本ルートの風上限を有効化する前に、生成ルートで回帰検査する。
5. Mac実機はユーザーの手元にないため、Mac版はビルド成功までを確認範囲とする。Windows最終Playerは工房生成`result=OK`まで確認済み。
6. 今後の制作でステージ見た目を作り込む。

## M0 実コード確認（2026-12-02）

Claude案をコードと照合した結果：

- `StageRouteDefinition.IsValid`はroute種別、装備sourceArea、装備のability/passive参照、entry/exitと説明を検証する。`IsEquipmentEquipped`は`requiredEquipment`との完全一致を調べる。
- ランタイムでゲートの開閉、ルート可視性、退場、報酬取得を扱う処理はない。
- `StageGenerator`はoptional routeの宣言を検証し、基本ルートの静的タイル検査ではOptionalRewardRoute配下のTilemapを外す。
- `StageGenerationPhysicsReachabilityCheck`は現状OptionalRewardRoute配下のColliderを全て一時無効化する。閉じたドアの妨害も、報酬足場を基本ルートの踏み台に使う誤判定も検出できない。Claude案の役割分離が、この差分の候補。
- `ElementGimmick`は要求Element一致時に一度起動し、UnityEventを呼ぶ。`rewardMaterials`既定値3も同時に`RunState.AddStageMaterial`へ付与されるため、ゲート兼用時に別の素材報酬を重複させない設定／設計が必要。
- `AbilityBase`はScriptableObjectでelement、energyCost、cooldownを持つ。`SteamBoostAbility`はradiusを持ち、groundCheck位置でElementGimmickを探す。`WindBlastAbility`はreachとradiusを持ち、attackPointからFacing方向へずらした範囲を探す。
- `Health.Heal`と`PlayerController.SyncHp`がある。`RunState.AddStageMaterial`は通常、素材装備パッシブと`RunExtras.MatMod`を適用するため、「AreaMod倍率を掛けない」報酬を同じ処理で扱うかは設計が必要。
- `EquipmentData.jumpBonus`はジャンプ性能倍率で、ジャンプ回数を増やさない。現行の`PlayerController`は地上1回＋空中追加1回。進化安全靴の`ジャンプ+5%`表示は性能倍率と整合する。

## 次回Claudeに共有する資料

次回Claudeレビューを依頼する場合、依頼文とともに以下を共有する。次回の依頼前にユーザーへこの一覧を提示する。

1. `CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md`（Claude案、未合意の仕様候補）
2. `CLAUDE_STAGE_GENERATION_HANDOFF.md`（全体の役割、現在状態、今回のM0実コード確認）
3. `PROJECT_STATUS.md`（ユーザー合意済み事項と未解決点）
4. `STAGE_GENERATION_RULES.md`（確定済みの生成ルール）
5. `STAGE_GENERATION_PLAN.md`と`STAGE_GENERATION_CHANGELOG.md`（実装・検査の現状と履歴）
6. `STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md`と`PLAYMODE_CHECKLIST.md`（既存提案とUnity確認結果）
7. コードを参照できる環境なら、`StageRouteDefinition.cs`、`StageGenerator.cs`、`StageGenerationPhysicsReachabilityCheck.cs`、`ElementGimmick.cs`、`AbilityBase.cs`、`SteamBoostAbility.cs`、`WindBlastAbility.cs`、`PlayerController.cs`、`RunState.cs`、`Health.cs`、`StageLoader.cs`を参照する。部屋Prefabを扱う段階では`WorkshopGenerationPrototypeBuilder.cs`も共有する。
