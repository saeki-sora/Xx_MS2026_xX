using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボス戦で、この飾りも障害物といっしょに画面の端（近い方の上下）へ逃がす（2026-12-17。ふだん飾りは道をふさがないので、ボス戦でも動かない）。
    /// 道をふさぐ障害物には付けなくてよい（そちらは「ボス戦での障害物の扱い」で決める）。付けても二重には動かない。
    /// 試合が終わるとほかの障害物と同じく元の場所へ戻る。見た目だけなので通信はしない。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Fortress/ボス戦で逃がす飾り")]
    public sealed class BossEscapeDecoration : MonoBehaviour
    {
        [Tooltip("画面の外へ出すときに足す余白（m）。見た目の大きさには自動で足す。端に少し見えてしまうなら大きくする。")]
        [Min(0f)]
        public float extraMargin;

        /// <summary>見た目の大きさ（中心からいちばん遠い端まで。絵が無ければ 0.5 m）。</summary>
        public float VisualRadius()
        {
            var any = false;
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer)
                {
                    continue;
                }

                if (!any)
                {
                    bounds = r.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            if (!any)
            {
                return 0.5f;
            }

            // 中心は transform の位置（動かすのはそこなので、そこから一番遠い端まで）。
            var p = (Vector2)transform.position;
            var dx = Mathf.Max(Mathf.Abs(bounds.max.x - p.x), Mathf.Abs(bounds.min.x - p.x));
            var dy = Mathf.Max(Mathf.Abs(bounds.max.y - p.y), Mathf.Abs(bounds.min.y - p.y));
            return Mathf.Max(0.5f, Mathf.Max(dx, dy));
        }
    }
}
