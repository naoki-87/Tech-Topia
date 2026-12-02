# ステージ生成の共通ルール

この文書を、自動生成ステージの共通仕様の基準とする。新しいエリア／chunk／部品を加えるときは、ここに記載した制約を守る。仕様変更はユーザーの判断後にこの文書と関連資料へ反映する。

基本ルートの共通移動、任意のエリア固有装備報酬ルート、飛行船の消える雲と弱い風はユーザー合意済み。詳細な部屋設計とPhysics検査の拡張は[STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md](STAGE_GENERATION_NEXT_PHASE_PROPOSAL.md)に沿って進める。

## 基本の到達条件

1. 生成した各ステージにPlayerSpawnとStageGoalを必ず1つずつ置く。
2. PlayerSpawnからStageGoalまでの基本ルートは、全装備共通の通常移動、通常ジャンプ（地上で1回、空中で追加1回の合計2回）、エネルギー消費ダッシュを使って到達できる。エリア固有装備の特殊アクションやパッシブは基本ルートの必須条件にしない。能力の連続使用はエネルギー残量と自然回復を含めて検査する。
3. 現在のPlayerController値から安全側の上限を、段差2セル、連続した穴／障害物4セルとする。段差や穴を作るchunkは位置・幅を記録し、生成時に検査する。部品は占有フットプリントを持ち、他部品との重なり、chunk外配置、基本ルートを塞ぐ組み合わせを拒否する。
4. chunkの入口・出口は基本ルートにつながり、次のchunkとの接続位置・高さを一致させる。検査できない地形は自動生成候補にしない。

## 地面の厚み

- 地面の表面セルから下へ、内部セルを**4セル**続けて配置する。側面や地面下の空が見えない厚みにする。
- 表面タイルと内部タイルは別素材を使えるよう、`StageGenerationProfile`に別々のTile参照を持たせる。現在の試作では仮タイルとして同じSquareを設定している。
- 落下穴・通路の空間では、表面セルだけでなく4セル分の内部セルも置かない。穴の下まで地形が続いて通行を塞がないようにする。
- `Ground`表面と`GroundInterior`の両Tilemapに当たり判定を持たせる。`GroundInterior`は表面と同じ穴配置を保ち、地面の下側にも床下4セル分の衝突形状を作る。KillZoneは最も低い歩行可能な地面表面から10セル下に置く。両端壁の下端は、`Ground`と`GroundInterior`を含む地面タイルのうち最も低いセルの下端にそろえる。

## ステージ両端の壁

- 左右のステージ端に、プレイヤーがステージ外へ抜けない衝突壁を置く。
- 壁の下端は、`Ground`／`GroundInterior`の全地面タイル中、最も低いセルの下端から始める（現行実装の`lowestGroundCellY`）。
- 壁の上端は、生成済みステージ内の有効なRenderer／Collider2D boundsのうち最も高いY座標から**さらに10セル上**にする。
- 1セル厚の壁をステージの左端の1セル外側と右端のセル位置に配置する。壁タイルはエリアの生成Profileで指定する。

## KillZone

- 生成ステージ全体を覆うKillZoneを1つ配置する。各chunkに別々のKillZoneを置かない。
- 基準Yはステージ内で最も低い地面の上面とし、KillZoneの中心をそこから**10セル下**に置く。
- 横幅はステージの幅に**左右各10セル**を加える（ステージ幅+20セル）。
- KillZoneは開始部屋のPlayerSpawnを直接参照し、接触したプレイヤーへ既定ダメージを与えて、その位置へ戻す。

## 部品のセル座標と配置原点

- `StageChunk`内の整数座標は、各セルの左下角を表す。工房chunkでは`routeFloorY=0`で、歩行面の表面タイルはセル`y=-1`にあり、その上端が`y=0`。
- `StagePartSocket`のTransformを部品Prefabのroot配置原点として使う。生成器はソケットのchunkローカル座標を整数セルへ丸め、そのセルをfootprintの左下起点として占有検査する。
- Tilemap部品のセル座標はPrefab root配下のGrid内で指定し、通常は(0,0)をfootprintの左下セルにする。絵や子オブジェクトを地面上に置くオフセットが必要なら、rootではなく子Transformに設定する（例：修理機械の子を(+0.5,+0.5)ずらす）。

## 検査拡張として残る事項

- 基本ルート上の障害は、共通移動（通常ジャンプ、地上1回＋空中1回の合計2回、ダッシュ）で通過できるよう設計する。現行生成Profileのセル単位ヒューリスティック（段差2、連続障害4）は旧来の保守値である。独立Physics検査をUnity上で再実行し、その結果とプレイ確認を見てから値を調整する。
- エリア固有装備の特殊アクションまたはパッシブを必要とする経路は任意報酬ルートに限り、報酬を設定する。基本ルートから分岐して報酬後に基本ルートへ戻り、利用しなくてもGoalへ到達できる構造にする。`StageRouteDefinition`の宣言と基本到達性検査からの除外は試作実装済みだが、報酬ルートの実データ、装備別到達性、報酬の実行処理は未実装。除外方式にはドア等の障害物まで検査しないリスクがある。代替案は未合意のため、仕様案`CLAUDE_SPEC_OPTIONAL_REWARD_ROUTES.md`のレビューを経て決める。

## 生成方式

- 通路、落下穴、重要ギミックは手作りchunk内で設計する。通行を確認したchunkをseedで接続するハイブリッド方式を基本とする。
- ランダムに置く部品はfootprintと通路への影響を定義し、検査に通った位置だけへ配置する。競合した場合は重要ギミックを優先し、任意部品を省く。
- 生成に失敗したときは従来の手作りステージPrefabへfallbackし、ログに失敗理由を残す。
- このセル検査は保守的な事前判定であり、Physics2Dの全ジャンプ軌道を数学的に証明するものではない。独立Physics到達性チェッカーは通常ジャンプ、空中追加ジャンプ、ダッシュ、基礎エネルギー容量、安定床での回復待ちを離散サンプルする。2026-12-02のUnity Play Mode実行では工房stage 0〜2の各1,001件が合格（unreachable／missingGeometry／environmentFailures／failureSeedsすべて0）。風の現在位置サンプルは含むが、全ての風タイミングや雲の消失・復帰時刻は証明しない。chunk接続をまたぐ床・障害物の連続性も検証し、新しい地形形状や複数段の経路はPlay Modeで確認済みのchunkとして登録する。

## 実装箇所

- `StageGenerationProfile`：基本移動の旧段差・穴ヒューリスティック、表面／内部タイル、地面内部の深さ、境界壁タイル。任意の生成Profileでは基本ルート用風の上限と雲の最低滞在時間も設定できる（既定では無効）。
- `StageChunk`：グリッド寸法、基準ルート床、既知の穴と段差。
- `StagePart`：種別、footprint、メインルートを塞ぐか、特殊能力が必要か。`StageRouteDefinition`は基本／任意報酬ルート、必須エリア装備・アクション／パッシブ、報酬説明を宣言し、任意ルートのColliderを基本到達性検査から外す。
- `StageGenerator`：Spawn／Goal確認、chunk接続をまたぐ床高さ・障害幅、部品配置後の経路、両端壁、全幅KillZoneを事前検査・作成。
- `StageGenerationQualityCheck`：既知seed＋128 seedで基本成功率と同seed再現性を集計するEditor品質チェック。
- `StageGenerationExtendedQualityCheck`：stage 0〜2別に回帰seed＋1000 seedを集計し、生成/fallback、地面厚み、部品footprint重複、部品分布、chunk列の多様性、同seedの配置一致、Unity global Random非干渉を確認する。
- `StageGenerationPhysicsReachabilityCheck`：Colliderに基づく独立到達性、境界速度、頭上クリアランスのEditor検査。到達性は通常移動・通常ジャンプに加え、空中追加ジャンプとダッシュを閉塞地点でサンプルする。各行動列は基礎エネルギー容量内、安定足場では回復待ち可能とする近似。風はCollider範囲のサンプル値を反映する。更新版は2026-12-02にUnity Play Modeで工房stage 0〜2を各1,001件実行し、到達不能・geometry欠落・環境違反なし。全軌道の証明や雲の消失タイミングは対象外。Play Mode実行で確認する。
- `StageChunkValidationTool`：選択Prefabまたは工房カタログの接続、穴、地面厚み、Spawn/Goal、KillZone有無を検査する。
- `StageLoader`：生成ステージではSpawnの直接参照を使い、失敗時は手作りPrefabへfallback。

## 現在の状況

最新状態の確認結果：N4はstage 0〜2別に1,001/1,001生成・監査合格、fallback／footprint重複／同seed不一致0、globalRandomIsolation PASS。異なるchunk列は330／400／402種類。N1は各stage 1,001件でunreachable=0・missingGeometry=0、N2は129 stage／904方向で停止0・未完了0、N3は129 stage／11,654列でblockedColumns=0。Prefabカタログは開始2／中間6／終了2の10部屋が検証済み。代表seed `1326233371`のGoal到達とガレージへの正常遷移もユーザー確認済み。床下のCollider不足はGroundInteriorへColliderを追加して修正し、ユーザーが再生成後Play Modeで地面内部の衝突と穴への落下を確認済み。Collider欠落検査を含む拡張監査もstage 0〜2別に各1,001/1,001合格。ユーザーは追加で20 seedの生成確認も完了と報告。Physics2Dの検査は離散サンプル近似であり、全操作軌道や敵AIによる危険度を保証しない。
