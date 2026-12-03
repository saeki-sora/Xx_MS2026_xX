using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MS2026.Stage
{
    /// <summary>
    /// 背景オブジェクトのモデルに入っているアニメ（クラゲのふわふわ等）を、ずっと繰り返し再生する。
    /// Animator Controller は作らず、クリップを直接流す（Playables）。見た目だけなので通信はしない（各PCが自分で再生する）。
    /// 繰り返しはこの部品が自分で巻き戻すので、FBX 側の「Loop Time」の設定は要らない。
    /// 再生は Play 中だけ。編集中に動きを見るときは、インスペクターかスタジオの「シーンで動かしてみる」を使う（シーンは書き換わらない）。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(StageProp))]
    public sealed class StagePropAnimation : MonoBehaviour
    {
        [Tooltip("再生するアニメ。モデルの中に入っているクリップ。ステージ背景スタジオで「アニメさせる」をONにすると自動で入る。")]
        public AnimationClip clip;

        [Tooltip("再生の速さ。1で元の速さ、0.5で半分の速さ、0で止まる。")]
        [Range(0f, 3f)]
        public float speed = 1f;

        [Tooltip("ONなら、始める場所をランダムにする。同じ物を何匹も置いても、そろって同じ動きにならない。")]
        public bool randomStart = true;

        [Tooltip("「始める場所をランダムに」がOFFのとき、アニメのどこから始めるか（0=最初、0.5=真ん中）。")]
        [Range(0f, 1f)]
        public float startAt;

        [Tooltip("ONなら、ゲームのスロー演出（試合の終わりなど）のとき、アニメもゆっくりになる。")]
        public bool followSlowMotion = true;

        [Tooltip("アニメを当てる先（モデルの根元の Animator）。空なら、モデルの中から自動で探す。")]
        public Animator animator;

        private PlayableGraph _graph;
        private AnimationClipPlayable _playable;
        private double _time;

        /// <summary>今アニメのどこにいるか（0〜1）。ツールの表示用。Play 中でなければ 0。</summary>
        public float NormalizedTime => clip != null && clip.length > 0f ? (float)(_time / clip.length) : 0f;

        /// <summary>今再生しているか。ツールの表示用。</summary>
        public bool IsRunning => _graph.IsValid();

        /// <summary>アニメを当てる先。指定が無ければモデルの中の Animator。</summary>
        public Animator ResolveAnimator()
        {
            if (animator != null)
            {
                return animator;
            }

            var prop = GetComponent<StageProp>();
            var root = prop != null && prop.modelRoot != null ? prop.modelRoot : transform;
            return root.GetComponentInChildren<Animator>(true);
        }

        /// <summary>最初から再生し直す（設定を変えたあとなど）。Play 中だけ効く。</summary>
        public void Restart()
        {
            Stop();
            if (isActiveAndEnabled && Application.isPlaying)
            {
                Begin();
            }
        }

        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                Begin();
            }
        }

        private void OnDisable()
        {
            Stop();
        }

        private void Update()
        {
            if (!_graph.IsValid())
            {
                return;
            }

            var deltaTime = followSlowMotion ? Time.deltaTime : Time.unscaledDeltaTime;
            _time = StagePropAnimationTime.Wrap(_time + deltaTime * speed, clip.length);
            _playable.SetTime(_time);
            _graph.Evaluate(0f);
        }

        private void Begin()
        {
            if (clip == null || clip.length <= 0f)
            {
                return;
            }

            if (clip.legacy)
            {
                Debug.LogWarning($"[StagePropAnimation] {name}: アニメ「{clip.name}」が古い形式（Legacy）なので再生できません。FBX の Rig を Generic にしてください。", this);
                return;
            }

            var target = ResolveAnimator();
            if (target == null)
            {
                Debug.LogWarning($"[StagePropAnimation] {name}: アニメを当てる先（Animator）が見つかりません。ステージ背景スタジオで「アニメさせる」を入れ直してください。", this);
                return;
            }

            // 足元の位置はステージで決めているので、アニメに動かさせない。
            target.applyRootMotion = false;

            _graph = PlayableGraph.Create($"{name}.StagePropAnimation");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _playable = AnimationClipPlayable.Create(_graph, clip);
            _playable.SetApplyFootIK(false);
            var output = AnimationPlayableOutput.Create(_graph, "Animation", target);
            output.SetSourcePlayable(_playable);

            var start = randomStart ? Random.value : startAt;
            _time = StagePropAnimationTime.Wrap(start * clip.length, clip.length);
            _playable.SetTime(_time);
            _graph.Evaluate(0f);
        }

        private void Stop()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
        }
    }

    /// <summary>繰り返し再生の時間の計算（テストできるよう分けてある）。</summary>
    public static class StagePropAnimationTime
    {
        /// <summary>時間を 0 以上・長さ未満に巻き戻す。長さが 0 以下なら 0。</summary>
        public static double Wrap(double time, double length)
        {
            if (length <= 0d || double.IsNaN(time) || double.IsInfinity(time))
            {
                return 0d;
            }

            var wrapped = time % length;
            return wrapped < 0d ? wrapped + length : wrapped;
        }
    }
}
