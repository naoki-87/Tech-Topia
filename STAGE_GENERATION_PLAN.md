# ステージ自動生成

共通仕様の単一基準は [STAGE_GENERATION_RULES.md](STAGE_GENERATION_RULES.md)。生成Profileやchunkを増やすときは、Spawn/Goal、基本アクション到達性、両端壁、全幅KillZoneの各ルールを守る。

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
- 周回seedから各ステージのseedを作り、生成器の実行後にUnity乱数状態を復元。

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
- 中間部屋3種：平坦な上段足場、小さな段差のある渡り、低い足場の配置。敵・追加足場・壁・障害物・修理ギミック用のソケットを配置。
- 終了部屋1つ：Goal prefab／StageGoal付き
- 全部屋：12ユニット幅、同じGroundソケット。表面`Ground`と内部`GroundInterior`を分離し、歩行面の下に4セルの内部層を置く。穴では両tilemapとも開ける。現在は仮素材としてSquareを両方に割り当てる。生成時にはchunk個別のKillZoneを無効化し、全幅のStageKillZoneを一つ配置する。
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


## 次の拡張

- 部屋ごとの難易度予算、敵とギミックの頻度、報酬分岐。
- Physics2Dの実ジャンプ軌道に基づく到達性の精密化。
- エリア別Profile、テーマTile、敵・ギミックプール。
- 複数seedの品質チェックと新しいchunk接続判定をPlay Modeで確認する。
- seedの表示や入力による再現機能。
- ボスアリーナ生成は通常ステージの接続が安定してから検討。
