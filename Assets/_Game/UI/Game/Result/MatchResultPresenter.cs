using MS2026.Fortress;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MS2026.UI.Game
{
    /// <summary>
    /// 試合が終わったら（<see cref="FortressMatch.Ended"/>）リザルト画面（UIスタジオの画面 <see cref="ResultScreenId"/>）を開き、
    /// 中身の値（result.* / player.N.resultKills など）を <see cref="ResultRules"/> の順番どおりに1つずつ画面へ書いていく（数字はその時に数え上がる）。
    /// 最後の段階になったら、だれかが握り続ける（キーボードなら A / Enter を押し続ける）か、<see cref="AutoSeconds"/> 秒たったら、全員でタイトルへ戻る。
    /// ・ロビーから来たとき: <see cref="GameSession.ReturnToTitleFromResult"/>（ホストが全員に「タイトルへ」を配る）
    /// ・ゲームのシーンだけで遊んでいるとき: タイトルのシーンを読み込む（ビルドの設定に無ければ、ゲームのシーンを読み直す）
    /// 起動時に自動で作られる（シーンに置く物は無い）。画面が無いとき（UIスタジオで作っていない）は、ログを出してタイトルへの移動だけ行う。
    /// 試合の決まり（<see cref="FortressMatchRules.newResultPresentation"/>）が ON の試合だけ、森＿ゲームクリアの新しい流れになる:
    /// 決着の演出（<see cref="GameOverIntro"/> / <see cref="ClearMatchIntro"/>）→ 新しいリザルト画面（<see cref="GameOverResultView"/>。画像が無ければ今までの画面）。
    /// </summary>
    [AddComponentMenu("")]
    public sealed class MatchResultPresenter : MonoBehaviour
    {
        public const string ResultScreenId = "Result";
        public const string HudScreenId = "Hud";
        public const float AutoSeconds = 60f;
        public const float HoldSeconds = 1.2f;
        public const float GripThreshold = 0.35f;

        private bool _showing;
        private bool _hasPendingBgm;
        private float _pendingBgmAt;
        private global::DDrive.Foundation.Identity.AssetId<global::DDrive.Runtime.Audio.BgmMarker> _pendingBgm;
        private bool _clear;
        private float _startedAt;
        private int _step;
        private float _hold;
        private bool _holdArmed;
        private bool _leaving;
        private MatchResult _result;
        private FortressMatchRules _rules;

        // 新しいリザルト（FortressMatchRules.newResultPresentation が ON の試合だけ。森＿ゲームクリアから取り込み）。
        private bool _useNew;
        private GameOverIntro _intro;
        private ClearMatchIntro _clearIntro;
        private GameOverResultView _gameOverView;
        private bool _shuttingDown;

        // 新しいリザルトの音（サウンドスタジオ。欄は FortressMatchRules）。前のフレームの時刻から今の時刻までに来た音を鳴らす。
        private readonly System.Collections.Generic.List<ResultCue> _cues = new System.Collections.Generic.List<ResultCue>();
        private float _introStartedAt;
        private float _introLast;
        private float _viewLast;
        private bool _wipePlayed;
        private bool _holdWasZero = true;

        /// <summary>
        /// その席（P1〜P4 = 0〜3）が選んだキャラの、キャラの並びでの番号（分からなければ -1）。キャラ選択の側が入れる
        /// （このアセンブリはキャラ選択を知らないので、ここで受け取る）。勝ったときの声 <see cref="FortressMatchRules.clearVoices"/> を選ぶのに使う。
        /// </summary>
        public static System.Func<int, int> ChosenCharacterIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("[UI] MatchResult");
            go.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<MatchResultPresenter>();
        }

        private void OnEnable()
        {
            FortressMatch.Ended += OnEnded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            GameSession.LeavingForTitle += HandleLeavingForTitle;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += HandleEditorPlayMode;
#endif
        }

        private void OnDisable()
        {
            FortressMatch.Ended -= OnEnded;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            GameSession.LeavingForTitle -= HandleLeavingForTitle;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= HandleEditorPlayMode;
#endif
            _showing = false;
            CancelIntro();
            CloseGameOverView();
        }

#if UNITY_EDITOR
        private void HandleEditorPlayMode(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) ShutdownPresentation();
        }
#endif

        private void OnApplicationQuit() => ShutdownPresentation();

        private void ShutdownPresentation()
        {
            _shuttingDown = true;
            _showing = false;
            _leaving = true;
            CancelIntro();
            CloseGameOverView();
            CoreBreakSlowMotion.EndDecisionSequence();
        }

        // 新しいリザルトのときだけ、シーンを出た・タイトルへ戻る瞬間にすぐ片づける（今までの画面は Update で片づける）。
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_useNew && mode == LoadSceneMode.Single && (_showing || _intro != null || _clearIntro != null)) Close();
        }

        private void HandleLeavingForTitle()
        {
            if (_useNew) Close();
        }

        private void OnEnded(MatchResult result)
        {
            if (_shuttingDown) return;
            CancelIntro();
            CloseGameOverView();
            _result = result;
            _rules = FindFirstObjectByType<FortressMatchRules>();
            _useNew = FortressMatch.NewResultPresentation;
            _clear = result.outcome == MatchOutcome.Clear;
            if (_rules != null)
            {
                var bgm = _clear ? _rules.clearBgm : _rules.gameOverBgm;
                _hasPendingBgm = false;
                var delay = _clear ? _rules.clearBgmDelaySeconds : _rules.gameOverBgmDelaySeconds;
                if (bgm.IsValid && delay > 0f)
                {
                    // 試合の BGM を止めて、決着の音（ゲームオーバーは残念、クリアはクリアの瞬間と泡）を聞かせてから BGM を流す。
                    if (global::DDrive.Runtime.Audio.Audio.IsBound) global::DDrive.Runtime.Audio.Audio.StopBgm(0.3f);
                    _pendingBgm = bgm;
                    _pendingBgmAt = Time.unscaledTime + delay;
                    _hasPendingBgm = true;
                }
                else if (bgm.IsValid)
                {
                    FortressAudioMix.PlayBgm(bgm);
                }
            }
            _startedAt = Time.unscaledTime;
            _step = ResultRules.StepNone;
            _hold = 0f;
            _holdArmed = false;
            _leaving = false;
            _showing = true;
            ClearValues();
            UiValues.Set(FortressUiKeys.ResultClear, _clear);
            UiValues.Set(FortressUiKeys.ResultReason, (int)result.reason);
            UiValues.Set(FortressUiKeys.ResultReachedWave, result.reachedWave);
            UiValues.Set(FortressUiKeys.ResultSubtitle, WaveHudLogic.ResultSubtitle(result.reason, result.reachedWave, result.waveCount));

            if (!_useNew)
            {
                // 今までどおり: UIスタジオのリザルト画面をすぐ開く。
                var root = UiRoot.Active;
                if (root == null || !root.Open(ResultScreenId))
                {
                    Debug.LogWarning($"[Result] リザルト画面「{ResultScreenId}」がありません。UIスタジオの「はじめに」の「リザルト画面を作る」で作ってください（今回はそのまま進みます）。");
                }

                return;
            }

            // 新しいリザルト: 決着の演出のあとで OpenResult。
            if (!_clear)
            {
                _showing = false;
                UiRoot.Active?.Close(HudScreenId);
                _intro = GameOverIntro.Begin(transform, OpenResult, result.coreHealth01 <= 0f);
                StartIntroCues();
                return;
            }
            _showing = false;
            UiRoot.Active?.Close(HudScreenId);
            _clearIntro = ClearMatchIntro.Begin(transform, result, OpenResult);
            StartIntroCues();
        }

        private void OpenResult()
        {
            if (_shuttingDown || !isActiveAndEnabled || !FortressMatch.InMatch || !FortressMatch.HasEnded) return;
            _startedAt = Time.unscaledTime;
            _showing = true;
            _viewLast = -0.001f;
            _holdWasZero = true;
            if (!_clear)
            {
                Cue(_rules != null ? _rules.onGameOverReveal : null);
            }

            var root = UiRoot.Active;
            var finalCore = _clear && _clearIntro != null ? _clearIntro.ReleaseCorePortrait() : null;
            _gameOverView = GameOverResultView.Create(transform, _result, Brightness(), finalCore);
            if (_gameOverView == null && finalCore != null)
            {
                finalCore.Release();
                Destroy(finalCore);
            }
            if (_gameOverView != null)
            {
                root?.Close(HudScreenId);
                return;
            }
            if (root == null || !root.Open(ResultScreenId))
            {
                Debug.LogWarning($"[Result] リザルト画面「{ResultScreenId}」がありません。UIスタジオの「はじめに」の「リザルト画面を作る」で作ってください（今回はそのまま進みます）。");
            }
        }

        // 決着から少し遅らせて流す BGM（ゲームオーバー）。試合を出たら流さない。
        private void TickPendingBgm()
        {
            if (!_hasPendingBgm) return;
            if (!FortressMatch.InMatch || !FortressMatch.HasEnded)
            {
                _hasPendingBgm = false;
                return;
            }
            if (Time.unscaledTime < _pendingBgmAt) return;
            _hasPendingBgm = false;
            FortressAudioMix.PlayBgm(_pendingBgm);
        }

        private void Update()
        {
            TickPendingBgm();
            if (!_showing)
            {
                if ((_intro != null || _clearIntro != null) && (!FortressMatch.HasEnded || !FortressMatch.InMatch)) CancelIntro();
                TickIntroCues();
                return;
            }

            // 新しい試合が始まった（リザルトの途中で全員がロビーに戻された など）、またはゲームのシーンを出た → 片づける。
            // 出た後も残すと、ほかのPCの合図でタイトルへ戻ったPCで「60秒たった／握り続けた」がタイトル・キャラ選択でも数えられ、
            // 次のキャラ選択で READY のために握ったときなどに、もう一度「全員でタイトルへ」を出してしまう（2026-10-14 実機で発生）。
            if (!FortressMatch.HasEnded || !FortressMatch.InMatch)
            {
                Close();
                return;
            }

            var elapsed = Time.unscaledTime - _startedAt;
            var sharedView = _gameOverView != null;
            var step = sharedView
                ? ResultRules.NewStepAt(elapsed + (_clear ? ResultRules.ClearResultEntryTime : 0f))
                : ResultRules.StepAt(_clear, elapsed);
            while (_step < step)
            {
                _step++;
                Reveal(_step);
            }

            var panelAt = sharedView ? (_clear ? 0f : ResultRules.NewGameOverPanelTime) : ResultRules.PanelTime(_clear);
            var autoLeft = Mathf.Max(0f, AutoSeconds - Mathf.Max(0f, elapsed - panelAt));
            UiValues.Set(FortressUiKeys.ResultAutoSeconds, Mathf.Ceil(autoLeft));
            _gameOverView?.Render(elapsed, _hold, autoLeft);
            if (sharedView)
            {
                TickViewCues(elapsed);
            }
            if (_step < ResultRules.StepNext)
            {
                return;
            }

            TickHold();
            if (_hold > 0f && _holdWasZero && _useNew)
            {
                Cue(_rules != null ? _rules.onHoldStart : null);
            }

            _holdWasZero = _hold <= 0f;
            if (_hold >= 1f || autoLeft <= 0f)
            {
                GoNext();
            }
        }

        // 段階ごとに、その段階の値を画面へ書く（書いた瞬間に数字が数え上がり、出てくる動きが始まる）。
        private void Reveal(int step)
        {
            UiValues.Set(FortressUiKeys.ResultStep, step);
            switch (step)
            {
                case ResultRules.StepPanel:
                    OldCue(_rules != null ? _rules.onResultShown : null);
                    UiRoot.Active?.Close(HudScreenId);
                    PublishCoreColors();
                    UiValues.Set(FortressUiKeys.ResultTotalKills, _result.totalKills);
                    OldCue(_rules != null ? _rules.onCountUp : null);
                    for (var p = 0; p < EnemyKillCounter.PlayerCount; p++)
                    {
                        UiValues.Set(FortressUiKeys.PlayerInResult(p), IsInResult(p));
                    }

                    break;
                case ResultRules.StepDurability:
                    UiValues.Set(FortressUiKeys.ResultDurability01, _result.coreHealth01);
                    OldCue(_rules != null ? _rules.onCountUp : null);
                    break;
                case ResultRules.StepBrightness:
                    UiValues.Set(FortressUiKeys.ResultBrightness01, Brightness());
                    OldCue(_rules != null ? _rules.onCountUp : null);
                    break;
                case ResultRules.StepPlayers:
                    OldCue(_rules != null ? _rules.onCountUp : null);
                    for (var p = 0; p < EnemyKillCounter.PlayerCount; p++)
                    {
                        UiValues.Set(FortressUiKeys.PlayerResultKills(p), Get(_result.kills, p));
                    }

                    break;
                case ResultRules.StepCombos:
                    OldCue(_rules != null ? _rules.onMaxCombo : null);
                    var mvp = _result.Mvp;
                    for (var p = 0; p < EnemyKillCounter.PlayerCount; p++)
                    {
                        UiValues.Set(FortressUiKeys.PlayerMaxCombo(p), Get(_result.maxCombos, p));
                        UiValues.Set(FortressUiKeys.PlayerIsMvp(p), p == mvp);
                    }

                    break;
                case ResultRules.StepRank:
                    var rank = ResultRules.Rank(_result.coreHealth01);
                    UiValues.Set(FortressUiKeys.ResultRank, rank);
                    UiValues.Set(FortressUiKeys.ResultRankColor, ResultRules.RankColor(rank));
                    UiValues.Set(FortressUiKeys.ResultRankComment, ResultRules.RankComment(rank));
                    break;
            }
        }

        private void StartIntroCues()
        {
            // クリアの演出は途中から始まることがある（ボスのとどめの後）。音の時刻を演出に合わせる。
            _introStartedAt = _clearIntro != null ? _clearIntro.StartedAt : Time.unscaledTime;
            _introLast = Time.unscaledTime - _introStartedAt - 0.001f;
            _wipePlayed = false;
        }

        // 決着の演出の間の音（クリアは時間表、ゲームオーバーは紫の画面切り替え）。
        private void TickIntroCues()
        {
            var now = Time.unscaledTime - _introStartedAt;
            if (_clearIntro != null)
            {
                _cues.Clear();
                ResultSoundTimeline.ClearIntroCues(_introLast, now, _cues);
                PlayCues();
            }
            else if (_intro != null && !_wipePlayed && now >= GameOverIntro.DecisionSeconds)
            {
                _wipePlayed = true;
                Cue(_rules != null ? _rules.onGameOverWipe : null);
            }

            _introLast = now;
        }

        // 共通のリザルト画面の音（バナー・ゲージ・コアのすべり・順位の札・握って次へ）。
        private void TickViewCues(float elapsed)
        {
            _cues.Clear();
            ResultSoundTimeline.ViewCues(_clear, _gameOverView != null ? _gameOverView.RowCount : 0, _viewLast, elapsed, _cues);
            _viewLast = elapsed;
            PlayCues();
        }

        private void PlayCues()
        {
            foreach (var cue in _cues)
            {
                Cue(EffectOf(cue));
                if (cue == ResultCue.ClearTitle)
                {
                    Cue(ClearVoice());
                }
            }
        }

        // このPCの人が選んだキャラの、勝ったときの声（無ければ null）。
        private FortressEffect ClearVoice()
        {
            var voices = _rules != null ? _rules.clearVoices : null;
            var character = ChosenCharacterIndex != null ? ChosenCharacterIndex(LocalPlayer()) : -1;
            return voices != null && character >= 0 && character < voices.Length ? voices[character] : null;
        }

        // このPCのプレイヤー番号（ネット対戦でないときは見ている視点、それも無ければ P1）。
        private static int LocalPlayer()
        {
            var bootstrap = MS2026.Fortress.Net.FortressNetworkBootstrap.Instance;
            if (bootstrap != null && bootstrap.LocalPlayerIndex >= 0)
            {
                return bootstrap.LocalPlayerIndex;
            }

            var rig = MS2026.Fortress.Cameras.FortressCameraRig.Active;
            return rig != null && MS2026.Fortress.Cameras.ViewerIndex.IsPlayer(rig.CurrentViewer) ? rig.CurrentViewer : 0;
        }

        private FortressEffect EffectOf(ResultCue cue)
        {
            if (_rules == null)
            {
                return null;
            }

            switch (cue)
            {
                case ResultCue.ClearFoamStart: return _rules.onClearFoamStart;
                case ResultCue.ClearCovered: return _rules.onClearCovered;
                case ResultCue.ClearTitle: return _rules.onClearTitle;
                case ResultCue.ClearNoise: return _rules.onClearNoise;
                case ResultCue.ResultBanner: return _rules.onResultBanner;
                case ResultCue.GaugeDrain: return _rules.onGaugeDrain;
                case ResultCue.CoreSlide: return _rules.onCoreSlide;
                case ResultCue.RankReveal: return _rules.onRankReveal;
                case ResultCue.TopRankReveal:
                    return _rules.onTopRankReveal != null && !_rules.onTopRankReveal.IsEmpty ? _rules.onTopRankReveal : _rules.onRankReveal;
                case ResultCue.NextReady: return _rules.onNextReady;
                default: return null;
            }
        }

        /// <summary>結果画面の効果音を鳴らす（欄は試合の決まり FortressMatchRules にある。このPCで鳴らす）。</summary>
        private static void Cue(FortressEffect effect)
        {
            FortressEffectPlayer.PlaySound(effect, Vector3.zero);
        }

        // 古いリザルト用の音（新しいリザルトは段階を飛ばすので、これらが一度に鳴ってしまう。新しいリザルトでは鳴らさない）。
        private void OldCue(FortressEffect effect)
        {
            if (!_useNew)
            {
                Cue(effect);
            }
        }

        private bool IsInResult(int player)
        {
            UiValues.TryGet(FortressUiKeys.PlayerConnected(player), out var connected);
            return connected.AsBool || Get(_result.kills, player) > 0;
        }

        private static int Get(int[] values, int index) => values != null && index >= 0 && index < values.Length ? values[index] : 0;

        private void PublishCoreColors()
        {
            var dirt = FindFirstObjectByType<CoreDirtVisual>();
            var before = dirt != null ? dirt.CleanColor : new Color(0.75f, 0.95f, 1f);
            var after = dirt != null ? dirt.ColorAt(_result.coreHealth01) : Color.Lerp(new Color(0.3f, 0.22f, 0.18f), before, _result.coreHealth01);
            UiValues.Set(FortressUiKeys.ResultCoreColorBefore, before);
            UiValues.Set(FortressUiKeys.ResultCoreColorAfter, after);
        }

        // 輝き = 汚れの少なさ（コアの見た目の色の変わり方と同じ計算）。
        private float Brightness()
        {
            var dirt = FindFirstObjectByType<CoreDirtVisual>();
            return dirt != null ? 1f - dirt.DirtAt(_result.coreHealth01) : _result.coreHealth01;
        }

        // ───────── 次へ（握り続ける） ─────────

        private void TickHold()
        {
            var pressed = GripPressed() || KeyPressed();
            // 最後の段階になったときに握っていたら、一度ゆるめるまで数えない（試合中の握りのまま進まないように）。
            if (!_holdArmed)
            {
                _holdArmed = !pressed;
                _hold = 0f;
            }
            else if (pressed)
            {
                _hold += Time.unscaledDeltaTime / HoldSeconds;
            }
            else
            {
                _hold = Mathf.Max(0f, _hold - Time.unscaledDeltaTime * 2f / HoldSeconds);
            }

            UiValues.Set(FortressUiKeys.ResultNextHold01, Mathf.Clamp01(_hold));
        }

        private static bool GripPressed()
        {
            var provider = MS2026.GripInputBridge.GripInputBridge.Provider;
            if (provider == null)
            {
                return false;
            }

            for (var p = 0; p < 4; p++)
            {
                if (provider.GetGripValue(p) >= GripThreshold)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool KeyPressed()
        {
            var keyboard = Keyboard.current;
            // キーボードはスペースにそろえた（2026-12-16）。
            return keyboard != null && keyboard.spaceKey.isPressed;
        }

        private void GoNext()
        {
            if (_leaving)
            {
                return;
            }

            _leaving = true;
            Cue(_rules != null ? _rules.onReturnToTitle : null);
            if (_useNew)
            {
                Close();
            }

            var session = GameSession.Active;
            if (session != null)
            {
                session.ReturnToTitleFromResult();
                return;
            }

            // ゲームのシーンだけで遊んでいるとき。
            Close();
            var title = session != null ? session.titleSceneName : "Title";
            if (Application.CanStreamedLevelBeLoaded(title))
            {
                SceneManager.LoadScene(title);
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void Close()
        {
            _showing = false;
            CancelIntro();
            CloseGameOverView();
            UiRoot.Active?.Close(ResultScreenId);
            ClearValues();
        }

        private void CancelIntro()
        {
            if (_clearIntro != null)
            {
                _clearIntro.Cancel();
                _clearIntro.gameObject.SetActive(false);
                Destroy(_clearIntro.gameObject);
                _clearIntro = null;
            }
            if (_intro == null) return;
            _intro.Cancel();
            _intro.gameObject.SetActive(false);
            Destroy(_intro.gameObject);
            _intro = null;
        }

        private void CloseGameOverView()
        {
            if (_gameOverView == null) return;
            _gameOverView.gameObject.SetActive(false);
            Destroy(_gameOverView.gameObject);
            _gameOverView = null;
        }

        private static void ClearValues()
        {
            UiValues.Set(FortressUiKeys.ResultStep, ResultRules.StepNone);
            UiValues.Set(FortressUiKeys.ResultDurability01, 0f);
            UiValues.Set(FortressUiKeys.ResultBrightness01, 0f);
            UiValues.Set(FortressUiKeys.ResultTotalKills, 0);
            UiValues.Set(FortressUiKeys.ResultRank, string.Empty);
            UiValues.Set(FortressUiKeys.ResultRankComment, string.Empty);
            UiValues.Set(FortressUiKeys.ResultNextHold01, 0f);
            for (var p = 0; p < EnemyKillCounter.PlayerCount; p++)
            {
                UiValues.Set(FortressUiKeys.PlayerResultKills(p), 0);
                UiValues.Set(FortressUiKeys.PlayerMaxCombo(p), 0);
                UiValues.Set(FortressUiKeys.PlayerIsMvp(p), false);
            }
        }
    }
}
