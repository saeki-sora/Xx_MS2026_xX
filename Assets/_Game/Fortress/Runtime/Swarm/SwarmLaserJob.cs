using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace MS2026.Fortress
{
    /// <summary>
    /// レーザー（太さを持つ線分）に触れている敵にダメージを与える。空間ハッシュを使い、
    /// ビームの周囲のセルだけを調べる。maxHitsが正のときは、ビームの始点に近い順にその数だけ当てる。
    /// あわせて、被弾フラッシュが消えていた敵に当たった「瞬間」を newHits に記録する（maxNewHits 件まで。演出用）。
    /// 記録の枠を特定のレーザーが使い切らないよう、調べるビームの順番を beamOffset でフレームごとにずらす。
    /// 爆弾の敵の爆発（blasts。円の中にいる敵に一度だけダメージ）もここで与える。爆発は「当たった瞬間」の記録には載せない。
    /// </summary>
    [BurstCompile]
    public struct SwarmLaserJob : IJob
    {
        [ReadOnly] public NativeArray<float2> pos;
        public NativeArray<float> hp;
        public NativeArray<float> flash;
        public NativeArray<int> lastHit;
        [ReadOnly] public NativeArray<int> typeIdx;
        [ReadOnly] public NativeArray<SwarmTypeParams> types;
        [ReadOnly] public NativeArray<SwarmBeam> beams;
        public int beamCount;

        /// <summary>1ならダメージ0のビームでも「最後に当てた人」を記録する（Client。倒されたときの演出用）。</summary>
        public int recordOwnerWithoutDamage;

        [ReadOnly] public NativeArray<SwarmBlast> blasts;
        public int blastCount;

        [ReadOnly] public NativeArray<int> cellStart;
        [ReadOnly] public NativeArray<int> cellItems;
        public float2 hashOrigin;
        public float hashInvCell;
        public int hashW;
        public int hashH;

        public float maxRadius;
        public float dt;

        public NativeArray<float> hitT;
        public NativeArray<int> hitIdx;

        public NativeArray<SwarmBeamHit> newHits;
        public NativeArray<int> newHitCount;
        public int maxNewHits;
        public int beamOffset;

        public void Execute()
        {
            newHitCount[0] = 0;
            for (var n = 0; n < beamCount; n++)
            {
                ApplyBeam(beams[(n + beamOffset) % beamCount]);
            }

            for (var n = 0; n < blastCount; n++)
            {
                ApplyBlast(blasts[n]);
            }
        }

        private void ApplyBlast(SwarmBlast blast)
        {
            var margin = blast.radius + maxRadius;
            var minCell = SwarmMath.HashCell(blast.center - margin, hashOrigin, hashInvCell, hashW, hashH);
            var maxCell = SwarmMath.HashCell(blast.center + margin, hashOrigin, hashInvCell, hashW, hashH);

            for (var y = minCell.y; y <= maxCell.y; y++)
            {
                for (var x = minCell.x; x <= maxCell.x; x++)
                {
                    var c = y * hashW + x;
                    var end = cellStart[c + 1];
                    for (var k = cellStart[c]; k < end; k++)
                    {
                        var j = cellItems[k];
                        var tp = types[typeIdx[j]];
                        var reach = blast.radius + math.max(tp.radius, tp.hitRadius);
                        if (math.distancesq(pos[j], blast.center) > reach * reach || hp[j] <= 0f || !CanHit(tp, blast.owner))
                        {
                            continue;
                        }

                        hp[j] = hp[j] - blast.damage;
                        flash[j] = 1f;
                        if (blast.owner >= 0 && blast.damage > 0f)
                        {
                            lastHit[j] = blast.owner;
                        }
                    }
                }
            }
        }

        private void ApplyBeam(SwarmBeam beam)
        {
            var a = beam.origin;
            var ab = beam.end - a;
            var lengthSq = math.lengthsq(ab);
            var margin = beam.halfWidth + maxRadius;
            var minCell = SwarmMath.HashCell(math.min(a, beam.end) - margin, hashOrigin, hashInvCell, hashW, hashH);
            var maxCell = SwarmMath.HashCell(math.max(a, beam.end) + margin, hashOrigin, hashInvCell, hashW, hashH);

            var limited = beam.maxHits > 0;
            var cap = math.min(beam.maxHits, hitT.Length);
            var buffered = 0;
            var damage = beam.damagePerSecond * dt;

            // 斜めの長いビーム（射程無限）で、囲む四角のマスを全部調べると重い。
            // 行ごとに「その行の高さ（±margin）を通るビームの部分」の左右の幅だけ調べる（調べるマスがビームの長さに比例するだけになる）。
            var cell = 1f / hashInvCell;
            var minX = math.min(a.x, beam.end.x);
            var maxX = math.max(a.x, beam.end.x);
            var sloped = math.abs(ab.y) > 1e-6f;
            for (var y = minCell.y; y <= maxCell.y; y++)
            {
                var rowMinX = minCell.x;
                var rowMaxX = maxCell.x;

                // 上下の端の行（グリッドの外にはみ出た敵が寄せられている）は、念のため四角の幅のまま調べる。
                if (sloped && y > 0 && y < hashH - 1)
                {
                    var y0 = hashOrigin.y + y * cell - margin;
                    var y1 = hashOrigin.y + (y + 1) * cell + margin;
                    var t0 = math.clamp((y0 - a.y) / ab.y, 0f, 1f);
                    var t1 = math.clamp((y1 - a.y) / ab.y, 0f, 1f);
                    var xa = a.x + ab.x * t0;
                    var xb = a.x + ab.x * t1;
                    var lo = math.max(math.min(xa, xb), minX) - margin;
                    var hi = math.min(math.max(xa, xb), maxX) + margin;
                    rowMinX = math.max(minCell.x, SwarmMath.HashCell(new float2(lo, hashOrigin.y), hashOrigin, hashInvCell, hashW, hashH).x);
                    rowMaxX = math.min(maxCell.x, SwarmMath.HashCell(new float2(hi, hashOrigin.y), hashOrigin, hashInvCell, hashW, hashH).x);
                }

                for (var x = rowMinX; x <= rowMaxX; x++)
                {
                    var c = y * hashW + x;
                    var end = cellStart[c + 1];
                    for (var k = cellStart[c]; k < end; k++)
                    {
                        var j = cellItems[k];
                        var p = pos[j];
                        var t = lengthSq > 1e-8f ? math.clamp(math.dot(p - a, ab) / lengthSq, 0f, 1f) : 0f;
                        var tp = types[typeIdx[j]];
                        var reach = beam.halfWidth + math.max(tp.radius, tp.hitRadius);
                        if (math.distancesq(p, a + ab * t) > reach * reach || !CanHit(tp, beam.owner))
                        {
                            continue; // 色つき菌は持ち主以外の攻撃をすり抜ける（貫通の数にも数えない）
                        }

                        if (!limited)
                        {
                            Hit(j, beam.owner, damage);
                            continue;
                        }

                        int slot;
                        if (buffered < cap)
                        {
                            slot = buffered;
                            buffered++;
                        }
                        else if (t < hitT[cap - 1])
                        {
                            slot = cap - 1;
                        }
                        else
                        {
                            continue;
                        }

                        while (slot > 0 && hitT[slot - 1] > t)
                        {
                            hitT[slot] = hitT[slot - 1];
                            hitIdx[slot] = hitIdx[slot - 1];
                            slot--;
                        }

                        hitT[slot] = t;
                        hitIdx[slot] = j;
                    }
                }
            }

            for (var n = 0; n < buffered; n++)
            {
                Hit(hitIdx[n], beam.owner, damage);
            }
        }

        /// <summary>この敵に、この人の攻撃が効くか（色つき菌は持ち主の攻撃だけ）。</summary>
        private static bool CanHit(in SwarmTypeParams tp, int owner) => tp.onlyOwnerPlusOne == 0 || tp.onlyOwnerPlusOne == owner + 1;

        private void Hit(int j, int owner, float damage)
        {
            // 被弾フラッシュが消えていた(=しばらく当たっていなかった)敵に当たった瞬間だけ記録する。
            // 同じフレームに2本目のビームが当たっても、1本目でフラッシュが付くので二重には記録されない。
            if (flash[j] <= 0f)
            {
                var count = newHitCount[0];
                if (count < maxNewHits)
                {
                    newHits[count] = new SwarmBeamHit { position = pos[j], owner = owner };
                    newHitCount[0] = count + 1;
                }
            }

            hp[j] = hp[j] - damage;
            flash[j] = 1f;

            // 最後にダメージを与えたプレイヤー（倒したときに、だれの撃破として数えるか）。
            // Clientのビームはダメージ0だが、倒されたときの演出（光の粒の色・行き先）に使うので書く（Clientでは撃破数は数えない）。
            if (owner >= 0 && (damage > 0f || recordOwnerWithoutDamage != 0))
            {
                lastHit[j] = owner;
            }
        }
    }
}
