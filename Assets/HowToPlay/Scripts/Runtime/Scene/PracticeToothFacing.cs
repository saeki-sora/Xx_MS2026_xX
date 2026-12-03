using System.Collections.Generic;
using MS2026.Fortress;
using UnityEngine;

namespace MS2026.HowToPlay
{
    /// <summary>
    /// 練習のシーンの歯（コア）を、このPCの練習のカメラの画面の回転に合わせて回す（2026-12-03）。
    /// 本番の歯（CoreToothLook）は、カメラのリグ（FortressCameraRig）の画面の回転を読んで「全員が 1P と同じ見え方」にしているが、
    /// 練習のシーンにはリグが無い（カメラは PracticeSceneDriver が自分の砲台を上にして置く）ので、2P〜4P の画面では歯が横や逆さに見えていた。
    /// CoreToothLook（1010）が向きを決めたあとに、同じ計算（CoreToothFit.FacingLocal）を練習のカメラの回転で上書きする。見た目だけで、通信しない。
    /// PracticeSceneDriver が自分と同じ物に付ける。
    /// </summary>
    [DefaultExecutionOrder(1020)]
    public sealed class PracticeToothFacing : MonoBehaviour
    {
        private readonly List<CoreToothModel> _models = new List<CoreToothModel>();
        private float _nextScan;

        private void LateUpdate()
        {
            var driver = PracticeSceneDriver.Current;
            var cam = driver != null ? driver.ViewCamera : null;
            if (cam == null)
            {
                return;
            }

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 1f;
                _models.Clear();
                foreach (var model in FindObjectsByType<CoreToothModel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (model != null && model.gameObject.scene == gameObject.scene)
                    {
                        _models.Add(model);
                    }
                }
            }

            // 画面の回転 = 地面の上で、ワールドの上（+Y）から カメラの上 までの角度（左回りが +。リグの rollDegrees と同じ決まり）。
            var up = cam.transform.up;
            var ground = new Vector2(up.x, up.y);
            var roll = ground.sqrMagnitude > 1e-8f ? Vector2.SignedAngle(Vector2.up, ground) : 0f;
            foreach (var model in _models)
            {
                if (model == null || !model.sameViewForEveryone)
                {
                    continue;
                }

                var holder = model.transform;
                var parentRotation = holder.parent != null ? holder.parent.rotation : Quaternion.identity;
                var local = CoreToothFit.FacingLocal(parentRotation, roll);
                if (Quaternion.Angle(holder.localRotation, local) > 0.01f)
                {
                    holder.localRotation = local;
                }
            }
        }
    }
}
