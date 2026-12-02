using System;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボス戦の配置を、ステージの「遊べる範囲」から自動で作るときの割合（<see cref="BossDefinition.formation"/>）。
    /// 横の割合は範囲の左端を 0、右端を 1。縦は下端を 0、上端を 1。ステージに目印（<see cref="BossFormationMarkers"/>）があればそちらが優先。
    /// </summary>
    [Serializable]
    public sealed class BossFormationShape
    {
        [Tooltip("コアの横の場所（範囲の左端 0 〜 右端 1）。")]
        [Range(0f, 0.5f)]
        public float coreX01 = 0.08f;

        [Tooltip("4人の縦一列の横の場所。")]
        [Range(0f, 0.6f)]
        public float turretX01 = 0.2f;

        [Tooltip("縦一列のいちばん上（P1）の高さ（下端 0 〜 上端 1）。")]
        [Range(0.5f, 1f)]
        public float turretTop01 = 0.84f;

        [Tooltip("縦一列のいちばん下（P4）の高さ。")]
        [Range(0f, 0.5f)]
        public float turretBottom01 = 0.16f;

        [Tooltip("ボスが止まる場所（右端寄り）。ただしレーザーが部位に届く距離より遠くにはしない。")]
        [Range(0.3f, 1f)]
        public float bossStopX01 = 0.74f;

        [Tooltip("ボスの体の前の端が、レーザーの届く距離のこの割合の所で止まる（届く距離より遠くならこちらを使う）。")]
        [Range(0.3f, 1f)]
        public float bossStopRangeFraction = 0.88f;

        [Tooltip("ON なら、ボスが止まる場所を横 bossStopX01・高さ bossStopY01 にそのまま置く（レーザーの届く距離で寄せない）。敵ウェーブ タブの地図でボスをドラッグすると ON になる（2026-12-02）。")]
        public bool bossStopManual;

        [Tooltip("ボスが止まる高さ（下端 0 〜 上端 1。bossStopManual のときだけ。体がはみ出さない所まで）。上下にゆれる真ん中。")]
        [Range(0f, 1f)]
        public float bossStopY01 = 0.5f;

        [Tooltip("ボスが「コアに届いた」とする線（4人の列から、体の半径のこの倍だけ右）。")]
        [Min(0f)]
        public float reachLineOffset = 0.25f;

        [Tooltip("残さない障害物を逃がすとき、遊べる範囲の上下の端からさらに外へ出す距離（メートル）。")]
        [Min(0f)]
        public float escapeMargin = 1.5f;

        [Tooltip("自動で残す障害物の数（ステージに残し方の指定が無いとき）。")]
        [Range(0, 4)]
        public int autoKeepCount = 2;

        [Tooltip("自動で残す障害物の横の場所。")]
        [Range(0.2f, 0.8f)]
        public float keepX01 = 0.45f;

        [Tooltip("自動で残す障害物の高さ（上の物・下の物）。")]
        public Vector2 keepY01 = new Vector2(0.75f, 0.25f);
    }

    /// <summary>ボス戦の配置（全員のPCで同じ計算。ワールド座標）。</summary>
    public struct BossFormationLayout
    {
        /// <summary>遊べる範囲（見える範囲と経路の範囲の重なり）。</summary>
        public Rect area;

        public Vector2 core;

        /// <summary>P1〜P4 の砲台の場所（P1 が上）。</summary>
        public Vector2[] turrets;

        /// <summary>砲台の扇形の真ん中の向き（<see cref="LaserTurret.AimAngleDegrees"/> と同じ。ボスの方）。</summary>
        public float turretAngle;

        /// <summary>ボスの体の半径（メートル）。</summary>
        public float bossRadius;

        /// <summary>ボスが止まる場所（上下にゆれる真ん中）。</summary>
        public Vector2 bossStop;

        /// <summary>ボスが入ってくる前にいる場所（画面の右の外）。</summary>
        public Vector2 bossEntry;

        /// <summary>ボスの中心がこの X より左に来たら「コアに届いた」。</summary>
        public float reachCenterX;

        /// <summary>上下にゆれる大きさ（メートル）。</summary>
        public float bobAmplitude;

        public bool IsValid => turrets != null && turrets.Length == 4 && bossRadius > 0f;
    }

    /// <summary>ボス戦の配置の計算（Unity の物を使わない。テストあり）。</summary>
    public static class BossFormationMath
    {
        /// <summary>
        /// 遊べる範囲から配置を作る。laserRange はレーザーの届く距離（ボスが遠すぎて部位に届かない、を防ぐ）。
        /// frontExtent・backExtent は体の中心からいちばん前（左）・後ろ（右）までの距離（体の半径を 1 とした値。
        /// 丸い仮の体は 1。デザイナーの絵は目玉が顔の前を回るので前が長い。2026-11-27）。
        /// </summary>
        public static BossFormationLayout Compute(Rect area, BossFormationShape shape, float bodyRadius01, float bobAmount01, float laserRange,
            float frontExtent = 1f, float backExtent = 1f)
        {
            frontExtent = Mathf.Max(0.5f, frontExtent);
            backExtent = Mathf.Max(0.5f, backExtent);
            shape ??= new BossFormationShape();
            var w = Mathf.Max(0.01f, area.width);
            var h = Mathf.Max(0.01f, area.height);
            var radius = Mathf.Max(0.1f, h * Mathf.Clamp(bodyRadius01, 0.02f, 0.45f));
            var midY = area.center.y;

            var layout = new BossFormationLayout
            {
                area = area,
                bossRadius = radius,
                turrets = new Vector2[4],
                turretAngle = -90f // 右（+X）向き
            };

            layout.core = new Vector2(area.xMin + w * shape.coreX01, midY);
            var turretX = area.xMin + w * Mathf.Max(shape.turretX01, shape.coreX01 + 0.02f);
            var top = area.yMin + h * shape.turretTop01;
            var bottom = area.yMin + h * shape.turretBottom01;
            for (var i = 0; i < 4; i++)
            {
                layout.turrets[i] = new Vector2(turretX, Mathf.Lerp(top, bottom, i / 3f));
            }

            // 止まる場所: 右端寄り。ただし体の前の端がレーザーの届く距離より遠くならない所まで寄せる。
            // 手で置いた（bossStopManual）なら、横も高さもその割合のまま（届く距離で寄せない）。
            var stopX = area.xMin + w * shape.bossStopX01;
            var stopY = midY;
            if (shape.bossStopManual)
            {
                var edge = Mathf.Min(radius * 1.05f, h * 0.5f);
                stopY = Mathf.Clamp(area.yMin + h * Mathf.Clamp01(shape.bossStopY01), area.yMin + edge, area.yMax - edge);
            }
            else if (laserRange > 0f)
            {
                stopX = Mathf.Min(stopX, turretX + laserRange * shape.bossStopRangeFraction + radius * 0.9f * frontExtent);
            }

            stopX = Mathf.Max(stopX, turretX + radius * (frontExtent + 1.2f));
            layout.bossStop = new Vector2(stopX, stopY);
            layout.bossEntry = new Vector2(Mathf.Max(area.xMax, stopX) + radius * (backExtent + 1.4f), stopY);
            layout.reachCenterX = turretX + radius * (frontExtent + shape.reachLineOffset);
            // ゆれは近いほうの上下の端まで（真ん中に止まるときは今までと同じ）。
            var room = Mathf.Min(stopY - area.yMin, area.yMax - stopY);
            layout.bobAmplitude = Mathf.Max(0f, (room - radius * 1.05f) * Mathf.Clamp01(bobAmount01));
            return layout;
        }

        /// <summary>ボスが今の X にいるときの「近づき具合」（止まる場所 0 〜 コアに届く 1）。</summary>
        public static float Approach01(in BossFormationLayout layout, float bossX)
        {
            var span = layout.bossStop.x - layout.reachCenterX;
            return span > 1e-4f ? Mathf.Clamp01((layout.bossStop.x - bossX) / span) : 1f;
        }

        /// <summary>止まる場所からコアに届くまで approachSeconds で近づく速さ（メートル/秒）。</summary>
        public static float ApproachSpeed(in BossFormationLayout layout, float approachSeconds) =>
            Mathf.Max(0f, layout.bossStop.x - layout.reachCenterX) / Mathf.Max(0.1f, approachSeconds);

        /// <summary>残さない障害物の逃げ先: 近い方の上下の端の外へ（横の場所はそのまま、範囲の中に収める）。</summary>
        public static Vector2 EscapePosition(Vector2 position, Rect area, float objectRadius, float margin)
        {
            var x = Mathf.Clamp(position.x, area.xMin, area.xMax);
            var up = position.y >= area.center.y;
            var y = up ? area.yMax + objectRadius + margin : area.yMin - objectRadius - margin;
            return new Vector2(x, y);
        }

        /// <summary>自動で残す障害物の行き先（index 番目）。</summary>
        public static Vector2 KeepPosition(int index, Rect area, BossFormationShape shape)
        {
            shape ??= new BossFormationShape();
            var y01 = index % 2 == 0 ? shape.keepY01.x : shape.keepY01.y;
            var x01 = shape.keepX01 + (index / 2) * 0.12f;
            return new Vector2(area.xMin + area.width * x01, area.yMin + area.height * y01);
        }

        /// <summary>
        /// 自動の置き場 index 番目を world へ動かしたときの割合を shape に入れる（<see cref="KeepPosition"/> の逆。敵ウェーブ タブの地図でドラッグしたとき）。
        /// 横の場所は全部の置き場で共通（3・4番目はそこから右へずれる）、高さは上の物（偶数番）か下の物（奇数番）。
        /// </summary>
        public static void MoveKeepPosition(BossFormationShape shape, int index, Vector2 world, Rect area)
        {
            var x01 = (world.x - area.xMin) / Mathf.Max(0.01f, area.width) - (index / 2) * 0.12f;
            var y01 = Mathf.Clamp01((world.y - area.yMin) / Mathf.Max(0.01f, area.height));
            shape.keepX01 = Mathf.Clamp(x01, 0.2f, 0.8f);
            if (index % 2 == 0)
            {
                shape.keepY01.x = y01;
            }
            else
            {
                shape.keepY01.y = y01;
            }
        }

        /// <summary>
        /// ボスの止まる場所を world へ動かしたときの割合を shape に入れる（手で置いた扱いにする。敵ウェーブ タブの地図でボスをドラッグしたとき）。
        /// 横は 0.3〜1（<see cref="BossFormationShape.bossStopX01"/> の範囲）、高さは 0〜1。
        /// </summary>
        public static void MoveBossStop(BossFormationShape shape, Vector2 world, Rect area)
        {
            shape.bossStopManual = true;
            shape.bossStopX01 = Mathf.Clamp((world.x - area.xMin) / Mathf.Max(0.01f, area.width), 0.3f, 1f);
            shape.bossStopY01 = Mathf.Clamp01((world.y - area.yMin) / Mathf.Max(0.01f, area.height));
        }

        /// <summary>2つの矩形の重なり（重ならなければ a）。</summary>
        public static Rect IntersectOr(Rect a, Rect b)
        {
            var xMin = Mathf.Max(a.xMin, b.xMin);
            var yMin = Mathf.Max(a.yMin, b.yMin);
            var xMax = Mathf.Min(a.xMax, b.xMax);
            var yMax = Mathf.Min(a.yMax, b.yMax);
            return xMax - xMin > 0.5f && yMax - yMin > 0.5f ? Rect.MinMaxRect(xMin, yMin, xMax, yMax) : a;
        }

        /// <summary>なめらかに始まってなめらかに止まる（0〜1）。</summary>
        public static float EaseInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        /// <summary>勢いよく出て、ゆっくり止まる（0〜1）。</summary>
        public static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - Mathf.Pow(1f - t, 3f);
        }
    }
}
