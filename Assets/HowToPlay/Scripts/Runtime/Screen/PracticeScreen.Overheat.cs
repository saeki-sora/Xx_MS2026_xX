using System;
using MS2026.Fortress.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.HowToPlay
{
    // 研修でオーバーヒートしたとき、ステージと同じ「OVERHEAT」の灼けた文字を自分の砲台の上に出す（2026-12-16 ユーザー依頼）。
    // ・文字の作りはゲームの HUD と同じ部品（MS2026.UI.Game の HudOverheatText）。この画面からはその部品が見えない（参照の向きが逆）ので、
    //   ゲームの UI の側が OverheatTextDecorator に「文字に部品を付ける係」を入れておく。入っていなければ、ふつうの赤い文字で出す。
    // ・研修ではゲームの HUD を出さない（隠している）ので、HUD の OVERHEAT はここでは出ない。代わりにこの画面に出す。
    // ・場所は自分の砲台の上（フィールドの上の端にかかるときは砲台の下）。熱は自分の砲台の熱を渡す（冷めるにつれて色が落ちる）。
    public sealed partial class PracticeScreen
    {
        /// <summary>砲台から文字の真ん中までの距離（px、1920×1080 の基準。ゲームの HUD と同じ）。</summary>
        private const float OverheatOffset = 130f;

        /// <summary>文字の真ん中を、フィールドの上下の端からこれ以上は離す（px）。</summary>
        private const float OverheatEdgeY = 90f;

        /// <summary>文字の真ん中を、フィールドの左右の端からこれ以上は離す（px。文字の半分の幅＋α）。</summary>
        private const float OverheatEdgeX = 330f;

        private const int OverheatFontSize = 84;
        private const float OverheatTilt = -4f;

        /// <summary>
        /// OVERHEAT の文字に、ゲームの HUD と同じ見た目の部品を付ける係（文字・自分の熱 0〜1 の読み方）。MS2026.UI.Game が入れる。
        /// 部品は、文字が出ている（文字の親が有効な）間だけ動き、出た瞬間にポンと大きく出る。
        /// </summary>
        public static Action<Text, Func<float>> OverheatTextDecorator;

        private RectTransform _overheatHolder;

        private void BuildOverheatText()
        {
            _overheatHolder = HowToPlayArt.MakeRect("Overheat Text", _root, Vector2.zero, new Vector2(10f, 10f));
            // 部品を付ける前に隠しておく（付けた瞬間に「出た」と数えて、ポンと出てしまわないように）。
            _overheatHolder.gameObject.SetActive(false);

            var label = HowToPlayArt.MakeText("OVERHEAT", _overheatHolder, "OVERHEAT", OverheatFontSize, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(900f, 140f));
            label.fontStyle = FontStyle.Normal;
            label.rectTransform.localEulerAngles = new Vector3(0f, 0f, OverheatTilt);
            var lib = PracticeArtLibrary.Load();
            var font = lib != null ? (lib.overheatFont != null ? lib.overheatFont : lib.font) : null;
            if (font != null)
            {
                label.font = font;
            }

            if (OverheatTextDecorator != null)
            {
                OverheatTextDecorator(label, LocalHeat01);
            }
            else
            {
                // 部品が無いとき（UI の側が入っていないビルド）: 赤い文字に縁取り。
                label.color = Burn;
                HowToPlayArt.AddOutline(label, Ink, 4f);
            }
        }

        private float LocalHeat01()
        {
            return Source != null ? Source.Heat01 : _board.seats[_local].heat;
        }

        private void TickOverheatText()
        {
            if (_overheatHolder == null)
            {
                return;
            }

            var turret = Vector2.zero;
            var show = LocalOverheated && !_board.finished && LocalTurretInField(out turret);
            if (_overheatHolder.gameObject.activeSelf != show)
            {
                _overheatHolder.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            // 砲台の上に出す。フィールドの上の端にかかるなら砲台の下に出す（ゲームの HUD と同じ決め方）。
            var halfW = FieldW * 0.5f;
            var halfH = FieldH * 0.5f;
            var y = turret.y + OverheatOffset;
            if (y > halfH - OverheatEdgeY)
            {
                y = turret.y - OverheatOffset;
            }

            var point = new Vector2(
                Mathf.Clamp(turret.x, -halfW + OverheatEdgeX, halfW - OverheatEdgeX),
                Mathf.Clamp(y, -halfH + OverheatEdgeY, halfH - OverheatEdgeY));
            _overheatHolder.anchoredPosition = _root.InverseTransformPoint(_field.TransformPoint(point));
        }

        /// <summary>自分の砲台の、フィールドの中の位置（フィールドの真ん中が 0,0）。</summary>
        private bool LocalTurretInField(out Vector2 local)
        {
            local = Vector2.zero;
            if (!_realField)
            {
                return TurretPoint(out local); // 絵のフィールド
            }

            // 練習のシーンなら係の砲台とカメラ、ゲームの中の研修ならゲームの砲台と今のカメラ。
            var driver = FocusDriver;
            var turret = driver != null ? driver.LocalTurret : (_sceneMode ? null : FeedbackTurrets.Find(_local));
            var cam = ViewCam;
            if (turret == null || cam == null || _field == null)
            {
                return false;
            }

            var screen = cam.WorldToScreenPoint(turret.transform.position);
            return screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_field, screen, null, out local);
        }
    }
}
