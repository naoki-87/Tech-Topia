# Claude向け引き継ぎ：ステージ自動生成

## 依頼の目的

Tech×Topiaのステージを、壁・床・足場・障害物・ギミック・敵などの部品を組み合わせて自動生成できるようにする。ユーザーはエリアやステージを増やす前に、この生成方式を先に進めたい。まず工房エリアを試作対象にしている。

この資料を受け取ったら、最初に現在のUnityプロジェクトとこの資料内の現状を確認する。Play Mode確認がまだなら、生成コードを大きく拡張する前に、既存の工房生成を動かして不具合・重なり・通行性を確認する。その後、確認結果に基づいてユーザーの希望に沿って改善する。

生成共通ルール（Spawn/Goal、基本アクションだけの到達性、両端の上端+10セル壁、最低地面-10セルの全幅KillZone）は [STAGE_GENERATION_RULES.md](STAGE_GENERATION_RULES.md) を仕様の基準として扱う。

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

## 主なファイル

| ファイル | 役割 |
|---|---|
| `Assets/Scripts/Stage/StageChunk.cs` | 部屋Prefabの入口・出口・接続名・難易度 |
| `Assets/Scripts/Stage/StageGenerationProfile.cs` | 開始／中間／終了部屋、部品候補、中間部屋数の設定 |
| `Assets/Scripts/Stage/StagePart.cs` | 配置するPrefabの分類と抽選weight |
| `Assets/Scripts/Stage/StagePartSocket.cs` | 部品の種類、必須指定、出現確率、Scene Gizmo |
| `Assets/Scripts/Stage/StageGenerator.cs` | seedに基づく部屋選択・接続・部品配置 |
| `Assets/Editor/StageGenerationQualityCheck.cs` | 既知seed＋128 seedで成功率と再現性を集計するEditor品質チェック |
| `Assets/Scripts/Stage/StageLoader.cs` | 通常ステージ生成呼び出し、従来Prefabへのfallback、PlayerSpawn |
| `Assets/Scripts/Core/AreaData.cs` | エリアの生成Profile参照 |
| `Assets/Scripts/Core/RunState.cs` / `GameManager.cs` | 周回seedとラン状態 |
| `Assets/Editor/WorkshopGenerationPrototypeBuilder.cs` | 工房の部屋・部品PrefabとProfileをUnity Editorで生成 |
| `Assets/Data/Areas/WorkshopGenerationProfile.asset` | 工房の生成候補設定 |
| `Assets/Data/Areas/Area_Workshop.asset` | 工房エリア。`generatedStages`参照を持つ |
| `Assets/Prefabs/Stages/Generated/` | 生成済み部屋Prefabと部品Prefab |
| `STAGE_GENERATION_PLAN.md` | 方式と試作、確認項目の設計メモ |
| `STAGE_GENERATION_RULES.md` | Spawn／Goal、基本到達性、境界壁、KillZoneの共通仕様 |
| `PROJECT_STATUS.md` | プロジェクト全体の引き継ぎ状況 |

## 現在ある工房アセット

部屋Prefabは開始1、中間3、終了1。各部屋は幅12ユニット、Ground Tilemap、落下時のKillZoneを持つ。開始部屋に`PlayerSpawn`、終了部屋に`StageGoal`を置いている。Profileは中間2〜3部屋、同一ステージ内での中間部屋重複を避ける。

部品Prefabは以下の5種。

- `WorkshopPart_Walker`：既存の歩行敵Prefabを包んだEnemy部品。
- `WorkshopPart_RepairMachine`：既存の修理機械Prefabを包んだGimmick部品。
- `WorkshopPart_Block`：1セルの障害物。
- `WorkshopPart_RaisedPlatform`：横3セルの足場。
- `WorkshopPart_Wall`：縦3セルの壁。

中間部屋3種には必須のEnemy socketを各1つ配置済み。ほかにPlatform、Obstacle、Wall、Gimmick socketがあり、合計10 socketを確認している。修理機械は中間部屋の1つにある任意Gimmick socketから選ばれる。

## 確認済みと未確認

### 確認済み

- Unity 6000.4.1f1のbatchmodeで`SteamEngineer.EditorTools.WorkshopGenerationPrototypeBuilder.Build`を実行し、部屋・部品PrefabとProfileを再生成した。
- ビルダーの完了ログ、batchmodeの正常終了、C#コンパイルエラーがないことを確認した。
- `Area_Workshop.generatedStages`がProfileを参照し、部品Prefab5種と中間部屋のsocketが作られていることを確認した。
- `git diff --check`を実行した。
- ClaudeレビューT0相当の読み取り照合で、PlayerControllerとPhysics2Dの値を確認した。移動速度6、ジャンプ速度12、Gravity Scale 3、ダッシュ速度16／0.15秒、重力-9.81。
- T1ログ改善コードを追加。Unity 6000.4.1f1 batchmodeは終了コード0で、C#コンパイルエラーなし、ビルダー完了を確認した。run seed、stage seed、エリア／ステージ、部屋名、種別別部品数、スキップsocket、fallback理由、所要時間を1行にまとめる。
- 部品footprint、重複／範囲外／連続障害検査、ギミックsocket優先、stage全幅KillZone、PlayerSpawn直接参照、修理機械の半セル配置補正、Middle_Bの2セル穴を実装済み。chunk接続をまたぐ床高・連続障害幅の判定も追加し、batchmodeコンパイルとBuilder成功を確認。共通ルールは`STAGE_GENERATION_RULES.md`を参照。
- ユーザーがseed `1096923608` でPlay Modeを実行し、生成成功ログを返した。選択chunkはStart→Middle_C→Middle_A→Middle_B→End。部品はEnemy3/Gimmick1/Platform1/Wall1、Obstacle0、`ms=33`。
- 初回プレイでKillZone未発火／修理機械の埋まり、別runでSpawn／Goal判定によるfallbackが見つかった。判定を生成済みchunk instanceに対して行うよう修正し、失敗理由を個別化。batchmode再コンパイルとBuilder実行後、ユーザーが生成ルールどおりの表示、KillZone、修理ギミックの正常動作を確認。

### 未確認（最優先）

- 複数seedとエリア通しで通常ステージが安定するか。
- 敵の挙動、StageGoalからガレージへの進行、複数seedでの生成品質。
- 部品のCollider、レイヤー、Sprite、敵との重なりや複数seedでの通行性。chunk接続をまたぐ判定は実装したが、Play Mode未確認。
- seedが同じとき再現し、異なるseedで部屋／部品の組み合わせが変わるか。
- 既存Prefabへfallbackした場合も正常にプレイできるか。
- 成功／fallback両方の`[StageGen]`ログを確認済み。旧仕様の品質チェックでは既知seed＋128 seedの129件が全て生成成功し、失敗理由・同seed不一致なし。
- Unity Editorを閉じた状態でbatchmodeコンパイルとWorkshop Builderを実行済み。正常終了し、C#コンパイルエラーなし。GroundInteriorを含むPrefab/Profileを再生成。ユーザーPlay Mode報告で生成、KillZone、修理ギミック、4セル地面と穴を確認済み。
- 新しい厚み品質検査で`GROUND_SURFACE_MISSING`が出た原因は、部品Prefab内の同名`Ground` Tilemapを拾う検査側の誤り。`StageGenerationQualityCheck`をチャンク直下のGridだけ検査するよう修正。ユーザーの修正版実行結果は既知seed `806796874` と `1000..1127` で129/129成功、失敗理由・同seed不一致なし。
- ユーザーPlay Mode確認で、地面内部4セルの厚みと穴が正常。従来のKillZoneと修理ギミックも正常動作確認済み。新しいchunk接続判定を複数seedでPlay Mode確認し、その後エリア展開へ進む。
- Editor品質チェックはUnity Tools > Tech×Topia >「工房ステージ生成品質チェック（128 seed）」で再実行できる。既知fallback seed `806796874` と `1000..1127` を各2回生成する。
- 初期の各部屋別KillZoneとMiddle_Bの穴配置には問題があったが、全幅KillZoneと2セル穴に更新済み。ユーザーPlay Mode確認ではKillZoneが動作。

生成コードやEditorビルダーの実行成功は、ゲーム内での動作確認を意味しない。資料ではこの区別を保つこと。

## 実装上の注意点・レビュー観点

1. `StageGenerator.PlaceParts`はfootprintによるchunk内の重なり・範囲確認と簡易ルート判定、chunk接続をまたぐ障害幅を確認する。Collider形状による厳密な占有・物理ジャンプ軌道の判定はしない。
2. 部品PrefabはsocketのTransform位置・回転へルートを合わせる。Tilemap部品はroot原点基準で作られているため、socket位置をセル基準で設定する。
3. 中間部屋CのPlatform socketとGimmick socketは近接するため、配置時の重なり検査とギミック優先を維持する。
4. Middle_Bの穴はx=5,6のy=-1を開け、上段タイルを置かない構成で生成済み。
5. 歩行敵Prefabはwrapperの子オブジェクト。Root/childのレイヤー、初期化処理、敵AIの有効化は複数seedのPlay Modeで確認する。
5. `StageGenerator`はUnityのglobal `Random.state`を保存・復元している。再現性を壊さないよう、追加の乱数利用もこのseed付き生成処理内に閉じ込める。将来的には独立した乱数Generatorへ置き換える案もある。
6. `avoidRepeatingChunks`は同じステージ内の部屋再利用を制限する。Profile候補数や中間部屋数を変える際は、選択不能でfallbackしないよう候補数を確認する。
7. 生成成功時は`StageLoader`がreportのSpawn参照を使う。手作りPrefabへfallbackした場合は`GameObject.Find("PlayerSpawn")`を使う。
8. 現状の自動生成は横方向の`Ground`接続が中心。縦分岐、報酬ルート、エリア別の敵・素材・ギミック表現は未実装。
9. 今後、コードを変更する前にUnityプロジェクトと作業ツリーの差分を確認し、ユーザーの既存変更を上書きしない。

## Claude・Codex・ユーザーの役割

- Claude：企画・生成ルールの整理、選択肢やバランス案、Unityでの操作手順と確認観点、既存実装の設計レビューを担当する。Claude環境からプロジェクトへ直接アクセスできる場合は、作業前にパスと現状を確認する。アクセスできなければ、確認できたふりをせず、Codexへ渡す具体的な変更仕様・パッチ手順を作る。
- Codex：共有プロジェクトのコード調査・編集、Editorビルダーとアセット作成、Unityコンパイル／生成ログ確認、進捗記録を担当する。
- ユーザー：ゲーム体験・企画方針の最終決定をする。合意前のClaude/Codex提案は未確定案として扱う。
- 作業がどちらの環境で行われても、実装後に`PROJECT_STATUS.md`、この資料、`STAGE_GENERATION_PLAN.md`を同期して引き継ぎ可能にする。

## 次の作業手順

1. 新しいchunk接続判定と4セル地面をPlay Modeで複数seed確認する。品質チェック上の地面厚み・穴抜け・接続・再現性は129/129で確認済み。
2. 通行性が保てなければchunkを手作り追加または候補制約を強め、工房で安定したら他エリアへ広げる。
3. 安定したら難易度予算、敵／ギミック頻度、報酬部屋へ拡張する。

## Claudeへ最初に渡す依頼文

「この引き継ぎ資料を読み、まず記載されたUnityプロジェクトと現在の状態を確認してください。最初の作業は既存の工房ステージ自動生成をPlay Modeで検証することです。コード変更やテスト追加の前に、プロジェクト内の指示と未コミット差分を確認してください。Unityを操作できない場合は、実装済みと未確認を混同せず、必要なPlay Mode確認手順と、Codex側で続けるための具体的な修正案を提示してください。ユーザーが合意していないゲーム仕様は決定事項にしないでください。」
