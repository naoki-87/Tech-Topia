# ステージ自動生成

共通仕様の単一基準は [STAGE_GENERATION_RULES.md](STAGE_GENERATION_RULES.md)。生成Profileやchunkを増やすときは、Spawn/Goal、共通移動（地上1回＋空中1回のジャンプ・ダッシュ）を使う基本ルート、任意報酬ルート、両端壁、全幅KillZoneの各ルールを守る。

次段階の方針は[STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md](STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md)。基本ルート共通アクション、エリア固有報酬ルート、飛行船の消える雲と穏やかな風はユーザー合意済み。数値上限は実装初期値で、Play Mode確認後に調整する。

## 目的と方式

新エリアや個別ステージを増やす前に、手作り部屋Prefabをシード付きで接続する方式を試作する。地形セルを完全ランダムにするのではなく、通行可能性を作者が確認した部屋を選び、組み合わせを変えて周回差を作る。

## Claude・Codexの役割分担

- Claude：ゲーム企画や仕様案の整理、選択肢やバランス案の提示、実装手順・確認項目の文章化、Codex作業後の設計レビューを担当する。
- Codex：Unityプロジェクトの現状確認、既存コードとの整合、スクリプト／Editorビルダー／Prefab設定の実装、Unityでのアセット生成とコンパイル確認、進捗メモの更新を担当する。
- 企画の方向性やプレイヤー体験に関わる判断はユーザーが決める。ClaudeやCodexが提案した内容は、決定事項として合意されるまでは案として扱う。
- 作業を引き継ぐ際は `PROJECT_STATUS.md` を現状の記録、本文書を自動生成設計の記録として更新する。生成・コンパイル・Play Mode確認はそれぞれ実施状況を区別して記載する。

## 生成基盤

- `StageChunk`：部屋Prefabに付ける入口・出口Transform、接続ソケット名、難易度情報。接続点はGizmoで表示。
- `StageGenerationProfile`：開始・中間・終了部屋候補と中間部屋数を指定。
- `StagePart` / `StagePartSocket`：壁、足場、障害物、ギミック、敵を独立Prefabとして作り、部屋に置いたソケットへ生成時に差し込む。ソケットには部品種別、必須か任意か、出現率を設定する。部品候補は重み付きで選ぶ。
- `StageGenerator.TryGenerate`：シードを使って部屋を選び、出口と次の入口を合わせて配置する。開始部屋の `PlayerSpawn` と終了部屋の `StageGoal` を必須確認。
- 通常ステージの生成ログは `[StageGen]` 1行にrun seed、stage seed、エリア／ステージ、選択部屋、部品種別ごとの数、スキップsocket、結果またはfallback理由、所要時間を出す。
- 部屋を連結した後に部品ソケットを処理する。必須部品の候補がない場合は生成失敗とし、従来Prefabへフォールバックする。
- `AreaData.generatedStages` がある通常ステージに限り生成し、未設定・生成失敗時は従来Prefabへフォールバック。ボスは従来の手作りPrefab。
- 現在Profileが割り当てられているのは棄てられた工房（`Area_Workshop`）のみ。無人の飛行船（`Area_Airship`）で手作りステージが出るのは想定どおり。
- 周回seedとステージ番号からstage seedを作る。`StageGenerator`内の抽選には専用の`System.Random(stageSeed)`を使い、Unity global Random stateを変更しない。最新N4監査でglobalRandomIsolation PASS、同seed生成差分0を確認。

## 今後の生成方針

- ハイブリッド方式を採用する。部屋の地形、通常ルート、落下穴、重要ギミックの位置は手作りし、通行確認済みの部屋を自動で接続する。自動配置は占有範囲と通路安全性を設定した部品に限る。全面手作りへ戻すかは、ハイブリッド試作後に比較して決める。
- `StageChunk`はグリッド寸法、通常ジャンプで越えられる段差（2セル）と連続障害幅（4セル）、既知のルート穴を保持する。
- `StagePart.footprintSize`を部品の占有セルとし、chunk外配置、同一chunk内の重なり、通常ルートで越えられない配置を弾く。必須部品が配置不能なら生成失敗として従来Prefabへfallbackする。
- 競合時は必須部品とギミックsocketを優先し、任意足場などをスキップする。これは物理到達性の完全証明ではなく、セル単位の保守的な事前検査。
- 生成ステージのKillZoneはroom単位でなくステージ全幅を覆う1つを作り、開始部屋のPlayerSpawn参照を直接持たせる。
- 修理機械は床セル左下基準に対して子Prefabを半セル上へ配置し、床に埋もれにくくする。

## 工房の試作アセット

`Assets/Prefabs/Stages/Generated/` に以下を生成し、`Assets/Data/Areas/WorkshopGenerationProfile.asset` を `Area_Workshop.generatedStages` に割り当てた。

- 開始部屋1つ：PlayerSpawn付き
- 中間部屋6種：平坦な上段足場、小さな段差のある渡り、低い足場の配置、複数の穴パターンを含む。敵・追加足場・壁・障害物・修理ギミック用のソケットを配置。
- 終了部屋1つ：Goal prefab／StageGoal付き
- 全部屋：12ユニット幅、同じGroundソケット。表面`Ground`と内部`GroundInterior`を分離し、歩行面の下に4セルの内部層を置く。穴では両tilemapとも開ける。現在は仮素材としてSquareを両方に割り当てる。両tilemapに別々のStatic Composite Colliderを持たせる方針。生成時にはchunk個別のKillZoneを無効化し、全幅のStageKillZoneを一つ配置する。
- Profile：中間部屋を2〜3個選び、同一ステージでの重複を避ける。
- 部品カタログ：歩行敵、修理機械、ブロック、上段足場、壁を独立Prefabとして生成するEditorビルダーを用意。

既存の `stagePrefabs` とボスPrefabは残してある。生成器が未設定・失敗時に使うフォールバック。

## Unityでの確認

Unity 6000.4.1f1のバッチ処理でEditorスクリプトを実行し、部屋Prefab、部品Prefab 5種、ソケット、Profile、AreaData参照を生成した。ログにビルダー完了と正常終了を確認。ログにC#コンパイルエラーはない。起動ログにはUnity Licensingのアクセストークン更新エラーが出たが、バッチは最後まで処理され成功終了した。既存スクリプトのFindFirstObjectByType非推奨警告は残る。

T1ログ整備のコード変更を追加し、Unity 6000.4.1f1のbatchmode実行は終了コード0。C#コンパイルエラーなし、ビルダー完了を確認した。起動ログにはUnity Licensingのアクセストークン更新エラー表示があった。下記のとおり、ユーザーから`[StageGen]`実出力の報告を受領した。

ユーザーが1 seedをPlay Modeで確認し、次のログを報告した。

```text
[StageGen] runSeed=1096923608 stageSeed=1096933615 area=Area_Workshop stage=0 chunks=[Workshop_Start,Workshop_Middle_C,Workshop_Middle_A,Workshop_Middle_B,Workshop_End] parts={Enemy:3,Gimmick:1,Platform:1,Obstacle:0,Wall:1} skipped=[ObstacleSocket,PlatformSocket,ObstacleSocket,ObstacleSocket] result=OK ms=33
```

初回Play ModeではKillZoneが機能しない／見当たらず、修理機械が地形に埋もれる問題が報告された。各room個別のKillZoneを無効化し、Spawn参照付きの全幅KillZoneを生成するよう変更。Middle_Bの床に実際の2セル穴を作り、修理機械の配置も補正した。最新のユーザー確認ではKillZoneと修理ギミックは正常動作。複数seedとエリア通しは未確認。

直近のログは`FALLBACK(SPAWN_OR_GOAL_NOT_BASICALLY_REACHABLE)`。Start→Middle_C→Middle_A→Middle_B→Endを選択した後、部品配置前のSpawn／Goal判定で失敗していた。判定対象をPrefab assetから生成済みchunk instanceに移し、失敗理由を個別化した。Unity 6000.4.1f1 batchmodeで再コンパイル、Builder実行、Prefab/Profile再生成が正常終了し、C#エラーなし。ユーザーの再確認で生成ルールに沿った表示、KillZoneと修理ギミックの正常動作を確認した。

ハイブリッド方式で進めることを決定した。通路・穴・重要ギミックを手作りし、確認済みchunkを自動接続する。生成安定性を確認してからエリアを増やす。

上記方針に沿い、KillZone全幅化、Spawn直接参照、部品footprint／重なり／簡易通路検査、修理機械の半セルoffset、Middle_Bの2セル穴を反映した。共通ルールは`STAGE_GENERATION_RULES.md`を基準とする。batchmodeでコンパイルエラーなし、Builder正常終了、Prefab/Profile再生成を確認した。ユーザーのPlay Mode確認でルールどおりの生成とKillZone・修理ギミックの動作を確認した。簡易検査はchunk間をまたぐ床・障害の連続性を扱えず、到達性判定としては未完成。

 chunk接続点の位置・床高・障害幅を全体で確認する処理と、同seed構成比較を備えたEditor品質チェックを追加した。地面内部4セルと穴の内部層除外も実装。厚み検査で出た`GROUND_SURFACE_MISSING`は部品Prefab内の同名`Ground`を拾う誤検出と判明し、チャンク直下Gridに限定して修正。修正版をユーザーが実行し、既知seed＋128 seedの129/129成功、失敗理由なし、同seed不一致なし。Play Modeでも床の厚みと穴を確認済み。次は複数seedのPlay Mode確認後、工房が安定したら他エリアへ広げる。


## 現時点の設計目標と次タスク

- 1ステージは4〜5部屋、全長48〜60ユニット。
- 1エリアの部屋Prefabは開始2・中間6・終了2の計10種類を当面の目標とする。
- 他エリアへ広げる前に工房の部屋作成を進め、生成と通行の品質を固める。
- N6のGameManager `seedOverride`（0はランダム）とガレージのrun seed／次stage seed表示を実装し、ユーザーがseed固定の正常動作を確認済み。
- N1の独立チェックを追加してUnityコンパイル済み。Editorメニュー **Tools > Tech×Topia > 工房ステージ独立到達性チェック（1000 seed×3 stage）** から実行可能。0.5ユニット間隔でCollider上の足場点を採取し、PlayerのBoxColliderサイズと移動・ジャンプ・重力値を使ったBoxCast時間サンプルでグラフ探索する。生成器の到達性ヘルパーとは別コード。
- 検査用生成`TryGenerateForPhysicsAudit`は、tilemapによる生成器自身の経路合否を迂回して選択結果をCollider検査に渡す。対象はPlayerと衝突する静的Collider。実Rigidbodyの全軌道証明ではなく離散サンプルの近似。
- N1結果：ユーザーがPlay Modeで実行し、既知seed `806796874` と `1000..1999` の1001件で `generated=1001 unreachable=0 missingGeometry=0 failureSeeds=[] cancelled=False` を確認。離散サンプルによる近似で、実Rigidbody全軌道の完全証明ではない。
- N2初回ユーザー結果は129 stage／902方向テスト中94未通過だったが、床以外のColliderを含んでいたため検査器を修正。床だけを有効にした再検査で129/129生成、902方向テスト、`stalledSeams=0`、`incompletePasses=0`、失敗なしを確認。N2完了。
- N3初回結果は床を誤検知したため無効。検査器を、立っているプレイヤーの頭上からジャンプ最高点までの垂直クリアランス列へ変更し、ユーザーが再実行。回帰seed＋128 seed、129 stage、`checkedClearanceColumns=12324`、`blockedColumns=0`、失敗seedなしを確認。0.5ユニット間隔の列サンプルであり、全移動軌跡の証明ではない。
- N8：工房カタログを開始2／中間6／終了2の10部屋へ拡張。Editor Builderが10/10部屋を生成し、接続・地面厚み・穴・Spawn／Goal・room内KillZoneなしを検証して成功。実プレイで新部屋の組み合わせを通す確認は残る。
- N5：StageGeneratorの選択抽選を`System.Random(stageSeed)`に分離。N4の監査で同seed配置一致（全3 stageで`deterministicMismatches=0`）と`globalRandomIsolation=PASS`を確認。
- N4：回帰seed＋1000 run seedをstage 0〜2ごとに実行。各stage `processed/generated/auditPassed=1001/1001`、generationFailures=0、auditFailures=0、fallback=0、footprintOverlapCells=0、failureSeeds空、deterministicMismatches=0。異なるchunk列はstage別に330／400／402種類。部品の種別・個数分布もログで取得済み。
- 最新ProfileでN1〜N3を再検査済み。N1はstage別1001/1001到達、N2は904方向停止0、N3は11,654列閉塞0。N4詳細監査もstage別1001/1001合格、fallback・footprint重複・同seed不一致0、globalRandomIsolation PASS。
- 代表seed `1326233371` で`Workshop_Start → Workshop_Middle_C → Workshop_Middle_F → Workshop_End_B`がPlay Modeに生成され、ユーザーがGoal到達後にガレージへ正常遷移したことを確認。

## 今後の拡張候補

- 自動監査をUnity batchmodeで実行可能。2026-11-29に回帰seed＋1000〜1999をstage 0〜2ごとに検査し、各1001/1001生成・監査合格、fallback 0、footprint重複0、同seed不一致0、globalRandomIsolation PASSを確認。詳細は`Temp/StageGenerationAudit.log`。
- GroundInterior Collider欠落チェックを追加後に同じ1001 seed×3 stageの監査を再実行し、各stage 1001/1001合格、failure・fallback・重複・再現性不一致0、globalRandomIsolation PASS。ログ：`Temp/StageGenerationAuditAfterCollider.log`。
- ユーザーが追加で20 seedをPlay Mode確認し、生成自体に問題なしと報告。床下3セル目付近から当たり判定がなくなる課題と、殺風景な見た目を今後作り込みたい意向がある。
- 床下Collider問題へのコード修正としてBuilderがGroundInteriorにStatic Rigidbody2D・TilemapCollider2D・CompositeCollider2Dを追加し、Prefab検証・詳細品質監査でCollider欠落を検出するよう変更。ユーザーがUnity EditorでBuilderを実行しPrefabを再生成。Play Modeで床下地形全体の衝突と穴からの落下が正常と確認済み。追加Collider検査を含む詳細品質監査も全件合格。
- Collider修正版でWindows Playerを再ビルド・起動。runSeed `97321353`、stageSeed `97331360`で工房chunk列が生成され、Player.logは`result=OK`。Mac Universal Playerも再ビルド成功。ユーザーの手元にMac実機がないため起動・工房生成確認はできず、ビルド成功までを確認範囲とする。
- 部屋の見た目を作り込み、地形の表面／内部アート、背景、装飾、ギミック、敵の配置を改善する。これは今後の制作項目。
- ロードマップStep7の共通敵AI基盤を作成。`EnemyAttackCycle`と`IEnemyAttackCycleBehaviour`が待機・予兆・攻撃・帰還の相を管理し、急降下型の鳥敵`EnemyDiver`で使用する。相の切替通知を公開し、将来アニメーションや視覚効果を状態に接続できる。Unity 6000.4.1f1のC#コンパイル成功。ユーザーが鳥敵の挙動確認完了を報告。具体的な敵バリエーションと個別の攻撃仕様は、ゲーム基盤がある程度固まった後に一緒に決める。
- `EnemyWalker`、`EnemyFlyer`、`BossController`は今回変更していない。固有の巡回・追尾・ボス攻撃を保ち、共通サイクルへ移すのはそれぞれのテレグラフ仕様を決めてから行う。
- 2026-12-02、ユーザーが既存飛行船ステージの上昇気流を確認し、すべて問題なく機能すると報告。共通AirCurrent値の復元後に進行不能は再発していないとの確認として記録する。
- 2026-12-02、Unity Editorの`Tools/Tech×Topia/生成Profileレビュー表を出力`を実行。工房Profileは開始2／中間6／終了2部屋、すべて12×8セル。難易度値は0〜5。部品poolはPlatform／Wall／Obstacle／Gimmick／Enemy各1種類・weight 1。出力されたすべての必須socketはpool候補1、`requiredPoolMissing=False`。環境上限は`mainRouteLimits=False`、初期値は水平1.5・垂直加速度4.4・上昇速度2・雲滞在1.2。読み取り専用レポートのため負荷スコアは算出せず、詳細設計時に決める。
- 2026-12-02、ユーザーがUnity Play Modeで独立Physics到達性チェックを実行。stage 0〜2各1,001件すべてgenerated、unreachable／missingGeometry／environmentFailures／failureSeedsは0。ユーザーはステージ進行も想定どおりと確認。
- 2026-12-01、相遷移イベント追加後のWindows／Mac Playerを再ビルドし、Build Finished: Successと出力ファイルを確認。成果物は`Builds/Win_0.5.0_final/TechTopia.exe`、`Builds/Mac_0.5.0_final.app`。Windows Playerは出発ボーナス→工房選択→stage 0を表示し、Player.logで`runSeed=1062266440 stageSeed=1062276447 chunks=[Workshop_Start,Workshop_Middle_E,Workshop_Middle_C,Workshop_End_B] ... result=OK ms=19`を確認。Mac実機はユーザーの手元にないため、ビルド成功までを確認範囲とする。
- 部屋難易度、socket、候補poolの読み取り専用レポート`StageGenerationProfileReport`を追加。初回batchmode／GUI起動はUnity License IPC問題で実行できなかったが、2026-12-02にUnity Editorからのレポート出力と内容を確認。
- ステージ部屋の詳細レイアウトと敵ごとの詳細行動は基盤安定後の共同設計事項とし、現在の提案を確定仕様として扱わない。
- 20 seedのPlay Mode確認はユーザー報告で完了。代表seedのGoal到達・Garage遷移も確認済み。
- Collider修正版のWindows Player Buildを起動し、工房選択後にPlayer.logの`result=OK`を確認。Mac Universal Playerもビルド成功。Mac上の実行確認は未実施。
- 部屋ごとの難易度予算、敵とギミックの頻度、エリア固有装備を使う任意報酬分岐を設計する。基本ルートは共通の地上1回＋空中1回のジャンプとダッシュを想定し、エリア固有装備を必須にしない。
- 敵の動きの共通部品化、エリア別Profile／テーマTile／敵・ギミックプールを拡張する。
- 飛行船などの別エリアへ広げる場合、消える雲と風・上昇気流を含む基本ルートの到達条件を検査する。
- 手作り部屋PrefabはEditor Builderから生成される。部屋レイアウトを修正するときはPrefabだけを直接編集せず、`WorkshopGenerationPrototypeBuilder`へ変更を反映して再生成する。
- Physics2D検査は現在も離散サンプル近似。全軌道の厳密証明や敵AIとの戦闘シミュレーションは今後の検討項目。
