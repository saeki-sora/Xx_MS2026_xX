using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MS2026.HowToPlay
{
    // 練習のシーン（本物の砲台・敵・スマッシュボール・スキル）を、キャラ選択の上に重ねて読み込む（2026-11-13）。
    // ・各PCが自分で読み込む・外す。通信中でも、通信経由では読み込まない（2026-12-03、ユーザー依頼「各プレイヤーがそれぞれ一人でチュートリアル」）。
    //   シーンの中の同期の部品（[Fortress] NetSync）は通信で出していないので動かず、砲台・泡・敵・スキルはこのPCの中だけで動く。
    //   ほかの人と分け合うのは、課題の進み（だれが終わったか・全員終わったらゲームへ）だけ（GameSession が PracticeBoard で配る）。
    // ・係（PracticeSceneDriver）が現れたら、練習の様子と自分の席を渡す
    // ・練習が終わったら（全員できた・時間切れ）、すぐ外す（ゲームのシーンと重ならないように）。画面が消えたときにも外す
    // 読み込んでいる間・外した後は、フィールドの枠を紺の板で覆う。
    public sealed partial class PracticeScreen
    {
        private bool _sceneMode;
        private string _sceneName;
        private bool _sceneUnloadRequested;
        private AsyncOperation _sceneLoad;
        private PracticeSceneDriver _boundDriver;
        private Image _holeCover;
        private Text _holeText;

        private void BeginScene(string sceneName)
        {
            _sceneMode = true;
            _sceneName = sceneName;

            // 前の練習の残り（中止された直後など）。外してから読み直す。同じ名前のシーンが2つ以上あっても全部外す（2026-12-17）。
            foreach (var leftover in LoadedPracticeScenes())
            {
                SceneManager.UnloadSceneAsync(leftover);
            }

            _sceneLoad = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (_sceneLoad == null)
            {
                Debug.LogWarning($"[HowToPlay] 練習のシーン「{sceneName}」を読み込めませんでした。ビルドの一覧に入っているか確かめてください。");
            }
        }

        private void TickScene()
        {
            if (!_sceneMode)
            {
                return;
            }

            var driver = PracticeSceneDriver.Current;
            if (!_sceneUnloadRequested)
            {
                RemoveExtraPracticeScenes(driver);
            }

            if (driver != null && driver != _boundDriver && !_sceneUnloadRequested)
            {
                _boundDriver = driver;
                driver.Bind(_board, _local);
            }

            // 練習が終わったら、すぐ外す（Host がゲームを読み込む前に）。
            if (_board.finished)
            {
                UnloadScene();
            }

            if (_holeCover != null)
            {
                var visible = !_sceneUnloadRequested && driver != null && driver.ViewCamera != null;
                var a = Mathf.MoveTowards(_holeCover.color.a, visible ? 0f : 1f, Time.unscaledDeltaTime * 4f);
                _holeCover.color = new Color(_holeCover.color.r, _holeCover.color.g, _holeCover.color.b, a);
                _holeText.enabled = a > 0.5f && !_sceneUnloadRequested;
            }
        }

        // 読み込み終わっている、練習のシーン（同じ名前の物すべて。外している途中の物は入らない）。
        private System.Collections.Generic.List<Scene> LoadedPracticeScenes()
        {
            var list = new System.Collections.Generic.List<Scene>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.name == _sceneName)
                {
                    list.Add(scene);
                }
            }

            return list;
        }

        /// <summary>
        /// 念のため: 練習のシーンが2つ以上読み込まれていたら、今の係（<see cref="PracticeSceneDriver.Current"/>）のいる1つだけ残して外す（2026-12-17）。
        /// 2つあると、どちらの係も自分の砲台をこのPCの握力で動かし、自分の砲台が2台重なって2本撃つ。
        /// スキルの「使える・使っている」と「使った回数」を別々のシーンで見てしまい、スキルの研修も終わらなかった。
        /// （原因だった「途中から入った人に通信で研修のシーンが届く」は GameSession が止めている。これはそれでも重なったときの守り）
        /// </summary>
        private void RemoveExtraPracticeScenes(PracticeSceneDriver keep)
        {
            var count = 0;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.name == _sceneName)
                {
                    count++;
                }
            }

            if (count < 2 || keep == null || !keep.gameObject.scene.isLoaded)
            {
                return;
            }

            var keepHandle = keep.gameObject.scene.handle;
            foreach (var scene in LoadedPracticeScenes())
            {
                if (scene.handle != keepHandle)
                {
                    Debug.LogWarning($"[HowToPlay] 練習のシーン「{_sceneName}」が2つ読み込まれていたので、1つ外します。");
                    SceneManager.UnloadSceneAsync(scene);
                }
            }
        }

        private void UnloadScene()
        {
            if (_sceneUnloadRequested)
            {
                return;
            }

            _sceneUnloadRequested = true;
            RestoreCamera();
            var scene = SceneManager.GetSceneByName(_sceneName);
            if (scene.isLoaded)
            {
                SceneManager.UnloadSceneAsync(scene);
            }
            else if (_sceneLoad != null && !_sceneLoad.isDone)
            {
                // まだ読み込み中。読み終わったらすぐ外す。
                var name = _sceneName;
                _sceneLoad.completed += _ => SceneManager.UnloadSceneAsync(name);
            }
        }

        private void EndScene()
        {
            if (!_sceneMode)
            {
                return;
            }

            UnloadScene();
        }
    }
}
