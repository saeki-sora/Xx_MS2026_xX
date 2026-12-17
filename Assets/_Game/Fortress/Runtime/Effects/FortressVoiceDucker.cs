using System.Collections.Generic;
using DDrive.Foundation.Handle;
using DDrive.Runtime.Audio;
using DDrive.Runtime.Loop;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 声（「声」の印の付いた欄）が鳴っている間だけ、BGM を少し下げる（2026-12-17 ユーザー要望「キャラボイスが流れていたら BGM をちょっと抑える」）。
    /// 下げる量は <see cref="FortressSoundBalance.bgmDuringVoice"/>（サウンドスタジオの「はじめに」）。
    /// プロジェクトにミキサー（AudioMixer）が無いので、D-Drive の BGM の AudioSource の音量に直接掛ける。
    /// D-Drive がフェードなどで音量を書き換えたときは、その値を元の音量として受け取り直す。
    /// </summary>
    public sealed class FortressVoiceDucker : MonoBehaviour
    {
        /// <summary>下げきるまでの秒数。</summary>
        private const float AttackSeconds = 0.15f;

        /// <summary>声が終わってから元に戻るまでの秒数。</summary>
        private const float ReleaseSeconds = 0.6f;

        private static FortressVoiceDucker _instance;
        private static readonly List<Handle<SeMarker>> Voices = new List<Handle<SeMarker>>();

        private readonly Dictionary<AudioSource, (float baseVolume, float written)> _sources =
            new Dictionary<AudioSource, (float, float)>();
        private readonly List<AudioSource> _channels = new List<AudioSource>();
        private float _level = 1f;

        /// <summary>声を鳴らしたときに呼ぶ。鳴り終わるまで BGM を下げる。</summary>
        public static void Register(Handle<SeMarker> voice)
        {
            if (voice == Handle<SeMarker>.Invalid || !Application.isPlaying)
            {
                return;
            }

            Voices.Add(voice);
            if (_instance == null)
            {
                var go = new GameObject("[Fortress] VoiceDucker") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<FortressVoiceDucker>();
            }
        }

        private void LateUpdate()
        {
            var bootstrap = DDriveRuntimeBootstrap.Instance;
            var audio = bootstrap != null ? bootstrap.Audio : null;
            for (var i = Voices.Count - 1; i >= 0; i--)
            {
                if (audio == null || !audio.IsPlaying(Voices[i]))
                {
                    Voices.RemoveAt(i);
                }
            }

            var target = Voices.Count > 0 ? DuckLevel : 1f;
            var seconds = target < _level ? AttackSeconds : ReleaseSeconds;
            _level = Mathf.MoveTowards(_level, target, Time.unscaledDeltaTime / seconds);
            Apply(bootstrap);
        }

        private static float DuckLevel =>
            FortressSoundBalance.Current != null ? FortressSoundBalance.Current.bgmDuringVoice : FortressSoundBalance.DefaultBgmDuringVoice;

        private void Apply(DDriveRuntimeBootstrap bootstrap)
        {
            if (bootstrap == null)
            {
                return;
            }

            // D-Drive の BGM の2つのチャンネル（起動役の子の BgmChannelA / BgmChannelB）。
            _channels.Clear();
            foreach (Transform child in bootstrap.transform)
            {
                if (child.name.StartsWith("BgmChannel") && child.TryGetComponent<AudioSource>(out var source))
                {
                    _channels.Add(source);
                }
            }

            foreach (var source in _channels)
            {
                var baseVolume = source.volume;
                if (_sources.TryGetValue(source, out var last) && Mathf.Abs(source.volume - last.written) < 0.0001f)
                {
                    // 前のフレームに自分が書いた値のまま → 元の音量は前と同じ。
                    baseVolume = last.baseVolume;
                }

                var written = baseVolume * _level;
                source.volume = written;
                _sources[source] = (baseVolume, written);
            }

            // 声が終わって元に戻りきったら、もう触らない（次の声までは D-Drive の音量のまま）。
            if (Voices.Count == 0 && Mathf.Approximately(_level, 1f))
            {
                _sources.Clear();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}
