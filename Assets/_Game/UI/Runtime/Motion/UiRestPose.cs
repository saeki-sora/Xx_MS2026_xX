using UnityEngine;

namespace MS2026.UI
{
    /// <summary>
    /// 動き出す前の形（大きさ・回転・位置）。
    /// D-Drive の出る／消える動きは「今の形」を元にする（例: 引きながら消える = 今の大きさ → 1.4倍）うえ、終わった形のまま残る。
    /// そのため消えた後にもう一度出すと、1.4倍を元の大きさとして出てしまい、出すたびに大きくなった（2026-12-08、ウェーブごとに「GO!」が巨大化）。
    /// 最初に覚えた形へ戻してから動かすために使う。
    /// </summary>
    internal readonly struct UiRestPose
    {
        private readonly Vector3 _scale;
        private readonly Vector3 _euler;
        private readonly Vector2 _position;

        private UiRestPose(Vector3 scale, Vector3 euler, Vector2 position)
        {
            _scale = scale;
            _euler = euler;
            _position = position;
        }

        public static UiRestPose Capture(RectTransform target) =>
            new UiRestPose(target.localScale, target.localEulerAngles, target.anchoredPosition);

        public void Apply(RectTransform target)
        {
            target.localScale = _scale;
            target.localEulerAngles = _euler;
            target.anchoredPosition = _position;
        }
    }
}
