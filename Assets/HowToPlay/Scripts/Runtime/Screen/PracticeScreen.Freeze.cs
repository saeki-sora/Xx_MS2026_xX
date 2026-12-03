using MS2026.Fortress;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.HowToPlay
{
    // 説明の吹き出しが出ている間、自分の画面のフィールドを「止まった絵」にする（このPCだけの時止め・2026-12-03）。
    // 練習のシーンは4人で同じ物を動かしているので、本当に時を止めると全員が止まってしまう。そこで、自分の画面だけ
    // 練習のカメラの1枚を撮って枠に貼り、カメラを休ませる。ほかの人の砲台・レーザーはその間も動いているが、自分には見えない
    // （前は「ストップ中」なのに、ほかの人のレーザーが出続けて見えていた）。自分の砲台とばい菌は PracticeSceneDriver が本当に止めるので、
    // 吹き出しを閉じると、止めた所からそのまま続く（ほかの人の砲台だけ、少し先の場所に動いて見える）。
    // 撮るのは、自分の砲台がビームを出し終わってから（握ったまま説明が出ても、止まった絵にビームが残らないように）。
    // 絵で描いたフィールド（練習のシーンを使わないとき）では使わない。
    public sealed partial class PracticeScreen
    {
        private enum FreezeState
        {
            Live,      // ふつう（カメラが動いている）
            Waiting,   // 自分のビームが消えるのを待っている
            Capturing, // このフレーム、カメラが絵を撮っている
            Frozen     // 止まった絵を出している（カメラは休み）
        }

        private const int FreezeCalmFrames = 3;     // ビームが出ていないフレームがこれだけ続いたら撮る
        private const float FreezeMaxWait = 0.4f;   // これ以上は待たずに撮る

        private FreezeState _freeze;
        private RawImage _freezeImage;
        private RenderTexture _freezeTexture;
        private Camera _freezeCamera;
        private bool _freezeDisabledCamera;
        private int _freezeCalm;
        private float _freezeWaitAt;

        private void TickFreeze()
        {
            var cam = _realField && _sceneMode ? ViewCam : null;
            var want = cam != null && _explaining != null && !_board.finished && !_sceneUnloadRequested && _viewHole != null;
            if (!want || (_freezeCamera != null && cam != _freezeCamera))
            {
                Unfreeze();
                return;
            }

            switch (_freeze)
            {
                case FreezeState.Live:
                    _freeze = FreezeState.Waiting;
                    _freezeCalm = 0;
                    _freezeWaitAt = _time;
                    break;
                case FreezeState.Waiting:
                {
                    var driver = PracticeSceneDriver.Current;
                    var turret = driver != null ? driver.LocalTurret : null;
                    var firing = turret != null && (turret.State == TurretState.Charging || turret.State == TurretState.Firing);
                    _freezeCalm = firing ? 0 : _freezeCalm + 1;
                    if (_freezeCalm >= FreezeCalmFrames || _time - _freezeWaitAt > FreezeMaxWait)
                    {
                        BeginCapture(cam);
                    }

                    break;
                }

                case FreezeState.Capturing:
                    // 前のフレームで絵を撮り終えた。カメラは画面へ戻して休ませる（枠の大きさは ApplyCameraRect が戻す）。
                    cam.targetTexture = null;
                    if (cam.enabled)
                    {
                        cam.enabled = false;
                        _freezeDisabledCamera = true;
                    }

                    _freeze = FreezeState.Frozen;
                    FortressEffectPlayer.PlaySound(_settings.onFreeze, Vector3.zero, _local);
                    break;
            }
        }

        /// <summary>このフレーム、練習のカメラが枠の大きさの絵に撮る（撮った絵は、同じフレームのうちに枠に出る）。</summary>
        private void BeginCapture(Camera cam)
        {
            var corners = new Vector3[4];
            _viewHole.GetWorldCorners(corners);
            var w = Mathf.Clamp(Mathf.RoundToInt(corners[2].x - corners[0].x), 16, 4096);
            var h = Mathf.Clamp(Mathf.RoundToInt(corners[2].y - corners[0].y), 16, 4096);
            if (_freezeTexture == null || _freezeTexture.width != w || _freezeTexture.height != h)
            {
                ReleaseFreezeTexture();
                _freezeTexture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "[HowToPlay] Freeze Frame",
                    hideFlags = HideFlags.DontSave
                };
            }

            if (_freezeImage == null)
            {
                _freezeImage = Raw("Freeze Frame", _field, _freezeTexture, Vector2.zero, new Vector2(FieldW, FieldH));
                _freezeImage.transform.SetAsFirstSibling(); // 枠の中の文字・泡の目印より下、カメラの絵より上
            }

            _freezeImage.texture = _freezeTexture;
            _freezeImage.enabled = true;
            _freezeCamera = cam;
            cam.targetTexture = _freezeTexture;
            _freeze = FreezeState.Capturing;
        }

        /// <summary>止まった絵をやめて、カメラを動かし直す。</summary>
        private void Unfreeze()
        {
            if (_freezeCamera != null)
            {
                if (_freezeCamera.targetTexture == _freezeTexture)
                {
                    _freezeCamera.targetTexture = null;
                }

                if (_freezeDisabledCamera)
                {
                    _freezeCamera.enabled = true;
                }
            }

            _freezeCamera = null;
            _freezeDisabledCamera = false;
            if (_freezeImage != null)
            {
                _freezeImage.enabled = false;
            }

            if (_freeze == FreezeState.Frozen)
            {
                FortressEffectPlayer.PlaySound(_settings.onUnfreeze, Vector3.zero, _local);
            }

            _freeze = FreezeState.Live;
        }

        /// <summary>撮っている最中か（このフレームはカメラが絵全体に映すので、枠の大きさに合わせない）。</summary>
        private bool FreezeCapturing => _freeze == FreezeState.Capturing;

        private void EndFreeze()
        {
            Unfreeze();
            ReleaseFreezeTexture();
        }

        private void ReleaseFreezeTexture()
        {
            if (_freezeTexture == null)
            {
                return;
            }

            if (_freezeImage != null && _freezeImage.texture == _freezeTexture)
            {
                _freezeImage.texture = null;
            }

            _freezeTexture.Release();
            Destroy(_freezeTexture);
            _freezeTexture = null;
        }
    }
}
