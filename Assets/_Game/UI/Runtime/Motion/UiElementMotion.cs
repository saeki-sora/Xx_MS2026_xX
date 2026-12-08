using System;
using System.Collections.Generic;
using DDrive.Foundation.Handle;
using DDrive.Runtime.Ui;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MS2026.UI
{
    /// <summary>
    /// 画面の部品に「きっかけ → 動き（＋効果音）」を付ける。例: 出たとき=ポンと出る、押したとき=ぷにっと縮む、
    /// 値が減ったとき=ブルッと震える。動きは D-Drive の UI の動きなので、種類や長さはいつでも差し替えられる。
    /// 画面（UiScreen）の出る／消えるに合わせて、子の部品の「出たとき／消えるとき」も自動で再生される。
    /// </summary>
    [AddComponentMenu("UI Studio/動き (UiElementMotion)")]
    [DisallowMultipleComponent]
    public sealed class UiElementMotion : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerDownHandler, ISelectHandler, ISubmitHandler
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("いつ動くか。")]
            public UiMotionTrigger trigger = UiMotionTrigger.OnShow;

            [Tooltip("「名前で呼んだとき」の名前。")]
            public string name;

            [Tooltip("「値が増えた／減ったとき」に見る値の名前。")]
            [UiValueKey]
            public string valueKey;

            [Tooltip("動かす部品（空ならこの部品）。")]
            public RectTransform target;

            public UiMotion motion = new UiMotion();
        }

        private struct Pending
        {
            public Entry Entry;
            public double StartAt;
        }

        public List<Entry> entries = new List<Entry>();

        private readonly List<Pending> _pending = new List<Pending>();
        private readonly List<Handle<UiTweenMarker>> _running = new List<Handle<UiTweenMarker>>();
        private readonly List<Handle<UiTweenMarker>> _loops = new List<Handle<UiTweenMarker>>();
        private readonly List<IDisposable> _valueSubscriptions = new List<IDisposable>();
        private readonly Dictionary<string, float> _lastValues = new Dictionary<string, float>();
        private Action _onHideComplete;
        private bool _waitingHide;

        /// <summary>このきっかけの動きが1つでもあるか。</summary>
        public bool Has(UiMotionTrigger trigger)
        {
            foreach (var entry in entries)
            {
                if (entry != null && entry.trigger == trigger && !entry.motion.IsEmpty)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>きっかけの動きを再生する。onComplete はその動きが全部終わったとき（無ければすぐ）呼ばれる。</summary>
        public void Play(UiMotionTrigger trigger, Action onComplete = null)
        {
            if (trigger == UiMotionTrigger.OnShow && _waitingHide)
            {
                // 消えている途中でまた出す: 消え終わりの知らせ（UiBindVisible なら「透明にする」）は取り消す。
                _waitingHide = false;
                _onHideComplete = null;
            }

            var any = false;
            foreach (var entry in entries)
            {
                if (entry != null && entry.trigger == trigger && !entry.motion.IsEmpty)
                {
                    Schedule(entry);
                    any = true;
                }
            }

            if (trigger == UiMotionTrigger.OnHide)
            {
                StopLoops();
                if (any && UiMotionPlayers.Current.CanPlay)
                {
                    _onHideComplete = onComplete;
                    _waitingHide = true;
                    return;
                }
            }

            if (trigger == UiMotionTrigger.OnShow)
            {
                StartLoops();
            }

            onComplete?.Invoke();
        }

        /// <summary>名前で呼ぶ（「名前で呼んだとき」の動き）。ボタンの OnClick などから使える。</summary>
        public void PlayNamed(string motionName)
        {
            foreach (var entry in entries)
            {
                if (entry != null && entry.trigger == UiMotionTrigger.Manual && entry.name == motionName && !entry.motion.IsEmpty)
                {
                    Schedule(entry);
                }
            }
        }

        /// <summary>再生中の動きが残っているか（消える動きの待ち合わせに使う）。</summary>
        public bool IsBusy => _pending.Count > 0 || _running.Count > 0;

        public void OnPointerClick(PointerEventData eventData) => Play(UiMotionTrigger.OnClick);
        public void OnSubmit(BaseEventData eventData) => Play(UiMotionTrigger.OnClick);
        public void OnPointerEnter(PointerEventData eventData) => Play(UiMotionTrigger.OnHover);
        public void OnSelect(BaseEventData eventData) => Play(UiMotionTrigger.OnHover);
        public void OnPointerDown(PointerEventData eventData) => Play(UiMotionTrigger.OnPress);

        private void OnEnable()
        {
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.valueKey) ||
                    (entry.trigger != UiMotionTrigger.OnValueUp && entry.trigger != UiMotionTrigger.OnValueDown))
                {
                    continue;
                }

                var key = entry.valueKey;
                _lastValues.Remove(key);
                _valueSubscriptions.Add(UiValues.Subscribe(key, value => OnValue(key, value)));
            }

            if (GetComponentInParent<UiScreen>(true) == null)
            {
                StartLoops();
            }
        }

        private void OnDisable()
        {
            foreach (var subscription in _valueSubscriptions)
            {
                subscription?.Dispose();
            }

            _valueSubscriptions.Clear();
            _pending.Clear();
            StopLoops();
            FinishHideWait();
        }

        private void Update()
        {
            var player = UiMotionPlayers.Current;
            var now = Time.unscaledTimeAsDouble;
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].StartAt <= now)
                {
                    var entry = _pending[i].Entry;
                    _pending.RemoveAt(i);
                    Launch(entry, player);
                }
            }

            for (var i = _running.Count - 1; i >= 0; i--)
            {
                if (!player.IsPlaying(_running[i]))
                {
                    _running.RemoveAt(i);
                }
            }

            if (_waitingHide && !IsBusy)
            {
                FinishHideWait();
            }
        }

        private void Schedule(Entry entry)
        {
            if (!UiMotionPlayers.Current.CanPlay)
            {
                return;
            }

            if (entry.motion.delay <= 0f)
            {
                Launch(entry, UiMotionPlayers.Current);
                return;
            }

            _pending.Add(new Pending { Entry = entry, StartAt = Time.unscaledTimeAsDouble + entry.motion.delay });
        }

        private void Launch(Entry entry, IUiMotionPlayer player)
        {
            var target = entry.target != null ? entry.target : transform as RectTransform;
            if (target == null)
            {
                return;
            }

            var showHide = IsShowHide(entry.trigger) && Application.isPlaying;
            if (showHide)
            {
                // 前の出る／消える動きが途中なら止め、動き出す前の形に戻してから始める（UiRestPose の説明）。
                StopShowHide(target, player);
                RestPoseOf(target).Apply(target);
            }

            var handle = player.Play(entry.motion, target);
            (entry.trigger == UiMotionTrigger.Loop ? _loops : _running).Add(handle);
            if (showHide)
            {
                _showHideHandles.Add((target, handle));
            }
        }

        private readonly List<(RectTransform target, Handle<UiTweenMarker> handle)> _showHideHandles = new List<(RectTransform, Handle<UiTweenMarker>)>();
        private readonly Dictionary<RectTransform, UiRestPose> _showHideRest = new Dictionary<RectTransform, UiRestPose>();

        private static bool IsShowHide(UiMotionTrigger trigger) => trigger == UiMotionTrigger.OnShow || trigger == UiMotionTrigger.OnHide;

        // 最初に出る／消える動きを流す前の形を、その部品の「元の形」として覚える。
        private UiRestPose RestPoseOf(RectTransform target)
        {
            if (!_showHideRest.TryGetValue(target, out var rest))
            {
                rest = UiRestPose.Capture(target);
                _showHideRest[target] = rest;
            }

            return rest;
        }

        private void StopShowHide(RectTransform target, IUiMotionPlayer player)
        {
            for (var i = _showHideHandles.Count - 1; i >= 0; i--)
            {
                var (t, handle) = _showHideHandles[i];
                if (t == target || !player.IsPlaying(handle))
                {
                    if (t == target)
                    {
                        player.Stop(handle, false);
                    }

                    _showHideHandles.RemoveAt(i);
                }
            }
        }

        // 消え終わったら元の形に戻しておく（透明なので見た目は変わらない。次に出すときも元の大きさから始まる）。
        private void RestoreShowHidePoses()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            foreach (var pair in _showHideRest)
            {
                if (pair.Key != null)
                {
                    pair.Value.Apply(pair.Key);
                }
            }
        }

        private void StartLoops()
        {
            StopLoops();
            foreach (var entry in entries)
            {
                if (entry != null && entry.trigger == UiMotionTrigger.Loop && !entry.motion.IsEmpty)
                {
                    Schedule(entry);
                }
            }
        }

        private void StopLoops()
        {
            var player = UiMotionPlayers.Current;
            foreach (var handle in _loops)
            {
                player.Stop(handle, true);
            }

            _loops.Clear();
        }

        private void OnValue(string key, UiValue value)
        {
            var number = value.AsNumber;
            if (_lastValues.TryGetValue(key, out var last) && Application.isPlaying)
            {
                var trigger = number > last ? UiMotionTrigger.OnValueUp : number < last ? UiMotionTrigger.OnValueDown : (UiMotionTrigger?)null;
                if (trigger != null)
                {
                    foreach (var entry in entries)
                    {
                        if (entry != null && entry.trigger == trigger && entry.valueKey == key && !entry.motion.IsEmpty)
                        {
                            RestartValueMotion(entry);
                        }
                    }
                }
            }

            _lastValues[key] = number;
        }

        // 値が続けて変わると（撃破数など）、前の動きが終わる前に次の動きが始まる。そのまま重ねると、前の動きで大きくなった・ずれた形を
        // 「元の形」として次が始まり、どんどん大きくなってしまう（2026-10-13、撃破数の札が画面いっぱいに広がった）。
        // そこで、同じ動きが再生中なら止めて、動き出す前の形（大きさ・回転・位置）に戻してから始め直す。
        private readonly Dictionary<Entry, Handle<UiTweenMarker>> _valueHandles = new Dictionary<Entry, Handle<UiTweenMarker>>();
        private readonly Dictionary<RectTransform, (Vector3 scale, Vector3 euler, Vector2 position)> _restPoses = new Dictionary<RectTransform, (Vector3, Vector3, Vector2)>();

        private void RestartValueMotion(Entry entry)
        {
            var player = UiMotionPlayers.Current;
            if (!player.CanPlay)
            {
                return;
            }

            var target = entry.target != null ? entry.target : transform as RectTransform;
            if (target == null)
            {
                return;
            }

            var busy = false;
            foreach (var pair in _valueHandles)
            {
                if ((pair.Key.target != null ? pair.Key.target : transform as RectTransform) == target && player.IsPlaying(pair.Value))
                {
                    busy = true;
                }
            }

            if (!busy)
            {
                _restPoses[target] = (target.localScale, target.localEulerAngles, target.anchoredPosition);
            }

            if (_valueHandles.TryGetValue(entry, out var running) && player.IsPlaying(running))
            {
                player.Stop(running, true);
            }

            if (_restPoses.TryGetValue(target, out var rest))
            {
                target.localScale = rest.scale;
                target.localEulerAngles = rest.euler;
                target.anchoredPosition = rest.position;
            }

            if (entry.motion.delay > 0f)
            {
                Schedule(entry);
                return;
            }

            var handle = player.Play(entry.motion, target);
            _running.Add(handle);
            _valueHandles[entry] = handle;
        }

        private void FinishHideWait()
        {
            if (!_waitingHide)
            {
                return;
            }

            _waitingHide = false;
            RestoreShowHidePoses();
            var callback = _onHideComplete;
            _onHideComplete = null;
            callback?.Invoke();
        }
    }
}
