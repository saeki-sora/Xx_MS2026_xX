using System;
using System.Collections.Generic;
using MS2026.Fortress.Cameras;
using DDrive.Foundation.Identity;
using DDrive.Runtime.Audio;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>部位の種類。</summary>
    public enum BossPartKind
    {
        /// <summary>砲口: コアへ向けて弾を撃つ（弾はレーザーで消せる）。</summary>
        Cannon = 0,

        /// <summary>菌を出す口: 雑魚の菌をまとめて呼ぶ（いつもの群衆と同じくコアへ向かう）。</summary>
        Vent = 1,

        /// <summary>目玉: 顔の前の円をくるくる巡回し、コアへ弾を撃つ（2026-11-27 ユーザー決定: 部位＝目玉3つ）。場所は <see cref="BossArtSettings"/> の円で決まる。</summary>
        Eye = 2
    }

    /// <summary>ボスの部位1つ（<see cref="BossDefinition.parts"/>）。場所・大きさはボスの体の半径を 1 とした値。</summary>
    [Serializable]
    public sealed class BossPartDefinition
    {
        [Tooltip("名前（調整画面とテストの表示用）。")]
        public string label = "砲口";

        [Tooltip("種類。砲口と目玉は弾を撃ち、菌を出す口は雑魚を呼ぶ。目玉は顔の前を巡回する。")]
        public BossPartKind kind = BossPartKind.Cannon;

        [Tooltip("体の中心からの場所（体の半径を 1 とした値。−X がコア側＝左、+Y が画面の上）。目玉は使わない（巡回する円で決まる）。")]
        public Vector2 offset = new Vector2(-0.57f, 0.73f);

        [Tooltip("目玉だけ: 巡回する円の上の最初の角度（度。0 が右、90 が上）。3つなら 120 度ずつずらす。")]
        public float orbitStartDegrees;

        [Tooltip("当たり判定の半径（体の半径を 1 とした値）。")]
        [Min(0.02f)]
        public float radius = 0.2f;

        [Tooltip("硬さ（HP）。普段のレーザー1本を最大の太さで当て続けると 1秒に約 20 減る。")]
        [Min(1f)]
        public float maxHealth = 80f;

        [Tooltip("戦いが始まってから最初に攻撃するまでの秒数。")]
        [Min(0f)]
        public float firstDelaySeconds = 1.5f;

        [Tooltip("攻撃の間隔（秒）の最小。この範囲でばらつく。")]
        [Min(0.1f)]
        public float intervalMin = 2.2f;

        [Tooltip("攻撃の間隔（秒）の最大。")]
        [Min(0.1f)]
        public float intervalMax = 3.0f;

        [Header("砲口・目玉")]
        [Tooltip("撃った弾がコアに届くまでの秒数（距離に関係なくこの秒数で届く速さになる）。")]
        [Min(0.5f)]
        public float bulletTravelSeconds = 6f;

        [Tooltip("弾がコアに当たったときに減らすコアの体力（最大の体力に対する割合。0.02 なら 2%）。")]
        [Range(0f, 0.5f)]
        public float bulletDamage01 = 0.02f;

        [Tooltip("弾の硬さ。小さいほど、レーザーがかすっただけで消える。")]
        [Min(0.01f)]
        public float bulletHealth = 0.6f;

        [Tooltip("弾の半径（メートル）。")]
        [Min(0.05f)]
        public float bulletRadius = 0.45f;

        [Header("菌を出す口")]
        [Tooltip("1回に呼ぶ菌の数。")]
        [Min(1)]
        public int spawnCount = 5;

        [Tooltip("呼んだ菌がばらける半径（メートル）。")]
        [Min(0f)]
        public float spawnSpread = 0.8f;

        public float RandomInterval() => UnityEngine.Random.Range(Mathf.Min(intervalMin, intervalMax), Mathf.Max(intervalMin, intervalMax));
    }

    /// <summary>
    /// ボス1体の決まり（2026-11-15 ユーザー決定）。<see cref="WaveDefinition.boss"/> に入れると、そのウェーブがボスウェーブになる。
    /// ・前のウェーブの後、歯みがきタイムも席替えもせず「FINAL WAVE」→ その場で並び替え（コアが左へ滑り、4人が跳んで縦一列。席替えと同じ跳び方）
    /// ・全員同じ引きの画面。砲台は右向きの扇形を往復する
    /// ・「WARNING」→ ボスが右から入ってきて、少しずつ近づく。部位を壊すと少し押し戻せる
    /// ・弾はコアだけを狙う（レーザーで消せる）。菌を出す口は雑魚を呼ぶ
    /// ・HP は部位を壊したときだけ減る（本体は無敵・生え直さない）。部位を全部壊したら最後の「全員で握れ！」（失敗しない）
    /// ・コアに届いたらコアの体力が減り（既定で最大の 45%）、コアが残ればクリア
    /// ・ボス戦の間は試合の制限時間が止まる
    /// </summary>
    /// <summary>
    /// ボス戦の1台の砲台の扇（2026-12-02 ユーザー決定「扇は1台ずつ・端の丸はその端だけ動く」）。
    /// ボスの方（真右）から、上の端・下の端までの角度。マイナスなら真右を越えて反対側（上の端が真右より下など）。上と下を足すと扇の幅。
    /// </summary>
    [Serializable]
    public sealed class BossTurretFan
    {
        [Tooltip("真右から上の端までの角度（度）。")]
        [Range(-90f, 90f)]
        public float upDegrees = 30f;

        [Tooltip("真右から下の端までの角度（度）。")]
        [Range(-90f, 90f)]
        public float downDegrees = 30f;
    }

    [CreateAssetMenu(menuName = "Fortress/Boss", fileName = "New Boss")]
    public sealed class BossDefinition : ScriptableObject
    {
        [Header("名前・見た目")]
        [Tooltip("画面に出す名前。")]
        public string displayName = "むしば大王";

        [Tooltip("体の絵（空なら仮の絵をコードで作る）。絵の真ん中が体の中心。")]
        public Sprite bodySprite;

        [Tooltip("砲口の絵（空なら仮の絵）。右（+X）向きに描く。")]
        public Sprite cannonSprite;

        [Tooltip("菌を出す口の絵（空なら仮の絵）。")]
        public Sprite ventSprite;

        [Tooltip("壊れた部位の絵（空なら仮の絵）。")]
        public Sprite brokenPartSprite;

        [Tooltip("弾の絵（空なら仮の絵）。")]
        public Sprite bulletSprite;

        [Tooltip("体の半径（ボス戦の遊べる範囲の高さに対する割合）。0.17 なら高さの 17%。")]
        [Range(0.05f, 0.4f)]
        public float bodyRadius01 = 0.17f;

        [Tooltip("体の絵の大きさ（当たり判定の半径に対する倍率。トゲの分だけ大きく描く）。下の「デザイナーの絵」が入っていれば使わない。")]
        [Min(0.5f)]
        public float bodySpriteScale = 1.25f;

        [Tooltip("デザイナーの絵でボスを組み立てる決まり（体・足・まわりのエフェクト・目玉・舌。2026-11-27）。体の絵が空なら今までの仮の絵。")]
        public BossArtSettings art = BossArtSettings.CreateDefault();

        [Header("部位")]
        [Tooltip("部位の並び。HP は部位を壊したときだけ減る（全部壊したら最後の「全員で握れ！」）。")]
        public List<BossPartDefinition> parts = DefaultParts();

        [Tooltip("ON: 普段のレーザーが部位に与えるダメージの倍率。")]
        [Min(0f)]
        public float laserDamageMultiplier = 1f;

        [Tooltip("スキル（4色）が部位に与えるダメージの倍率（2026-11-15 ユーザー決定: 部位にも効く。強すぎたらここで弱める）。本体には効かない。")]
        [Min(0f)]
        public float skillDamageMultiplier = 1f;

        [Tooltip("目玉が1つ壊れてから、残りの目玉がダメージを受けない秒数（0 = すぐ受ける。2026-12-11 ユーザー決定で 3 秒）。" +
                 "大技のごほうびで削れる分はこの間も減る。")]
        [Range(0f, 10f)]
        public float partBreakGuardSeconds = 3f;

        [Tooltip("ON: 最後以外の目玉が壊れた瞬間に、フィールドの敵とボスの弾を全部消す（撃破数には入らない）。口は次の大技が始まるまで吐かない。" +
                 "大技の帯と、色つき菌を撃った時の表示が重ならないように（2026-12-11 ユーザー決定）。")]
        public bool clearEnemiesOnPartBreak = true;

        [Header("口（休みの間に雑魚と色つき菌を吐く）")]
        public BossMouthSettings mouth = new BossMouthSettings();

        [Header("大技（鏡のすきま・舌で綱引き）")]
        public BossMoveSettings moves = new BossMoveSettings();

        [Header("動き")]
        [Tooltip("戦いの間、コアへ少しずつ近づくか（2026-12-11 ユーザー決定: 近づかない。登場して止まった場所から動かない）。" +
                 "切っている間は近づく秒数・押し戻しは使わない（上下のゆれだけ残る）。")]
        public bool approachCore;

        [Tooltip("止まる場所からコアに届くまでの秒数（押し戻さなかったとき）。大きいほどゆっくり近づく。")]
        [Min(5f)]
        public float approachSeconds = 75f;

        [Tooltip("部位を1つ壊したときに押し戻す量（近づく秒数に換算した秒数）。")]
        [Min(0f)]
        public float pushBackSeconds = 9f;

        [Tooltip("上下にゆれる大きさ（遊べる範囲の高さの半分に対する割合。体がはみ出さない所まで）。")]
        [Range(0f, 1f)]
        public float bobAmount01 = 0.45f;

        [Tooltip("上下に1往復する秒数。")]
        [Min(1f)]
        public float bobPeriodSeconds = 9f;

        [Header("並び替え（FINAL WAVE）")]
        [Tooltip("並び替えのときに「FINAL WAVE」の帯を出すか（2026-12-10 ユーザー決定: 出さない。ボスウェーブ突入の演出が代わりに知らせる）。")]
        public bool showFormationBanner;

        [Tooltip("並び替えの帯の文字（帯を出すときだけ）。")]
        public string formationBanner = "FINAL WAVE";

        [Tooltip("並び替えの帯の小さい文字。")]
        public string formationSubText = "ボスが来る！ 配置が変わります";

        [Tooltip("並び替えの段階の長さ（秒）。4人が跳び終わるまでより長くする。")]
        [Min(1f)]
        public float formationSeconds = 3.6f;

        [Tooltip("コアが左へ滑る秒数。")]
        [Min(0.1f)]
        public float coreSlideSeconds = 1.2f;

        [Tooltip("障害物が動く秒数（残す物は行き先へ、残さない物は画面の端へ）。")]
        [Min(0.1f)]
        public float obstacleSlideSeconds = 1.4f;

        [Tooltip("カメラが全員同じ引きの画面へ移る秒数。")]
        [Min(0f)]
        public float cameraBlendSeconds = 1.2f;

        [Tooltip("配置の割合（ステージの広さから自動で作るときの決まり。ステージに目印があればそちらが優先）。")]
        public BossFormationShape formation = new BossFormationShape();

        [Tooltip("扇形の真ん中から端までの角度（度）。砲台ごとの扇（turretFans）が4台分そろっていないときに使う。")]
        [Range(5f, 90f)]
        public float sweepHalfAngle = 30f;

        [Tooltip("砲台ごとの扇（P1〜P4。ボスの方 = 真右から、上の端・下の端までの角度）。4台分そろっていなければ、全員 ±sweepHalfAngle。敵ウェーブ タブの地図で端の丸をドラッグすると入る（2026-12-02）。")]
        public BossTurretFan[] turretFans = new BossTurretFan[0];

        [Tooltip("扇形を往復する速さ（普段の回る速さに対する倍率）。")]
        [Min(0.05f)]
        public float sweepSpeedMultiplier = 1f;

        /// <summary>砲台ごとの扇が4台分そろっているか。</summary>
        public bool HasTurretFans
        {
            get
            {
                if (turretFans == null || turretFans.Length != 4)
                {
                    return false;
                }

                foreach (var fan in turretFans)
                {
                    if (fan == null)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>席 seat（0〜3）の扇の、真右から上の端・下の端までの角度（度）。上と下を足すと扇の幅。</summary>
        public void GetTurretFan(int seat, out float upDegrees, out float downDegrees)
        {
            if (HasTurretFans && seat >= 0 && seat < 4)
            {
                upDegrees = turretFans[seat].upDegrees;
                downDegrees = turretFans[seat].downDegrees;
                return;
            }

            upDegrees = sweepHalfAngle;
            downDegrees = sweepHalfAngle;
        }

        /// <summary>ボス戦で席 seat の砲台が往復する扇（真右から上 up・下 down まで）。</summary>
        public TurretSweep SweepFor(int seat, BossFormationLayout layout)
        {
            GetTurretFan(seat, out var up, out var down);
            return TurretSweep.Create(layout.turretAngle + (up - down) * 0.5f, Mathf.Max(0f, (up + down) * 0.5f), sweepSpeedMultiplier);
        }

        [Header("WARNING・登場")]
        [Tooltip("「WARNING」を見せる秒数（この後ボスが入ってくる）。ボスウェーブ突入の演出（見本ページの B）は、この秒数に合わせて伸び縮みする（見本と同じ速さは 2.95 秒）。")]
        [Min(0.5f)]
        public float warningSeconds = 2.95f;

        [Tooltip("ボスが右から入ってきて止まるまでの秒数。")]
        [Min(0.2f)]
        public float enterSeconds = 2f;

        [Tooltip("入ってくる間の足音（ズシン）の回数。最後の1歩が着地（ドン）。0 なら前と同じ、なめらかに入ってくる（2026-12-09 見本ページの D）。")]
        [Range(0, 6)]
        public int enterSteps = 3;

        [Tooltip("着地（ドン）してから戦いが始まるまでの秒数（咆哮を見せる間。この間は撃ってこない）。")]
        [Min(0f)]
        public float landHoldSeconds = 1.6f;

        [Tooltip("着地してから吠え始めるまでの秒数。")]
        [Min(0f)]
        public float roarDelaySeconds = 0.6f;

        [Tooltip("吠える（口を開けて震える）秒数。0 なら吠えない。")]
        [Min(0f)]
        public float roarSeconds = 0.9f;

        [Header("とどめ（全員で握れ！）")]
        [Tooltip("最後の目玉が壊れてから、「全員で にぎれ!!」の号令と4人のゲージが出るまでの秒数。" +
                 "目玉ブレイクの「ALL BREAK!!」の文字が消えるのを待つ（文字の出ている時間 ≒ 止め＋見せる＋消える秒数）。この間はゲージも溜まらない。")]
        [Range(0f, 3f)]
        public float finaleCallDelay = 1.5f;

        [Tooltip("握らなくてもゲージが少しずつ溜まるか（2026-12-13 ユーザー決定: 溜まらない。握った人だけ溜まる）。")]
        public bool gaugeAutoFill;

        [Tooltip("「握らなくても溜まる」がオンのとき、握らずに満タンになる秒数。")]
        [Min(1f)]
        public float gaugeMaxSeconds = 8f;

        [Tooltip("保険: ゲージが出てからこの秒数たっても全員そろわなければ、残りを満タンにしてとどめへ進む（席を離れた人がいても止まらないように）。0 = 保険なし。" +
                 "「とどめの最長の秒数」より短くすること（長いと、とどめの演出を見せずに試合が終わる）。")]
        [Min(0f)]
        public float gaugeGiveUpSeconds = 18f;

        [Tooltip("いちばん強く握り続けたときに、ゲージが満タンになる秒数。")]
        [Min(0.3f)]
        public float gaugeFullGripSeconds = 2.5f;

        [Tooltip("4本のレーザーが集まる場所（4人の列 0 〜 ボス 1 の間の割合）。")]
        [Range(0.1f, 0.8f)]
        public float mergePoint01 = 0.3f;

        [Tooltip("カメラがボスへ寄る大きさ（2 なら半分の広さを映す）。撃った瞬間（止めが終わった時）に一気に寄る（2026-12-13 見本ページの ② B）。")]
        [Range(1f, 3f)]
        public float finaleZoom = 1.5f;

        [Tooltip("光の玉が溜まっている間に、カメラが玉とボスの間へゆっくり寄る大きさ（1 なら寄らない）。")]
        [Range(1f, 2f)]
        public float finaleChargeZoom = 1.22f;

        [Tooltip("当たった瞬間に止まる秒数（ヒットストップ）。")]
        [Range(0f, 1f)]
        public float finaleHitStopSeconds = 0.3f;

        [Tooltip("止めの後のスローの秒数。この間にボスの体で小さな爆発が続き、終わった瞬間に大爆発して光る泡になる（2026-12-13 見本ページの ③ A）。")]
        [Range(0.3f, 3f)]
        public float finaleSlowSeconds = 1.38f;

        [Tooltip("スローの間のゲームの速さ（0.25 なら 4 分の 1）。")]
        [Range(0.05f, 1f)]
        public float finaleSlowScale = 0.35f;

        [Tooltip("スローの間に、ボスの体で続く小さな爆発の数。")]
        [Range(0, 16)]
        public int finaleChainCount = 7;

        [Tooltip("小さな爆発の間隔（実際の秒）。")]
        [Range(0.05f, 0.5f)]
        public float finaleChainInterval = 0.16f;

        [Tooltip("大爆発の前にボスがふくらむ量（0.18 なら 18% 大きく）。")]
        [Range(0f, 0.5f)]
        public float finaleInflate = 0.18f;

        [Tooltip("大爆発の後、カメラをボスに寄せたまま光る泡を見せる秒数（この後、4人の方へ戻る）。")]
        [Range(0f, 3f)]
        public float finaleAfterBurstSeconds = 1f;

        [Tooltip("大爆発の音（onDefeat）を消していく秒数。カメラが4人の方へ戻り始める瞬間に、ちょうど消えきるように下げる（音の残りは鳴らさない）。0 で最後まで鳴らす。")]
        [Range(0f, 3f)]
        public float defeatSoundFadeSeconds = 0.6f;

        [Tooltip("爆発の後、4人とコアを映す絵へカメラが戻る秒数。")]
        [Range(0.1f, 3f)]
        public float finaleReturnSeconds = 0.7f;

        [Tooltip("4人とコアを映す絵の寄り具合（1 なら引きの画面のまま）。")]
        [Range(1f, 2f)]
        public float finalePlayersZoom = 1.1f;

        [Tooltip("4人とコアを映したまま止まって見せる秒数（4人の顔の窓と「撃破!」のロゴを出す間。この後、試合が終わって結果へ）。")]
        [Range(0f, 5f)]
        public float finaleHoldSeconds = 2.4f;

        [Tooltip("当たった瞬間の光（白→暗→白の点滅）の強さ。0 で光らない。")]
        [Range(0f, 1f)]
        public float finaleFlashStrength = 0.75f;

        [Tooltip("撃破のときの画面の揺れの強さ（下の「撃破」の揺れに掛ける）。0 で揺れない。")]
        [Range(0f, 2f)]
        public float finaleShakeStrength = 1f;

        [Tooltip("最後の「全員で握れ！」の最長の秒数（安全のため。ゲージ・演出がこれより長くても、ここで必ず終わる）。")]
        [Min(3f)]
        public float finaleMaxSeconds = 30f;

        [Header("終わり")]

        [Tooltip("ボスがコアに届いたときに減らすコアの体力（最大の体力に対する割合。2026-11-15 ユーザー決定 45%）。")]
        [Range(0f, 1f)]
        public float reachCoreDamage01 = 0.45f;

        [Tooltip("ボスがコアに届いてから、クリアになるまでの秒数。")]
        [Min(0.5f)]
        public float reachedSeconds = 3f;

        [Header("そのほか")]
        [Tooltip("呼ぶ雑魚の種類（空なら、ウェーブの計画の湧きの行に出てくる最初の種類）。")]
        public EnemyTypeDefinition minionType;

        [Tooltip("ON: ボス戦の間も、このウェーブの湧きの行を流す（既定 OFF。雑魚はボスが呼ぶ）。")]
        public bool alsoPlayWaveSpawns;

        [Header("画面の揺れ")]
        public SimpleShakeSettings enterShake = new SimpleShakeSettings { amplitude = 0.5f, rollAmplitude = 0.8f, duration = 0.5f };
        public SimpleShakeSettings partBreakShake = new SimpleShakeSettings { amplitude = 0.4f, rollAmplitude = 0.6f, duration = 0.35f };
        public SimpleShakeSettings reachShake = new SimpleShakeSettings { amplitude = 0.8f, rollAmplitude = 1.5f, duration = 0.7f };
        public SimpleShakeSettings defeatShake = new SimpleShakeSettings { amplitude = 0.9f, rollAmplitude = 1.5f, duration = 0.9f };

        // 演出（D-Drive の番号札。各PCで鳴らす。空なら鳴らさない）。
        [Tooltip("「WARNING」が出たとき。")]
        public FortressEffect onWarning = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("ボス戦の BGM。「WARNING」が出たときに、試合の BGM から切り替える（空なら試合の BGM のまま。サウンドスタジオ N19）。")]
        public AssetId<BgmMarker> bossBgm;

        [Tooltip("ボスが入ってきて止まったとき。")]
        public FortressEffect onEnter = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("砲口が弾を撃ったとき（砲口の場所）。")]
        public FortressEffect onCannonFire = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("弾をレーザーで消したとき（弾の場所）。")]
        public FortressEffect onBulletBreak = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("弾がコアに当たったとき。")]
        public FortressEffect onBulletHitCore = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("菌を出す口が雑魚を呼んだとき。")]
        public FortressEffect onVentSpawn = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("部位を壊したとき（壊した人の色）。")]
        public FortressEffect onPartBreak = new FortressEffect();

        [Tooltip("レーザーが目玉に当たったとき（目玉の場所）。レーザーは当たりっぱなしになるので、下の「間隔」より短い間隔では鳴らさない。")]
        public FortressEffect onEyeHit = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("「目玉に当たった」を鳴らす最短の間隔（秒）。当て続けている間は、この間隔でくり返し鳴る。")]
        [Min(0.05f)]
        public float eyeHitInterval = 0.35f;

        [Tooltip("ボスがコアに届いたとき。")]
        public FortressEffect onReachCore = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("ボスを倒したとき（大爆発）。")]
        public FortressEffect onDefeat = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("口が雑魚を吐いたとき（口の場所）。")]
        public FortressEffect onMouthSpit = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("大技の「ため」が始まったとき（鏡・綱引きの始まり。ボスの場所）。")]
        public FortressEffect onMoveCharge = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("「ため」のあとのドン（鏡が飛び出す・舌が飛ぶ瞬間。口の場所）。")]
        public FortressEffect onMoveBurst = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("鏡が飛び出したとき。")]
        public FortressEffect onMirrorAppear = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("鏡がレーザーをはね返し始めたとき（当てた人の色。鏡の場所）。")]
        public FortressEffect onMirrorReflect = new FortressEffect();

        [Tooltip("舌がコアをつかんだとき。")]
        public FortressEffect onTongueGrab = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("綱引きに勝って舌がちぎれたとき（いちばん握った人の色）。")]
        public FortressEffect onTugWin = new FortressEffect();

        [Tooltip("綱引きに負けたとき（コアの場所）。")]
        public FortressEffect onTugLose = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("「全員で握れ！」が出たとき。")]
        public FortressEffect onFinaleStart = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("1人のゲージが満タンになったとき（その人の色。その人の砲台の場所）。")]
        public FortressEffect onGaugeFull = new FortressEffect();

        [Tooltip("4人のレーザーが1点に集まり始めたとき。")]
        public FortressEffect onMerge = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("溜めた光の玉から、極太のビームを撃った瞬間（ドン！）。")]
        public FortressEffect onFinaleBang = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("合体ビームがボスに当たった瞬間（止め）。")]
        public FortressEffect onFinaleHit = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("スローの間の小さな爆発（1回ごと。ボスの体の場所）。")]
        public FortressEffect onFinaleChain = new FortressEffect { tintWithPlayerColor = false };

        /// <summary>合体ビームの、集まり始めてからボスに当たるまでの秒数（2026-12-13 見本ページの ② B「溜めて、ドン」）。</summary>
        public const float MergeToHitSeconds = 1.85f;

        /// <summary>ゲージが満タンになってから試合が終わるまでの秒数。</summary>
        public float FinaleShowSeconds =>
            MergeToHitSeconds + finaleHitStopSeconds + finaleSlowSeconds + finaleAfterBurstSeconds + finaleReturnSeconds + finaleHoldSeconds;

        /// <summary>ボスウェーブの「WARNING ＋ 登場 ＋ 着地後の咆哮」の段階の長さ。</summary>
        public float WarningSeconds => Mathf.Max(0.5f, warningSeconds) + Mathf.Max(0.2f, enterSeconds) + Mathf.Max(0f, landHoldSeconds);

        /// <summary>並び替えの段階の長さ。</summary>
        public float FormationSeconds => Mathf.Max(1f, formationSeconds);

        public int PartCount => parts?.Count ?? 0;

        /// <summary>デザイナーの絵で組み立てるか。</summary>
        public bool UsesArt => art != null && art.HasBody;

        /// <summary>体の中心から、いちばん前（左）までの距離（体の半径を 1 とした値。配置とカメラの計算に使う）。</summary>
        public float FrontExtent => UsesArt ? Mathf.Max(0.5f, art.frontExtent) : 1f;

        /// <summary>体の中心から、いちばん後ろ（右）までの距離。</summary>
        public float BackExtent => UsesArt ? Mathf.Max(0.5f, art.backExtent) : 1f;

        /// <summary>既定の部位: 目玉3つ（2026-11-27 ユーザー決定）。巡回する円の上に 120 度ずつ。</summary>
        public static List<BossPartDefinition> DefaultParts() => new List<BossPartDefinition>
        {
            new BossPartDefinition { label = "目玉（上）", kind = BossPartKind.Eye, orbitStartDegrees = 94f, radius = 0.23f, maxHealth = 80f, firstDelaySeconds = 1.2f, intervalMin = 2.6f, intervalMax = 3.6f },
            new BossPartDefinition { label = "目玉（右）", kind = BossPartKind.Eye, orbitStartDegrees = -26f, radius = 0.23f, maxHealth = 80f, firstDelaySeconds = 2.4f, intervalMin = 2.6f, intervalMax = 3.6f },
            new BossPartDefinition { label = "目玉（左下）", kind = BossPartKind.Eye, orbitStartDegrees = -146f, radius = 0.23f, maxHealth = 80f, firstDelaySeconds = 3.6f, intervalMin = 2.6f, intervalMax = 3.6f },
        };

        private void OnValidate()
        {
            parts ??= DefaultParts();
            art ??= BossArtSettings.CreateDefault();
            mouth ??= new BossMouthSettings();
            moves ??= new BossMoveSettings();
            moves.mirror ??= new BossMirrorSettings();
            moves.tug ??= new BossTugSettings();
        }
    }
}
