# プロジェクト進捗

## 目的

Tech×Topia は、スチームパンク×ローグライト×横スクロールアクションのドット絵ゲーム。短いステージを攻略し、エリア選択、装備・素材の成長、遺物などを通じて周回する。完成構想は6エリア×各5ステージ、展示版は2エリアを各2回使う計4エリア・1エリア3ステージ。

## 決定事項

- Unity Editor 6000.4.1f1、URP 2D。装備4部位、ティアと工房ランクは5段階。
- Step4はユーザー報告で完了。
- 新エリアや個別ステージを増やす前に、ステージ自動生成を先行する。
- 自動生成は手作り部屋Prefabをseedで接続する方式。ボスステージは当面手作りPrefab。
- 生成Profileが割り当て済みなのは棄てられた工房のみ。無人の飛行船は未設定のため、通常ステージは従来の手作りPrefabを使う。
- 部屋をつないだ後、壁・足場・障害物・ギミック・敵の独立Prefabをソケットへ配置するモジュール方式を追加する。
- 方針はハイブリッド。通路・穴・重要ギミックは手作りし、検証済みchunkを自動接続する。自動部品配置は占有と通路検査に通るものに限る。全面手作りへ戻すかは比較後に決める。
- ステージ生成の共通ルールを確定：PlayerSpawn／StageGoal必須、通常移動＋通常ジャンプだけで到達、最上部から10セル上まで両端壁、最低地面から10セル下にステージ幅+左右各10セルのKillZone。仕様本文は [STAGE_GENERATION_RULES.md](STAGE_GENERATION_RULES.md)。
- Claudeは企画・仕様案と手順／レビュー、Codexはプロジェクト調査・コードとUnity実装・アセット生成・進捗記録を担当する。ゲーム体験に関わる最終判断はユーザーが行い、未承認の提案は決定事項にしない。

## 完了したこと

- タイトルから結果までの基本進行、戦闘、セーブ、装備・素材・実績等の基盤。
- Step4（出発ボーナス、エリア条件、初期装備進化）。Step4aはユーザー報告で適用・確認済み。Step4bはコード実装済み。
- `StageChunk`、`StageGenerationProfile`、`StageGenerator` と、`AreaData`／`StageLoader` の接続を実装。生成失敗時は従来Prefabへ戻る。
- `StagePart` と `StagePartSocket` を追加。部品種別ごとの重み付き抽選、任意ソケットの出現率、必須部品がない場合のフォールバックを実装。
- 工房の敵・修理機械・ブロック・足場・壁の部品Prefabと、各部屋へのソケット設置を行うEditorビルダーを更新。
- Unity Editor 6000.4.1f1のバッチでビルダーを実行し、工房の部屋Prefab、部品Prefab 5種、ソケット、Profileを再生成。`Area_Workshop.generatedStages` の参照を確認した。ログ上でビルダー完了・正常終了し、C#コンパイルエラーなし。
- 設計、試作の内容、プレイ確認項目を [STAGE_GENERATION_PLAN.md](STAGE_GENERATION_PLAN.md) に記録。
- Claude側で引き継ぐためのコード構成、既知の注意点、最初の依頼文を [CLAUDE_STAGE_GENERATION_HANDOFF.md](CLAUDE_STAGE_GENERATION_HANDOFF.md) に記録。

## 作業中

- Claude作成の提案・手順をCodexが実装する場合は、指示内容を鵜呑みにせず、既存プロジェクトとの整合を確認してから適用する。
- ClaudeレビューT0相当の実コード照合を実施。`PlayerController` は移動6、ジャンプ12、Gravity Scale 3、ダッシュ16×0.15秒、Physics2D重力-9.81。壁socketはMiddle_Aの(2,4)で、地上通路を直接塞ぐ配置ではない。Middle_CのPlatform(3,0)とGimmick(5,0) socketは部品が重なる可能性がある。
- T1ログを実装。Unity 6000.4.1f1 batchmodeは終了コード0、C#コンパイルエラーなし。ユーザーのPlay Mode報告で、seed `1096923608`／stageSeed `1096933615`、部屋列Start→Middle_C→Middle_A→Middle_B→End、部品数Enemy3/Gimmick1/Platform1/Wall1、`result=OK ms=33` の実ログを確認。
- 初回Play ModeでKillZone未発火／修理機械の埋まり、別runではSpawn／Goal判定によるfallbackが見つかった。KillZone全幅化、Spawn参照、修理機械配置、Spawn／Goal判定を修正し、ユーザーが再確認。生成ルールに沿って表示され、KillZoneと修理ギミックも正常動作。
- 発生した`FALLBACK(SPAWN_OR_GOAL_NOT_BASICALLY_REACHABLE)`は、Spawn／Goal判定を配置後のchunk instanceに移して解消。ユーザーが後続Play Modeで生成成功を確認。
- 共通ルールに沿った生成、KillZoneの落下時動作、修理ギミックをユーザーがPlay Modeで確認済み。品質チェックはユーザーがEditorメニューから実行し、129/129生成成功・同seed不一致なし。
- chunk接続の座標一致・床高さ差・障害幅を全体で検査し、部品配置候補も接続後のルート幅で再判定する処理を追加。Unity 6000.4.1f1 batchmodeでコンパイルとBuilderは正常終了。今回の接続判定はPlay Modeで未確認。
- ユーザー実行の品質チェックは既知fallback seed `806796874` とseed `1000..1127` の計129件で生成成功129/129、失敗理由なし、同seed構成の不一致なし。
- 新ルールとして、地面表面の下に内部タイルを4セル配置し、穴部分は内部層も開ける。Profileに表面／内部のTile参照を分け、Workshop Builderで`GroundInterior`を含むchunkを再生成済み。C#エラーなし。
- 更新版の品質チェックで出た`GROUND_SURFACE_MISSING`は、チャンク内の部品Prefabにある同名Tilemapを拾っていた誤検出だった。チャンク直下GridのTilemapだけを検査するよう修正し、Builder実行・コンパイルが正常終了。
- 修正版の品質チェックをユーザーが実行し、既知seed `806796874` とseed `1000..1127` の計129件が `generated=129/129`、失敗理由なし、同seed構成の不一致なし。ユーザーがPlay Modeで床の4セル厚みと穴も問題ないことを確認。
- Spawn／Goalの基本ルート判定をPrefab asset上ではなく、配置後の生成chunkに対して行うよう修正し、失敗理由を細分化。Unity 6000.4.1f1 batchmodeで再コンパイルとBuilder再実行が正常終了し、C#エラーなし。ユーザーがPlay Modeで生成、KillZone、修理ギミックの正常動作を確認。
- Unity Editorを閉じた状態でbatchmodeコンパイルとWorkshop Builderを実行済み。4セル地面を含むchunkとProfileを再生成し、C#エラーなし。既存の`FindFirstObjectByType`非推奨警告は残る。
- 既存スクリプトのAPI非推奨警告は残る。
- Step4bのゲーム内確認と、24px基準の自作ドット絵への移行は未完了。

## 次にすること

1. 新しいchunk接続判定と4セル地面をPlay Modeで複数seed確認する。品質チェックではseedごとの生成成功・再現性が確認済み。
2. 通行性とKillZoneを複数seedで確認し、工房で安定したらエリア別Profileと部品カタログへ広げる。

## 未解決点

- ユーザーがPlay Modeでルールどおりの生成、KillZone、修理ギミック、床の4セル厚みと穴の正常動作を確認済み。品質チェックで129 seedの生成成功と同seed再現性も確認済み。複数seedのPlay Modeとエリア通しの検証は未実施。
- chunk間の床高さ差と連続障害幅の検査コードは追加済みだが、新しい判定のPlay Mode確認は未実施。Physics2Dジャンプ軌道の完全証明ではない。
- 工房以外のエリアProfileと部品カタログは未作成。
- 難易度調整、分岐報酬は未実装。
- seedの手動指定による生成再現機能は未実装。
- Step4bのUnity上の動作確認、アート制作、展示・配布時期は未確認。
