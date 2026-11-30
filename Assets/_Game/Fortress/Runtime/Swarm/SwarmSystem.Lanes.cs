using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>群衆の中の、見張っている種類の敵1体分（<see cref="SwarmSystem.TrackedAgents"/>）。</summary>
    public struct SwarmTrackedAgent
    {
        public int NetId;
        public EnemyTypeDefinition Type;
        public Vector2 Position;
    }

    /// <summary>
    /// ボス戦の色つき菌（2026-11-26 ユーザー決定）のための群衆側の仕組み。
    /// ・決まった高さを通って進ませる（<see cref="SetTypeLane"/>。持ち主の砲台の高さを通ってからコアへ。動かすのは Host・オフラインの計算だけ）
    /// ・見張る種類の敵の場所を毎フレーム集める（<see cref="TrackType"/>・<see cref="TrackedAgents"/>。全PC。足元の輪・札を出す係が読む）
    /// 倒せる人の決まり（持ち主の攻撃だけが効く）は <see cref="EnemyTypeDefinition.onlyPlayer"/> → <see cref="SwarmLaserJob"/>。
    /// </summary>
    public sealed partial class SwarmSystem
    {
        private readonly Dictionary<EnemyTypeDefinition, Vector2> _lanes = new Dictionary<EnemyTypeDefinition, Vector2>();
        private readonly List<EnemyTypeDefinition> _trackedTypes = new List<EnemyTypeDefinition>();
        private readonly List<SwarmTrackedAgent> _tracked = new List<SwarmTrackedAgent>();

        /// <summary>見張っている種類の敵（全PC。毎フレーム更新。一覧は使い回すので、持ち続けないこと）。</summary>
        public IReadOnlyList<SwarmTrackedAgent> TrackedAgents => _tracked;

        /// <summary>この種類の敵を、x が untilX より右にいる間は laneY の高さへ寄せながら進ませる。</summary>
        public void SetTypeLane(EnemyTypeDefinition type, float laneY, float untilX)
        {
            if (type != null)
            {
                _lanes[type] = new Vector2(laneY, untilX);
            }
        }

        /// <summary>高さの指定を全部やめる。</summary>
        public void ClearTypeLanes() => _lanes.Clear();

        /// <summary>この種類の敵の場所を毎フレーム集める（<see cref="TrackedAgents"/>）。</summary>
        public void TrackType(EnemyTypeDefinition type)
        {
            if (type != null && !_trackedTypes.Contains(type))
            {
                _trackedTypes.Add(type);
            }
        }

        public void UntrackType(EnemyTypeDefinition type)
        {
            _trackedTypes.Remove(type);
            if (_trackedTypes.Count == 0)
            {
                _tracked.Clear();
            }
        }

        private void ApplyLane(int typeIndex, EnemyTypeDefinition definition)
        {
            if (_lanes.Count == 0 || !_lanes.TryGetValue(definition, out var lane))
            {
                return;
            }

            var p = _typeParams[typeIndex];
            p.laneOn = 1;
            p.laneY = lane.x;
            p.laneUntilX = lane.y;
            _typeParams[typeIndex] = p;
        }

        // ジョブが止まっていて配列を読める間に呼ぶ（Update の中）。
        private void UpdateTrackedAgents()
        {
            _tracked.Clear();
            if (_trackedTypes.Count == 0)
            {
                return;
            }

            var count = Storage.Count;
            var typeIdx = Storage.typeIdx;
            var pos = Storage.pos;
            var ids = Storage.netId;
            for (var i = 0; i < count; i++)
            {
                var type = typeIdx[i];
                if (type < 0 || type >= _types.Count)
                {
                    continue;
                }

                var definition = _types[type];
                if (!_trackedTypes.Contains(definition))
                {
                    continue;
                }

                _tracked.Add(new SwarmTrackedAgent { NetId = ids[i], Type = definition, Position = pos[i] });
            }
        }
    }
}
