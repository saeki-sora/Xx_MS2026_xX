# 敵ウェーブのタブ（地図に置く B 案）作る手順の計画

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 要塞デザイナーの「敵ウェーブ」タブの WAVE n のページを、上から見た地図に敵の札を落とし、時間の帯の棒をつかんで直す、ほぼマウスだけの画面に作り直す。Play 中に直した行は次の周から効く。

**Architecture:** 計算は Unity に頼らない純粋なクラス（`WaveMapLayout`・`WaveSeatLoad`・`WaveGroupOps`、`EnemyWaveStats` の「一番混む」、`WaveSpawnClock` の写し直し）に置いてテストする。エディタ側は今のタブと同じ IMGUI で、ページの並べ役 `WaveMapPagePanel` が、シーンの写し `WaveMapContext`・共有の状態 `WaveMapState` を作り、見積もりの帯・敵の札・地図・時間の帯・選んだ群れのつまみ・右クリックのメニューの各部品に渡す。書き換えはすべて今の `WaveEntriesTarget.Modify`（Undo つき）を通す。保存するデータの形（`EnemySpawnEntry`）は変えない。

**Tech Stack:** Unity 6、C#、IMGUI（`EditorGUI`/`GUI`/`Handles`、`GenericMenu`）、NUnit（EditMode テスト）。

**Spec:** `Docs/superpowers/specs/2026-11-30-wave-map-tab-design.md`（作る前に必ず読む）。見本ページ: https://claude.ai/artifact/7oLX5UCEw9BgE1zXmjhW3M （B 案の見た目と操作の目安）。

## Global Constraints

- **最初に読む**: `CLAUDE.md`、`Docs/Reference/Tool_UI_Analysis.md` の `[CHECK]` と `[T2]`、`Docs/Tools/FortressDesigner_AI_Reference.md` の敵ウェーブの所（古い所はソースが正しい）。
- **ブランチは今のまま**（ユーザー決定 2026-11-30）。作業ツリーにはボスの作業の未コミットの変更がある。**それらのファイルは触らない・コミットに入れない**。`git add` は、そのタスクで作った・変えたファイルだけを名前で足す（`git add -A` / `git add .` は使わない）。触ってはいけない例: `EnemySpawnDirector.cs`、`FortressWaves.cs`、`EnemyTypeDefinition.cs`、`Boss/` の中。
- **データの形は変えない**。`EnemySpawnEntry`・`WaveDefinition`・`WavePlan` にフィールドを足さない。
- **変わるのは計画（`WavePlan`）がある時の WAVE n のページだけ**。「全体」「湧き位置」のページと、計画の無いステージの画面（`EnemyWavesTabView.DrawNoPlan`、`WaveTimelinePanel`）は今のまま残す。
- **画面の言葉は日本語**。どのボタン・つまみにも Tooltip（日本語）。クラス名・フィールド名を画面に出さない。湧き位置は「→ 右」のような向きの名前で出し、下の帯と表では `Spawn_2` も添える。
- **最初に見える物は少なく**（T2）: いつも見えるのは 見積もりの帯・敵の札・地図・時間の帯・選んだ群れのつまみ・下の説明の帯 だけ。「このウェーブのきまり」「行の表（数字で直す）」は閉じた Foldout（開け閉めは `SessionState` に覚える）。
- **書き換えは必ず `WaveEntriesTarget.Modify(undoName, change)` の中で**（Ctrl+Z で戻せる）。Undo の名前は日本語（例: 「群れを足す」「群れを動かす」）。ドラッグ1回＝Undo 1回（押した時に1回だけ記録し、動かしている間は記録しない）。
- **座標**: 遊ぶ面はワールドの XY（`transform.position.x/.y`）。地図は上から見た図で、ワールドの +Y が画面の上。角度は +X を 0°、反時計回り。「時計回り」は角度が減る向き。
- **既定の値（spec より）**: 札を落とした群れ＝数 20・`EnemySpawnTiming.Duration`・4秒。`maxHealth >= 100` の種類は数 1・0秒。時刻・長さのドラッグは 0.5 秒ごと。ホイールは ±1、Shift で ±5。席を2つで分ける角度の差 10°。かたよりの警告 1.5 倍。「一番混む」の幅 2 秒。1か所の札は3つまで＋「+N」。帯の段は3段まで。
- **ツールの資料（`Docs/Tools/`）は更新しない**（CLAUDE.md の決まり）。
- **1 タスク = 1 コミット**。メッセージは日本語で「敵ウェーブ: 〜」。最後の行に `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`。Unity が作った `.meta` も同じコミットに入れる（Unity を開けずに `.meta` が無いときは、最後の報告に書く）。
- **名前空間・置き場所**: ランタイム `MS2026.Fortress`（`Assets/_Game/Fortress/Runtime/Spawning/`）、エディタ `MS2026.Fortress.EditorTools`（`Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/` を新しく作る）、テスト `MS2026.Fortress.Tests.EditMode`（`Assets/_Game/Fortress/Tests/EditMode/`）。新しい asmdef は作らない。
- **確かめ方**:
  - UnityMCP がつながっていれば、それでコンパイル（`read_console`）と Test Runner（EditMode、クラス名で絞る）を回す。
  - つながっていなければ、リポジトリ直下の `MS2026.Fortress.Runtime.csproj` / `MS2026.Fortress.Editor.csproj` / `MS2026.Fortress.Tests.EditMode.csproj` を scratchpad に写し、新しいファイルを `<Compile Include>` に足して `dotnet msbuild <写し> -nologo -v:q` → 「エラー 0」。テストはコンパイルまで確かめ、実行と画面の確認はユーザーに頼む。できなかった事はそのまま報告する。

## Review Focus

- **シーンに無い湧き位置の行**（ID の打ち間違い・湧き位置を消した）: 地図には出せないが、時間の帯には灰色の棒で出て選べ、つまみで正しい湧き位置へ移せる。見積もりの帯に「シーンに無い湧き位置の行 N本」と出る。例外は出ない → Task 9 の確認項目と、Task 3 のテスト `SeatLoad_UnknownSpawnId_IsIgnored`。
- **湧き位置が0個・砲台が0個・湧き位置がコアと同じ場所**: 地図は空の案内（「湧き位置がありません。『湧き位置』ページで作ってください」）を出し、席の負担は「席が見つかりません」。0 で割らない → Task 2 のテスト `FitScale_NoPoints_ReturnsFallback`・`DirectionName_ZeroVector_IsCenter`、Task 3 のテスト `SeatLoad_NoSeats_ReturnsEmpty`。
- **「間隔で決める」行の右端をドラッグ**: 長さを変えると「かける秒数で決める」に切り替わり、今の見た目の長さから始まる（いきなり跳ばない）→ Task 4 のテスト `SetDuration_FromIntervalTiming_SwitchesToDuration`。
- **同じ向きに湧き位置が2つ（内側と外側）**: 「向かいにも」「十字」は角度が一番近い物を選び、同じ角度なら狙いの距離に近い物。同じ時刻・同じ場所・同じ種類の行がもうあれば写さずに数えて知らせる → Task 4 のテスト `Opposite_TwoPointsSameAngle_PicksClosestDistance`・`Cross_SkipsExistingDuplicate`。
- **Play 中に行を全部消す・足す**: 時計は止まらずに待ち、行を足すと次の周から出る → Task 1 のテスト `EmptiedDuringPlay_WaitsAndResumesWhenRowsReturn`。

---

### Task 1: Play 中に直した行を次の周から効かせる（`WaveSpawnClock`）

**Files:**
- Modify: `Assets/_Game/Fortress/Runtime/Spawning/WaveSpawnClock.cs`
- Test: `Assets/_Game/Fortress/Tests/EditMode/WaveSpawnClockTests.cs`

**Interfaces:**
- Produces: 振る舞いだけ（公開の形は変えない）。`Begin(entries, loop, loopGap, startTime)` に渡した並びを覚えておき、くり返しで次の周に入る時に写し直す（`count > 0` の行だけ・`Clone()`）。写し直した後の周の長さ（`CycleLength`）も計算し直す。`startTime` で飛ばすのは最初の周だけ（今と同じ）。
- 写し直した結果、行が0本でも `IsRunning` は true のまま（周の長さは `MinLoopPeriod` で回り、行が戻れば次の周から出る）。`Begin` に最初から0本を渡したときは今と同じく `IsRunning == false`。

- [ ] **Step 1: 失敗するテストを書く**（既存のテストクラスに足す。`ByDuration` は既存のヘルパー）

```csharp
[Test]
public void EditedDuringPlay_TakesEffectFromTheNextCycle()
{
    var rows = new List<EnemySpawnEntry> { ByDuration(0f, 2, 1f) };
    var clock = new WaveSpawnClock();
    clock.Begin(rows, true, 1f);
    var output = new List<EnemySpawnEntry>();
    clock.Advance(0.5f, output);
    rows.Add(ByDuration(0f, 3, 0f));                       // 周の途中で足す
    clock.Advance(1.0f, output);                            // 1周目の終わり（1.5秒）まで
    Assert.AreEqual(2, output.Count, "今の周は書き換わらない");
    output.Clear();
    clock.Advance(0.6f, output);                            // 2.1秒 = 2周目の 0.1秒
    Assert.AreEqual(1 + 3, output.Count, "次の周から足した行も出る");
}

[Test]
public void EmptiedDuringPlay_WaitsAndResumesWhenRowsReturn()
{
    var rows = new List<EnemySpawnEntry> { ByDuration(0f, 1, 0f) };
    var clock = new WaveSpawnClock();
    clock.Begin(rows, true, 0.5f);
    var output = new List<EnemySpawnEntry>();
    clock.Advance(0.1f, output);
    rows.Clear();
    clock.Advance(2f, output);
    Assert.IsTrue(clock.IsRunning, "行が無くなっても止まらずに待つ");
    rows.Add(ByDuration(0f, 4, 0f));
    output.Clear();
    clock.Advance(0.5f, output);                            // 周の長さ 0.5秒 → 次の周に入る
    Assert.AreEqual(4, output.Count, "行が戻れば次の周から出る");
}
```

- [ ] **Step 2: 失敗を確かめる**（Global Constraints の確かめ方）→ Expected: 2本とも FAIL（1本目は 1、2本目は 0 になる）。
- [ ] **Step 3: 実装する** — `private IReadOnlyList<EnemySpawnEntry> _source;` を持ち、`Begin` の写す処理を `private void CopyFromSource()` に切り出す。`Advance` の「次の周へ」の所で `_spawned` を 0 に戻す代わりに `CopyFromSource()`（`_entries`・`_spawned`・`_cycleLength` を作り直す）。クラスの summary の「Play 中に表を変えても、今の周は書き換わらない。次に始めたときから反映」を「次の周から反映」に直す。
- [ ] **Step 4: 既存のテストも含めて通るのを確かめる**（`WaveSpawnClockTests` 全部）→ Expected: PASS。
- [ ] **Step 5: コミット** — `git add Assets/_Game/Fortress/Runtime/Spawning/WaveSpawnClock.cs Assets/_Game/Fortress/Tests/EditMode/WaveSpawnClockTests.cs` → 「敵ウェーブ: Play 中に直した行を次の周から出す」

---

### Task 2: 地図の座標と向きの名前（`WaveMapLayout`）＋「一番混む2秒」

**Files:**
- Create: `Assets/_Game/Fortress/Runtime/Spawning/WaveMapLayout.cs`
- Modify: `Assets/_Game/Fortress/Runtime/Spawning/EnemyWaveStats.cs`（`PeakSpawns` を足す）
- Test: `Assets/_Game/Fortress/Tests/EditMode/WaveMapLayoutTests.cs`、`Assets/_Game/Fortress/Tests/EditMode/EnemyWaveStatsTests.cs`（足す）

**Interfaces:**
- Produces（`MS2026.Fortress`）:
  - `public readonly struct WaveSeat { public readonly int PlayerIndex; public readonly Vector2 Position; public readonly string Name; public WaveSeat(int playerIndex, Vector2 position, string name) }`
  - `public static class WaveMapLayout`
    - `public static float AngleDeg(Vector2 fromCore)` → 0〜360（+X が 0、反時計回り）。
    - `public static string DirectionName(Vector2 fromCore)` → 8方向「右」「右上」「上」「左上」「左」「左下」「下」「右下」（45° ずつ、境目は ±22.5°）。長さ 0.001 未満なら「中央」。
    - `public static string DirectionArrow(Vector2 fromCore)` → 同じ区切りで「→ ↗ ↑ ↖ ← ↙ ↓ ↘」、中央は「・」。
    - `public static float FitScale(Vector2 core, IEnumerable<Vector2> points, float radiusPixels, float margin = 1.12f)` → 一番遠い点 × margin が radiusPixels に収まる倍率。点が無い・全部コアと同じなら `radiusPixels / 10f`。
    - `public static Vector2 ToMap(Vector2 world, Vector2 core, float scale, Vector2 mapCenter)` → `(mapCenter.x + (world.x-core.x)*scale, mapCenter.y - (world.y-core.y)*scale)`（画面は下向きが +y）。
    - `public static Vector2 ToWorld(Vector2 map, Vector2 core, float scale, Vector2 mapCenter)`（`ToMap` の逆）。
    - `public static List<WaveSeat> Seats(Vector2 core, IReadOnlyList<(int playerIndex, Vector2 position)> turrets)` → 名前は、4席で全部が上下左右（±20°以内）なら「上の席」「右の席」…、それ以外は「P{playerIndex+1}の席」。並びは playerIndex 順。
  - `EnemyWaveStats.PeakSpawns(IReadOnlyList<EnemySpawnEntry> entries, float windowSeconds = 2f)` → 1周の中で、windowSeconds の幅に出る数の最大（1体ずつの時刻は `Interval`/`StartTime` から）。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Test] public void DirectionName_EightWays()
{
    Assert.AreEqual("上", WaveMapLayout.DirectionName(new Vector2(0, 30)));
    Assert.AreEqual("右上", WaveMapLayout.DirectionName(new Vector2(21, 21)));
    Assert.AreEqual("左", WaveMapLayout.DirectionName(new Vector2(-30, 0.1f)));
    Assert.AreEqual("↘", WaveMapLayout.DirectionArrow(new Vector2(21, -21)));
}
[Test] public void DirectionName_ZeroVector_IsCenter() => Assert.AreEqual("中央", WaveMapLayout.DirectionName(Vector2.zero));
[Test] public void FitScale_FarthestPointFits()
    => Assert.AreEqual(100f / (30f * 1.12f), WaveMapLayout.FitScale(Vector2.zero, new[] { new Vector2(0, 30), new Vector2(10, 0) }, 100f), 1e-4f);
[Test] public void FitScale_NoPoints_ReturnsFallback()
    => Assert.AreEqual(10f, WaveMapLayout.FitScale(Vector2.zero, new Vector2[0], 100f), 1e-4f);
[Test] public void ToMap_FlipsY_AndRoundTrips()
{
    var m = WaveMapLayout.ToMap(new Vector2(1, 2), Vector2.zero, 10f, new Vector2(100, 100));
    Assert.AreEqual(new Vector2(110, 80), m);
    Assert.AreEqual(new Vector2(1, 2), WaveMapLayout.ToWorld(m, Vector2.zero, 10f, new Vector2(100, 100)));
}
[Test] public void Seats_FourAxisTurrets_GetSideNames()
{
    var seats = WaveMapLayout.Seats(Vector2.zero, new List<(int, Vector2)> { (1, new Vector2(6, 0)), (0, new Vector2(0, 6)), (2, new Vector2(0, -6)), (3, new Vector2(-6, 0)) });
    CollectionAssert.AreEqual(new[] { "上の席", "右の席", "下の席", "左の席" }, seats.Select(s => s.Name).ToArray());
}
[Test] public void Seats_ThreeTurrets_UsePlayerNames()
    => Assert.AreEqual("P2の席", WaveMapLayout.Seats(Vector2.zero, new List<(int, Vector2)> { (0, new Vector2(0, 6)), (1, new Vector2(5, -3)), (2, new Vector2(-5, -3)) })[1].Name);
// EnemyWaveStatsTests に:
[Test] public void PeakSpawns_CountsTheBusiestWindow()
{
    // 0〜6秒に35体ずつ2行（同時）＋ 9秒に爆弾4体（2秒）: 一番混む2秒は 2行×(2秒ぶん) ≒ 2×12 = 24
    var rows = new List<EnemySpawnEntry> { D(0, 35, 6), D(0, 35, 6), D(9, 4, 2) };
    Assert.AreEqual(24, EnemyWaveStats.PeakSpawns(rows, 2f));
}
```
（`D(t, n, s)` は `timing = Duration` の行を作るテスト内ヘルパー。35体を6秒＝間隔 6/34 秒。2秒の窓に入るのは 1 行あたり floor(2/(6/34))+1 = 12 体。）

- [ ] **Step 2: 失敗を確かめる** → Expected: `WaveMapLayout` / `PeakSpawns` が無いというコンパイルエラー。
- [ ] **Step 3: 実装する**（上の Interfaces のとおり。`PeakSpawns` は全部の時刻を並べて二つの指で数える）。
- [ ] **Step 4: 通るのを確かめる** → Expected: PASS。
- [ ] **Step 5: コミット** — 3〜4 ファイルを名前で足す → 「敵ウェーブ: 地図の座標・向きの名前・一番混む2秒の計算を足す」

---

### Task 3: 席の負担（`WaveSeatLoad`）

**Files:**
- Create: `Assets/_Game/Fortress/Runtime/Spawning/WaveSeatLoad.cs`
- Test: `Assets/_Game/Fortress/Tests/EditMode/WaveSeatLoadTests.cs`

**Interfaces:**
- Consumes: `WaveSeat`、`WaveMapLayout.AngleDeg`（Task 2）。
- Produces:
  - `public static float[] WaveSeatLoad.Compute(IReadOnlyList<EnemySpawnEntry> entries, IReadOnlyDictionary<string, Vector2> spawnPositions, IReadOnlyList<WaveSeat> seats, Vector2 core, float splitDegrees = 10f)` → 席ごとの1周の数（`seats` と同じ並び）。湧き位置ごとに、コアから見た角度で一番近い席へ。2番目に近い席との「角度の近さ」の差が `splitDegrees` 未満なら半分ずつ。シーンに無い ID の行は数えない。席が0なら長さ0の配列。
  - `public readonly struct SeatLoadSummary { public readonly bool Warn; public readonly string Text; }`
  - `public static SeatLoadSummary WaveSeatLoad.Summarize(float[] loads, IReadOnlyList<WaveSeat> seats, float warnRatio = 1.5f)` → 文言は spec のとおり: 席0「席が見つかりません」(Warn=false)／合計0「まだ敵がいません」／0の席あり「{名前}に敵が来ません」(Warn)／最大÷最小 > warnRatio「{名前}が {比:0.0}倍 忙しい」(Warn)／それ以外「どの席もほぼ同じ忙しさ」。

- [ ] **Step 1: 失敗するテストを書く**（席は Task 2 の上下左右4席、湧き位置はステージ1と同じ8か所 半径30）

```csharp
[Test] public void SeatLoad_AxisPoint_GoesToOneSeat()      // Spawn_0（上）×30 → 上の席 30、ほか 0
[Test] public void SeatLoad_DiagonalPoint_SplitsInHalf()   // Spawn_1（右上）×10 → 上 5・右 5
[Test] public void SeatLoad_UnknownSpawnId_IsIgnored()     // "Spawn_99" ×50 → 合計 0
[Test] public void SeatLoad_NoSeats_ReturnsEmpty()         // seats 空 → Length 0、Summarize は「席が見つかりません」
[Test] public void Summarize_FlagsTheBusySeat()            // loads {60,30,30,30} → Warn、"上の席が 2.0倍 忙しい"
[Test] public void Summarize_EvenSeats_IsCalm()            // {37,37,37,37} → !Warn、"どの席もほぼ同じ忙しさ"
[Test] public void Summarize_EmptySeat_Warns()             // {10,10,0,10} → "下の席に敵が来ません"
```
（各テストの中身は、コメントの入力と期待値をそのまま `Assert.AreEqual` で書く。数は `1e-4f` の誤差で比べる。）

- [ ] **Step 2: 失敗を確かめる** → Expected: コンパイルエラー（型が無い）。
- [ ] **Step 3: 実装する**（Interfaces のとおり）。
- [ ] **Step 4: 通るのを確かめる** → Expected: PASS。
- [ ] **Step 5: コミット** → 「敵ウェーブ: 席ごとの負担の計算を足す」

---

### Task 4: 群れの写し・長さの変更（`WaveGroupOps`）

**Files:**
- Create: `Assets/_Game/Fortress/Runtime/Spawning/WaveGroupOps.cs`
- Test: `Assets/_Game/Fortress/Tests/EditMode/WaveGroupOpsTests.cs`

**Interfaces:**
- Consumes: `WaveMapLayout.AngleDeg`、`EnemyWaveStats.Duration`。
- Produces（すべて、渡した `entries` は書き換えず、足す行の一覧と飛ばした数を返す。呼ぶ側が `Modify` の中で足す）:
  - `public readonly struct GroupOpResult { public readonly List<EnemySpawnEntry> Added; public readonly int Skipped; }`
  - `public static string WaveGroupOps.NearestByAngle(IReadOnlyDictionary<string, Vector2> spawns, Vector2 core, float targetAngleDeg, float targetDistance, string excludeId = null)` → 角度の差が一番小さい ID。差が 1° 以内で並んだら、コアからの距離が targetDistance に近い方。無ければ null。
  - `public static GroupOpResult WaveGroupOps.Opposite(EnemySpawnEntry source, IReadOnlyList<EnemySpawnEntry> entries, IReadOnlyDictionary<string, Vector2> spawns, Vector2 core)` → +180°。
  - `public static GroupOpResult WaveGroupOps.Cross(...)`（同じ引数）→ +90°・+180°・+270° の3か所。
  - `public static GroupOpResult WaveGroupOps.AllPoints(...)` → 元以外の全部の湧き位置。
  - `public static GroupOpResult WaveGroupOps.Spin(...)` → 元から時計回り（角度が減る順）に全部の湧き位置。i 番目（元を 0）の `triggerTime = source.triggerTime + i * Duration(source) / 湧き位置の数`（元は足さない）。
  - `public static bool WaveGroupOps.IsDuplicate(IReadOnlyList<EnemySpawnEntry> entries, EnemySpawnEntry candidate)` → 時刻の差 0.01 秒以内・同じ ID・同じ種類。
  - `public static void WaveGroupOps.SetDuration(EnemySpawnEntry entry, float seconds)` → `timing = Duration`、`durationSeconds = max(0, seconds)`。
  - `public static void WaveGroupOps.SetStart(EnemySpawnEntry entry, float seconds)` → `triggerTime = max(0, seconds)`。
  - 写しは `source.Clone()` に `spawnPointId`（と Spin では `triggerTime`）だけ変えた物。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Test] public void Opposite_PicksThePointAcross()               // Spawn_1（右上）→ 足すのは Spawn_5（左下）1本
[Test] public void Cross_AddsThreeRotatedCopies()               // Spawn_0 → Spawn_2, Spawn_4, Spawn_6（順不同）
[Test] public void Cross_SkipsExistingDuplicate()               // 同じ時刻・種類の Spawn_4 が既にある → Added 2本、Skipped 1
[Test] public void AllPoints_AddsEveryOtherPoint()              // 8か所 → Added 7本
[Test] public void Spin_StaggersClockwise()                     // Spawn_0、6秒 → 次は Spawn_1 が 0.75秒、Spawn_2 が 1.5秒 …（時計回り＝上→右上→右）
[Test] public void Opposite_TwoPointsSameAngle_PicksClosestDistance() // 下に Spawn_4(0,-30) と Inner(0,-12)、元 Spawn_0(0,30) → Spawn_4
[Test] public void SetDuration_FromIntervalTiming_SwitchesToDuration() // Interval 0.5・数 5 → SetDuration(e, 3) で timing Duration・3秒・EndTime = 開始+3
[Test] public void SetStart_ClampsToZero()                      // SetStart(e, -2) → 0
```
（湧き位置はステージ1と同じ8か所 半径30。時刻の比較は 1e-4f。）

- [ ] **Step 2: 失敗を確かめる** → Expected: コンパイルエラー。
- [ ] **Step 3: 実装する**（Interfaces のとおり）。
- [ ] **Step 4: 通るのを確かめる** → Expected: PASS。
- [ ] **Step 5: コミット** → 「敵ウェーブ: 群れを向かい・十字・全部・一周に写す計算を足す」

---

### Task 5: シーンの写し・共有の状態・見積もりの帯

**Files:**
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveMapContext.cs`
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveMapState.cs`
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveMetricsStrip.cs`

**Interfaces:**
- Consumes: Task 2〜3 の全部、`WavePlanChecks`（`CycleEnemies`・`CycleSeconds`・`EnemiesPerSecond`・`SecondsUntilTargetSpawned`・`Check` の結果 `WavePlanIssue`）。
- Produces:
  - `public sealed class WaveMapContext` — `Vector2 Core`、`IReadOnlyDictionary<string, Vector2> Spawns`、`IReadOnlyList<WaveSeat> Seats`、`IReadOnlyList<EnemyTypeDefinition> AllTypes`（`AssetDatabase.FindAssets("t:EnemyTypeDefinition")`、表示名順。これはドメインリロードまで覚えておく）、`string Label(string spawnId)`（「→ 右」、無ければ「（シーンに無い）」）、`static WaveMapContext FromScene(EnemySpawnDirector director)`（コア＝`CoreCrystalController`、無ければ湧き位置の平均。湧き位置＝シーンの `EnemySpawnPoint` の `ResolvedId`→XY。砲台＝`LaserTurret` の `playerIndex`→XY）。
  - `public sealed class WaveMapState` — `int SelectedIndex = -1`、`float ViewTime`、`bool Previewing`、`string Hover`（下の帯の文。毎回の描画のはじめに null に戻す）、`WaveMapDragKind DragKind`／`EnemyTypeDefinition DragType`／`int DragIndex`／`Vector2 DragMouse`（Task 6 で使う）、`void ClampSelection(int count)`（範囲外なら −1）。
  - `public enum WaveMapDragKind { None, NewFromPalette, MoveGroupOnMap }`
  - `public sealed class WaveMetricsStrip` — `void Draw(WaveEntriesTarget target, WaveDefinition wave, WaveMapContext ctx, List<WavePlanIssue> waveIssues, WaveMapState state)`。1行で: 目標撃破数（`EditorGUI` の数値欄＋左右ドラッグで ±1、ホイール ±10。`Modify("目標撃破数を変える")`）／1周 N体・X秒／忙しさ 約R体/秒／目標が出そろうまで 約S秒（出ないなら注意の色で「目標の数が出ません」）／一番混む2秒 P体／席ごとの小さな棒4本＋`Summarize` の文（Warn なら注意の色）／問題があれば「⚠ N件」（押すと下に `HelpBox` で中身）／シーンに無い湧き位置の行があれば「シーンに無い湧き位置の行 N本」。

- [ ] **Step 1: 3つのファイルを作る**（Interfaces のとおり。目標の欄は `serialized` の `targetKills` でなく `Modify` で直接書き換え、`WaveEntriesTarget.Owner` を Undo の相手にする）。
- [ ] **Step 2: コンパイルを確かめる** → Expected: エラー 0（まだ画面には出ない）。
- [ ] **Step 3: コミット** → 「敵ウェーブ: 地図ページのシーンの写し・状態・見積もりの帯」

---

### Task 6: 敵の札と地図（落とす・選ぶ・移す・消す・数・試し再生の点）

**Files:**
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveEnemyPalette.cs`
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveMapView.cs`
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveMapDrag.cs`

**Interfaces:**
- Consumes: Task 2・4・5。
- Produces:
  - `public sealed class WaveEnemyPalette` — `void Draw(Rect area, WaveDefinition wave, WaveMapContext ctx, WaveMapState state)`。このウェーブで使っている種類を先に、残りを下に薄く。札＝色の丸（`placeholderColor`）＋表示名。押して動かし始めたら `state.DragKind = NewFromPalette`、`DragType` を入れる。
  - `public static class WaveMapDrag` — `static void DrawGhost(WaveMapState state)`（ドラッグ中、マウスの位置に札の小さな絵。ウィンドウの一番最後に描く）、`static EnemySpawnEntry NewEntry(EnemyTypeDefinition type, string spawnId, float time)`（既定値は Global Constraints のとおり。`maxHealth >= 100` で 1体・0秒）。
  - `public sealed class WaveMapView` — `void Draw(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state, Action<int, Vector2> onContextMenu)`。
    - 描く物: 床（暗い色）・席ごとの扇形（`WaveSeatLoad.Compute` の比で濃さ）・湧き位置の丸（`Label` の矢印）・砲台の四角と席の名前・コアの円。湧き位置が0なら案内の文だけ。
    - 群れの札: その湧き位置の丸からコア側へ並べる。`ViewTime` が 開始−0.25〜終わり＋0.25 の外なら薄く。4つ以上なら3つ＋「+N」。
    - マウス: 札を押す＝選ぶ（`SelectedIndex`、`ViewTime = 開始`）。札を6px以上動かす＝`MoveGroupOnMap`。離した所が湧き位置の丸（半径 18px 以内）なら `Modify("群れを移す")` で ID を変える／地図の外なら `Modify("群れを消す")` で消す／それ以外は何もしない。パレットから運んできた札を丸の上で離したら `Modify("群れを足す")` で `NewEntry(type, id, snap(ViewTime))`、新しい行を選ぶ。運んでいる間、下の丸を明るくする。札の上でホイール＝数 ±1（Shift ±5、最小 1、`Modify("数を変える")`）。札の上で右クリック＝`onContextMenu(index, mouse)`。札の上にマウス＝`state.Hover` に「5.0〜11.0秒｜→ 右（Spawn_2）｜バイキン ×35（6秒かけて）」。
    - 試し再生の点（`state.Previewing` または Play 中でない時も `ViewTime` の様子）: 各行の1体ずつの時刻が `ViewTime` 以下なら、湧き位置からコアへ `moveSpeed × 経過秒` 進んだ所に点（コアの半径 1.5 m 以内に着いたら消す）。点は最大 800 個。
    - ドラッグ中は `MouseDrag` で `GUI.changed`／`Event.Use()` し、窓の `Repaint` を呼ぶ（`EditorWindow.focusedWindow?.Repaint()` か、ページから渡す `Action repaint`）。

- [ ] **Step 1: 3つのファイルを作る**（Interfaces のとおり）。
- [ ] **Step 2: コンパイルを確かめる** → Expected: エラー 0。
- [ ] **Step 3: コミット** → 「敵ウェーブ: 敵の札と地図（落とす・移す・消す・数）」

---

### Task 7: 時間の帯（棒を動かす・右端で長さ・赤い線・ホイール）

**Files:**
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveTimeStrip.cs`

**Interfaces:**
- Consumes: Task 4（`SetStart`・`SetDuration`）・Task 5（`WaveMapState`）。
- Produces: `public sealed class WaveTimeStrip` — `void Draw(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state, float? playhead, Action<int, Vector2> onContextMenu)`。
  - 横の範囲: 0〜max(16, 最後の湧き＋3) 秒。目盛りは `EnemyWaveStats.TickStep`。
  - 棒: 開始〜終わり（最小 14px）。色＝種類、シーンに無い ID は灰色。中に向きの矢印と数。重なりは段に分ける（最大3段、あふれた分は3段目に重ねる）。選んでいる棒は白い枠。
  - 棒の本体をドラッグ＝開始の時刻（0.5秒ごと、`SetStart`）。右端 8px をドラッグ＝長さ（0.5秒ごと、`SetDuration`）。どちらも押した時に `Modify` で Undo を1回記録し、動かしている間は `Undo.RecordObject` しない（`EditorUtility.SetDirty` だけ）。マウスのカーソルは `EditorGUIUtility.AddCursorRect`（本体 Pan、右端 ResizeHorizontal）。
  - 棒の上でホイール＝数（Task 6 と同じ）。右クリック＝`onContextMenu`。押す＝選ぶ＋`ViewTime = 開始`。
  - 空いた所をドラッグ＝`ViewTime` を動かす（Play 中で `playhead` があるときは赤い線は `playhead` に付いていき、ドラッグは効かない）。
  - 赤い縦線＝`playhead ?? ViewTime`。

- [ ] **Step 1: ファイルを作る**（Interfaces のとおり）。
- [ ] **Step 2: コンパイルを確かめる** → Expected: エラー 0。
- [ ] **Step 3: コミット** → 「敵ウェーブ: 時間の帯（棒を動かす・右端で長さ）」

---

### Task 8: 選んだ群れのつまみと右クリックのメニュー

**Files:**
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveGroupInspector.cs`
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveGroupMenu.cs`

**Interfaces:**
- Consumes: Task 2・4・5。
- Produces:
  - `public sealed class WaveGroupInspector` — `void Draw(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state)`。選んでいなければ案内の文だけ。選んでいれば上から: 「→ 右（Spawn_2）から」／小さな方位盤（シーンの湧き位置の向きに点を置いた円。押すと移す。`Modify("群れを移す")`）／敵の種類（札の並び、押すと変える）／数（1〜200）・かける秒数（0〜30、0.5刻み）・出始める時刻（0〜60、0.5刻み）のスライダー（`EditorGUI.Slider`。変えたら `Modify`。かける秒数を変えると `SetDuration`）／「＝0.17秒おき（1秒に5.8体）」（今の `WaveEntryListPanel.IntervalNote` と同じ文。必要なら `internal static` にして使う）／ボタン「向かいにも」「十字に」「消す」。
  - `public static class WaveGroupMenu` — `static void Show(int index, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state, Action<string> notify)`。`GenericMenu` の項目と動き:
    - 「複製（すぐ後ろに）」: `Clone()`、開始＝元の終わり＋1秒。
    - 「向かいにも」／「挟み撃ちにする」（中身は同じ `Opposite`）／「十字にそろえる」（`Cross`）／「全部の湧き位置にそろえる」（`AllPoints`）／「ぐるっと一周にする」（`Spin`）: `Added` を `Modify` で足す。`Skipped > 0` なら `notify("同じ群れがすでにある所 N か所は飛ばしました")`、相手が見つからなければ `notify("向かいの湧き位置が見つかりません")`。
    - 「敵の種類を変える/〇〇」: `ctx.AllTypes` の表示名。
    - 「消す」。
    - 足した後は `state.SelectedIndex` を元の行のまま。消した後は −1。
  - `notify` の文は `state.Hover` より優先して下の帯に 2 秒出す（`WaveMapState` に `string Notice` と `double NoticeUntil` を足してよい）。

- [ ] **Step 1: 2つのファイルを作る**（Interfaces のとおり）。
- [ ] **Step 2: コンパイルを確かめる** → Expected: エラー 0。
- [ ] **Step 3: コミット** → 「敵ウェーブ: 選んだ群れのつまみと右クリックのメニュー」

---

### Task 9: ページの組み立てとタブへのつなぎ替え

**Files:**
- Create: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/Map/WaveMapPagePanel.cs`
- Modify: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/EnemyWavesTabView.cs`（`_wavePanel` を `WaveMapPagePanel` に替える）
- Modify: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/WaveDefinitionPanel.cs`（「きまり」「このウェーブの後」「前のウェーブの行を写す」を `internal static` にして使い回す。クラス自体は消さない）
- Modify（必要なら）: `Assets/_Game/Fortress/Editor/FortressDesignerWindow/Waves/WaveEntryListPanel.cs`（`IntervalNote` を `internal static` に）

**Interfaces:**
- Consumes: Task 5〜8 の全部、`WaveRouteSceneOverlay.Target/Enabled`、`WaveEntryListPanel`、`WaveEntryToolbar`。
- Produces: `public sealed class WaveMapPagePanel` — `float? SelectedTime { get; }`（今の `WaveDefinitionPanel.SelectedTime` と同じ役。`EnemyWavesTabView` の再生ボタンが使う）、`void Draw(WavePlan plan, SerializedObject serialized, int index, EnemySpawnDirector director, HashSet<string> knownIds, List<WavePlanIssue> issues, Action repaint)`。
  - 並び（spec の「画面」）: 題名（「WAVE 3（最終ウェーブ：目標を倒したらクリア）」）→ 見積もりの帯 → 本体の3列（左 150px 札／中 地図＋その下に高さ 64px の帯／右 240px つまみ。地図は正方形で、中の列の幅と「窓の高さ − 260px」の小さい方）→ ▶ 試しに流す（つまみの列の一番上）→ Foldout「このウェーブのきまり」（今の きまり・Scene のルート表示のスイッチ・前のウェーブから写す・このウェーブの後）→ Foldout「行の表（数字で直す）」（今の `WaveEntryListPanel` ＋ `WaveEntryToolbar`）→ 下の説明の帯（`state.Notice` > `state.Hover` > 早見の文「札を丸へ・群れを押すと右で直す・右クリックで便利・Ctrl+Z で戻す」）→ 最後に `WaveMapDrag.DrawGhost`。
  - ボスのウェーブ（`wave.IsBossWave`）: 地図・帯・札・見積もりの帯を出さず、「ボス戦（{boss.name}）: 湧きの行と目標撃破数は使いません」と `boss` の欄、Foldout「このウェーブのきまり」だけ。
  - 選んでいる行は1つを共有: 描く前に `entryList.SelectedIndex = state.SelectedIndex`、表を描いた後に `state.SelectedIndex = entryList.SelectedIndex`。Undo で行が減ったら `ClampSelection`。
  - ▶ 試しに流す: 押すと `state.Previewing = true` で `EditorApplication.update` に「`ViewTime += 経過秒`、1周（最後の湧き＋くり返すまでの秒数）を越えたら 0 へ、`repaint()`」をつなぐ。もう一度押す・ページを離れる・Play に入ると外す。
  - Play 中: このウェーブを再生中（`FortressWaves.IsActive && Phase == Combat && WaveIndex == index`）なら `playhead = director.ElapsedTime`。地図の上に「Play 中: 直すと次の周から出ます。湧き位置を動かした変更は Play を止めると戻ります」。
  - 右クリックは地図・帯どちらからも `WaveGroupMenu.Show(...)`。
  - Scene のルート表示（`WaveRouteSceneOverlay.Target(plan, index, director)`）は今と同じく毎回呼ぶ。

- [ ] **Step 1: `WaveMapPagePanel` を作り、`WaveDefinitionPanel` の使い回す部分を `internal static` にする**。
- [ ] **Step 2: `EnemyWavesTabView` を `WaveMapPagePanel` につなぎ替える**（`_wavePanel.Draw(...)` → `_mapPage.Draw(..., repaint: MarkDirtyRepaint)`、`SelectedTime` を再生ボタンへ）。
- [ ] **Step 3: コンパイルを確かめる** → Expected: エラー 0。
- [ ] **Step 4: Unity で確かめる**（Unity が使えなければ、この一覧をユーザーに渡す）:
  - ステージ1を開き、要塞デザイナー → 敵ウェーブ → WAVE 2。見積もりの帯が 1周 148体・忙しさ 約11.4体/秒・目標まで 約21秒・席は全部 37。
  - バイキンの札を右の丸へ → 群れが増え、帯に棒が出て、席の数が変わる。Ctrl+Z で戻る。
  - 帯の棒を動かす・右端で伸ばす・ホイールで数。表を開くと同じ行が選ばれていて、値が合っている。
  - 右クリック →「十字にそろえる」→ 3本増える。もう一度 → 「飛ばしました」と出て増えない。
  - 群れの札を地図の外へ → 消える。
  - ▶ で点がコアへ流れる。もう一度押すと止まる。
  - WAVE 5（ボス戦）のページは地図が出ず、ボスの欄だけ。
  - ステージ2（`Stage2_Bath`）でも地図が本物の配置で出る。
  - Play して WAVE 1 の間に群れを足す → 次の周から出る。
  - わざと行の湧き位置を「Spawn_99」にする（表で）→ 帯に灰色の棒、見積もりの帯に「シーンに無い湧き位置の行 1本」、つまみで正しい所へ移せる。
- [ ] **Step 5: コミット** → 「敵ウェーブ: WAVE のページを地図に置く形にする」

---

## 後でやること（この計画には入れない）
- 全体ページを D 案（ウェーブ × 方向の表）に作り直す（ユーザー決定: 後で）。
