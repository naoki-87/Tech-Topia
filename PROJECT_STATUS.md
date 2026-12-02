# プロジェクト進捗

## 目的

Tech×Topia は、スチームパンク×ローグライト×横スクロールアクションのドット絵ゲーム。短いステージを攻略し、エリア選択、装備・素材の成長、遺物などを通じて周回する。完成構想は6エリア×各5ステージ、展示版は2エリアを各2回使う計4エリア・1エリア3ステージ。

## 決定事項

- Unity Editor 6000.4.1f1、URP 2D。装備4部位、ティアと工房ランクは5段階。
- Step4の実装状況：Step4aは適用・ユーザー確認済み。Step4b（初期装備進化）はコード実装済みだが、ゲーム内動作確認は未記録。
- 新エリアや個別ステージを増やす前に、ステージ自動生成を先行する。
- 自動生成は手作り部屋Prefabをseedで接続する方式。ボスステージは当面手作りPrefab。
- 1ステージは4〜5部屋、全長48〜60ユニットを当面の設計目標とする。工房は12ユニット幅の部屋を4〜5部屋つなぐ。
- 1エリアの部屋Prefab目標は、開始2・中間6・終了2種類の計10種類。まずは工房の部屋作成を中心に品質を固める。
- 生成Profileが割り当て済みなのは棄てられた工房のみ。無人の飛行船は未設定のため、通常ステージは従来の手作りPrefabを使う。
- 部屋をつないだ後、壁・足場・障害物・ギミック・敵の独立Prefabをソケットへ配置するモジュール方式を追加する。
- 方針はハイブリッド。通路・穴・重要ギミックは手作りし、検証済みchunkを自動接続する。自動部品配置は占有と通路検査に通るものに限る。全面手作りへ戻すかは比較後に決める。
- ステージ生成の共通ルール：PlayerSpawn／StageGoal必須、基本ルートは通常移動・通常ジャンプ（地上1回＋空中1回の合計2回）・ダッシュで到達可能、エリア固有能力は任意報酬ルートのみ、最上部から10セル上まで両端壁、最低地面から10セル下にステージ幅+左右各10セルのKillZone。飛行船は消える雲を使い、風は妨害程度に制限する。仕様は [STAGE_GENERATION_RULES.md](STAGE_GENERATION_RULES.md)。
- Claudeは企画・仕様案と手順／レビュー、Codexはプロジェクト調査・コードとUnity実装・アセット生成・進捗記録を担当する。ゲーム体験に関わる最終判断はユーザーが行い、未承認の提案は決定事項にしない。

## 完了したこと

- タイトルから結果までの基本進行、戦闘、セーブ、装備・素材・実績等の基盤。
- Step4の出発ボーナス・エリア条件・初期装備進化を実装。Step4aはユーザーが適用・確認済み。Step4bはコード実装済みで、ゲーム内確認は未記録（未解決点にも記載）。
- `StageChunk`、`StageGenerationProfile`、`StageGenerator` と、`AreaData`／`StageLoader` の接続を実装。生成失敗時は従来Prefabへ戻る。
- `StagePart` と `StagePartSocket` を追加。部品種別ごとの重み付き抽選、任意ソケットの出現率、必須部品がない場合のフォールバックを実装。
- 2026-11-29にUnity batchmodeで工房詳細品質チェックを再実行。run seed 1000〜1999＋回帰seedの計1001件をstage 0〜2ごとに検査し、各stage 1001/1001生成・監査合格、fallback 0、footprint重複0、同seed不一致0、globalRandomIsolation PASS。
- 2026-11-30にGroundInterior Collider欠落チェックを加えた監査を再実行。回帰seed＋1000〜1999をstage 0〜2で処理し、各stage 1001/1001生成・監査合格、Collider欠落を含むfailure 0、fallback 0、重複0、再現性不一致0、globalRandomIsolation PASS。
- ユーザーがPlay Modeで20個のseedを確認し、生成自体は問題なかったと報告。床下3セル目付近から当たり判定が途切れる点と、ステージが殺風景で今後作り込みたい点を報告。
- 2026-11-30にWindows PlayerをCollider修正版から再ビルドし起動。タイトル→出発ボーナス→工房選択→ステージを表示し、Player.logで`runSeed=97321353`, `stageSeed=97331360`, `chunks=[Workshop_Start,Workshop_Middle_D,Workshop_Middle_B,Workshop_Middle_C,Workshop_End_B]`, `result=OK`を確認。新しいPrefabでのステージ生成まで確認済み。
- Mac Universal PlayerはCollider修正後、および2026-12-01の最新版ともビルド成功。ユーザーの手元にMac実機がないため起動確認はできない。Mac実行確認は現在の作業条件では対象外とする。
- 2026-12-01に`EnemyAttackCycle`の相遷移イベント追加後、Windows Player（`Builds/Win_0.5.0_final/TechTopia.exe`）とMac Universal Player（`Builds/Mac_0.5.0_final.app`）を再ビルドし、両方のBuild Finished: Successと出力ファイルを確認。Windows最終Playerはタイトル→出発ボーナス→工房選択→生成ステージ表示まで確認し、Player.logで`runSeed=1062266440`, `stageSeed=1062276447`, `chunks=[Workshop_Start,Workshop_Middle_E,Workshop_Middle_C,Workshop_End_B]`, `result=OK ms=19`を確認。Mac実機は手元にないため未起動。
- ロードマップStep7の敵AI共通化に着手。待機→予兆→攻撃→帰還を回す`EnemyAttackCycle`と`IEnemyAttackCycleBehaviour`を作り、急降下型`EnemyDiver`（鳥敵）へ統合。Unity 6000.4.1f1でC#コンパイル成功し、ユーザーがゲーム内の挙動確認完了を報告。他敵種へは各行動仕様を共同決定してから適用する。
- 部屋負荷と候補プールを読み取り専用で一覧化するEditorレポート`StageGenerationProfileReport`を追加。初回のbatchmode／GUI起動はLicense IPC問題で実行できなかったが、2026-12-02にUnity Editorでレポート出力を確認。
- 飛行船エリアの消える雲、操作を妨げる程度の風・上昇気流、基本ルート共通アクション、エリア固有装備で開く任意報酬ルートを[STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md](STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md)に記載。方針はユーザー合意済み、詳細検査と部屋設計は作業中。
- 工房の敵・修理機械・ブロック・足場・壁の部品Prefabと、各部屋へのソケット設置を行うEditorビルダーを更新。
- Unity Editor 6000.4.1f1のバッチでビルダーを実行し、工房の部屋Prefab、部品Prefab 5種、ソケット、Profileを再生成。`Area_Workshop.generatedStages` の参照を確認した。ログ上でビルダー完了・正常終了し、C#コンパイルエラーなし。
- 設計、試作の内容、プレイ確認項目を [STAGE_GENERATION_PLAN.md](STAGE_GENERATION_PLAN.md) に記録。
- Claude側で引き継ぐためのコード構成、既知の注意点、最初の依頼文を [CLAUDE_STAGE_GENERATION_HANDOFF.md](CLAUDE_STAGE_GENERATION_HANDOFF.md) に記録。

## 作業中

- 2026-12-01合意の共通移動を実装し、空中ジャンプは全装備で合計2回（地上1回＋空中1回）に固定。ユーザーがジャンプ動作を確認済み。飛行船の既存手作りステージで使う上昇気流は、過去の弱体化によって進行不能になるルートが発生したとの報告を受け、共通上昇速度上限を従来値8へ戻し、AirCurrent共通Prefabの水平押し上限も3へ戻した。個別ステージの気流値は30前後の既存設定を保持。ユーザーが全ての上昇気流を確認し、問題なく動作すると報告済み。

- Claudeレビュー後の資料整合、20 seedのユーザーPlay Mode確認、床下Collider修正後のEditor監査、Windows最終Player上の工房生成確認が完了。ロードマップStep7の敵AI共通サイクルを実装し、ユーザーがBirdの挙動確認完了を報告。相の変化を通知するイベントも追加し、後から演出・アニメーションを接続できるようにした。Unity C#コンパイル成功。Mac版はビルド成功、実機未所持のため起動確認なし。
- 床下の衝突判定不足を修正。ユーザーがUnity EditorでWorkshop Generation Prototypeを再生成し、Play Modeで床下の地形全体に当たり判定があり、穴も正常に落下できることを確認済み。修正版のCollider欠落検査を含む詳細seed監査も全件合格。
- 20 seedの手動確認はユーザー報告で完了（全seedで生成に問題なし）。個別seedのログは未記録。
- ステージ構成の詳細と敵ごとの具体的な行動仕様は、生成・共通行動などの基盤がある程度固まった時点でユーザーと一緒に決める。現時点では詳細を確定しない。
- Claudeへの引き継ぎ準備が完了。依頼文は[CLAUDE_STAGE_GENERATION_HANDOFF.md](CLAUDE_STAGE_GENERATION_HANDOFF.md)末尾にあり、次は任意報酬ルートの実装設計レビューを依頼する。工房生成検査、Profileレポート、飛行船上昇気流の確認結果を反映済み。

## 次にすること

1. **完了**：Unity Editorで`Tools/Tech×Topia/生成Profileレビュー表を出力`を実行。開始2・中間6・終了2部屋（各12×8）、部品poolは種別ごとに1候補、表示された全socketで必須候補不足なし。難易度値は0〜5。詳細は`STAGE_GENERATION_PLAN.md`。
2. **完了**：Play Modeで`Tools/Tech×Topia/工房ステージ独立到達性チェック（1000 seed×3 stage）`を実行。stage 0〜2の各1,001件すべてでgenerated=1001、unreachable=0、missingGeometry=0、environmentFailures=0、failureSeeds=[]、cancelled=False。ユーザーがステージ進行も想定どおりと確認。
3. **完了**：ユーザーが飛行船の各上昇気流を確認し、すべて問題なく機能すると報告。生成Profile用の風上限は未有効化のまま保つ。
4. Claude案[CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md](CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md)について、報酬ポケット／報酬内容と素材倍率／未所持時の表示／ゲートの属性表示／出現率の5点をユーザーが判断する。合意後、任意報酬ルートの装備ゲート・入退場・報酬処理・独立到達性検査を実装する。現在は宣言用`StageRouteDefinition`と基本ルート検査からのCollider除外まで。
5. 飛行船の生成Profileと部屋カタログを設計する。既存手作りステージの上昇気流はユーザー確認済み。生成Profileの風・雲上限は、生成ルートの回帰検査後に有効化する。
6. 他敵種は役割・予兆・攻撃・帰還の仕様を共同決定した後、`EnemyAttackCycle`へ適用する。
7. 工房の部屋は仮素材で視覚情報が少ない。背景・地形・装飾・ギミック・敵の見せ方を作り込む。

## 未解決点

- Mac Playerはビルド成功。ユーザーの手元にMac実機がないため実機起動・工房生成確認はできず、確認範囲外。
- `StageGenerationProfileReport`は2026-12-02にUnity Editorで実行済み。工房の開始2・中間6・終了2部屋を出力し、部品候補は各種1つ、報告対象の必須socketに候補不足なし。レポートは難易度値とsocket/pool情報の一覧であり、部屋負荷の総合スコアは算出しない。
- 20 seedの生成、代表seedのGoal→Garage、床下Collider修正後のPrefab再生成とPlay Mode動作（地面内部の衝突・穴からの落下）、修正版Collider検査を含む詳細監査は確認済み。
- Physics到達性チェックを地上ジャンプ＋空中ジャンプ、ダッシュ軌道、基礎エネルギー容量・回復待ち、風のサンプルに対応。2026-12-02にUnity Play Modeでstage 0〜2を各1,001件検査し、unreachable／missingGeometry／environmentFailures／failureSeedsすべて0。ユーザーもステージ進行が想定どおりと確認。AirCurrentは弱体化で既存飛行船の一部が進行不能になったため既存値へ復元し、新Profileだけで環境上限を設定できるようにした。工房Profileではこの上限は無効。
- 工房以外のエリアProfile・部屋・部品カタログ、難易度調整、分岐報酬ルートのゲーム動作は未実装。報酬ルート宣言用データと基本到達性検査からの除外は実装済み。基本ルートの共通移動、報酬ルートのエリア固有能力、飛行船の雲と弱い風の方針はユーザー合意済み。
- 任意報酬ルートの仕様案を[CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md](CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md)に保存。報酬ポケット方式、素材／回復の組み合わせ、エリア条件倍率、未所持でも表示するか、属性表示、1ステージ0〜1個／50%は未合意。コード実装はユーザー判断待ち。
- Step4bのUnity上の動作確認、自作24pxドット絵、展示・配布手順は未完了。
- 既存コードにFindFirstObjectByTypeの非推奨警告が残る。
