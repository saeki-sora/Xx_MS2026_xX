using MS2026.Fortress;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.HowToPlay
{
    // 説明の吹き出しが出ている間のスポットライト（2026-12-03 ユーザー決定。見本ページの「おすすめ」）。
    // ・吹き出しまわり（立ち絵・吹き出し・名札）以外を暗い幕で覆い、いま説明している物（歯・自分の砲台・ばい菌の来る所・自分の泡）だけ丸く明るく残す
    // ・吹き出しから、その丸へ線を1本引き、丸をキャラの色の輪で囲む（吹き出しの【色の言葉】と同じ色）
    // ・フィールドの上に「ストップ中」（説明の間は、自分のばい菌と自分の砲台が止まる。止めるのは PracticeSceneDriver・PracticeTrainer・絵のフィールド）
    // 吹き出しを閉じたら、幕も線もすぐ消える。研修の帯・クリアのハンコ・「はじまるよ！」は幕の上に出る。
    public sealed partial class PracticeScreen
    {
        private const float FocusDim = 0.62f;     // 幕の濃さ（フィールドの形がうっすら見えるくらい）
        private const float FocusFeather = 26f;   // 穴のふちのぼかしの幅
        private const float FocusFar = 3200f;     // 幕の外側（画面の外まで）
        private static readonly Color FocusColor = new Color32(0x0e, 0x10, 0x30, 0xff);

        private PracticeShape _focus;
        private Text _stopLabel;
        private RawImage _stopImage;
        private float _focusK;
        private Vector2 _holePos;
        private float _holeR;
        private bool _holeShown;

        private void BuildFocus()
        {
            _focus = Shape("Focus", _root, Vector2.zero, new Vector2(1920f, 1080f));
            _stopLabel = Heading("Stop", _focus.transform, string.IsNullOrEmpty(Ui.stopping) ? "ストップ中" : Ui.stopping, 26, StopChipPos + new Vector2(16f, 0f), new Vector2(200f, 40f), TextAnchor.MiddleCenter, Ink);
            _stopLabel.enabled = false;

            // 「一時停止」の札の絵（2026-12-10 ユーザー案 ty.png。一時停止の2本線と文字も絵の中）。無ければコードで描く。
            var stopTex = Art != null ? Art.pauseChip : null;
            _stopImage = Raw("Pause", _focus.transform, stopTex, StopChipPos, stopTex != null ? new Vector2(stopTex.width, stopTex.height) : Vector2.zero);
            _stopImage.enabled = false;

            // 並べ直す: 幕 → 立ち絵・吹き出し・名札 → 研修の帯・ハンコ・はじまるよ（あとに並べた物ほど上に描かれる）。
            _focus.transform.SetAsLastSibling();
            _portraitFrame.transform.SetAsLastSibling();
            _bubble.transform.SetAsLastSibling();
            _tag.transform.SetAsLastSibling();
            _banner.transform.SetAsLastSibling();
            _clearStamp.transform.SetAsLastSibling();
            _finaleDim.transform.SetAsLastSibling();
            _finaleSmall.transform.SetAsLastSibling();
            _finaleBig.transform.SetAsLastSibling();
        }

        private static Vector2 StopChipPos => P(FieldX + (FieldW * 0.5f), FieldY + 53f);

        private void TickFocus()
        {
            if (_focus == null)
            {
                return;
            }

            var on = _explaining != null && !_board.finished;
            _focusK = Mathf.MoveTowards(_focusK, on ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            _focus.Clear();
            _stopLabel.enabled = _focusK > 0.5f && (_stopImage == null || _stopImage.texture == null);
            if (_stopImage != null)
            {
                _stopImage.enabled = _stopImage.texture != null && _focusK > 0.001f;
                _stopImage.color = new Color(1f, 1f, 1f, _focusK);
                _stopImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, _focusK);
            }

            if (_focusK <= 0.001f)
            {
                _holeShown = false;
                return;
            }

            var k = _focusK;
            var dim = new Color(FocusColor.r, FocusColor.g, FocusColor.b, FocusDim * k);
            var clear = new Color(FocusColor.r, FocusColor.g, FocusColor.b, 0f);
            var target = Vector2.zero;
            var radius = 0f;
            if (on && TryFocusTarget(out target, out radius))
            {
                if (!_holeShown)
                {
                    // 出始めは大きな丸から、説明する物へ絞っていく。
                    _holePos = target;
                    _holeR = radius + 420f;
                    _holeShown = true;
                    FortressEffectPlayer.PlaySound(_settings.onFocus, Vector3.zero, _local);
                }

                var rate = Mathf.Min(1f, Time.unscaledDeltaTime * 10f);
                _holePos = Vector2.Lerp(_holePos, target, rate);
                _holeR = Mathf.Lerp(_holeR, radius, rate);
            }

            if (!_holeShown)
            {
                _focus.Ring(Vector2.zero, 0f, FocusFar, dim, dim);
            }
            else
            {
                var r = Mathf.Max(0f, _holeR);
                _focus.Ring(_holePos, r, r + FocusFeather, clear, dim, 72);
                _focus.Ring(_holePos, r + FocusFeather, FocusFar, dim, dim, 72);
                DrawFocusLink(_holePos, r, k);
            }

            // 「一時停止」の札は絵があればそれ（上で出した）。無ければ「ストップ中」の札（紺の角丸に、一時停止の2本線）。
            if (_stopImage != null && _stopImage.texture != null)
            {
                return;
            }

            var chip = StopChipPos;
            var ink = new Color(Ink.r, Ink.g, Ink.b, k);
            var white = new Color(1f, 1f, 1f, k);
            _focus.FillStroke(PracticeShape.RoundRect(chip, new Vector2(250f, 52f), 26f), ink, white, 3f);
            _focus.Fill(PracticeShape.RoundRect(chip + new Vector2(-88f, 0f), new Vector2(8f, 24f), 2f), white);
            _focus.Fill(PracticeShape.RoundRect(chip + new Vector2(-74f, 0f), new Vector2(8f, 24f), 2f), white);
            _stopLabel.color = white;
        }

        /// <summary>吹き出しから穴へ線を1本（紺の下地に、キャラの色の点線が流れる）と、穴を囲むキャラの色の輪。</summary>
        private void DrawFocusLink(Vector2 center, float radius, float k)
        {
            var color = _seats[_local].Color;
            color.a = k;
            var ink = new Color(Ink.r, Ink.g, Ink.b, k);
            var ring = radius + (4f * Mathf.Sin(_time * 4f));

            // 輪。
            _focus.Stroke(PracticeShape.Arc(center, ring, 0f, 360f, 64), 11f, ink, true);
            _focus.Stroke(PracticeShape.Arc(center, ring, 0f, 360f, 64), 6f, color, true);
            _focus.Stroke(PracticeShape.Arc(center, ring + 8f, 0f, 360f, 64), 2.5f, new Color(1f, 1f, 1f, 0.8f * k), true);

            // 線: 吹き出しの上の辺から、輪のふちまで（少し右へふくらむ曲線）。
            var from = P(BubbleX + (BubbleW * 0.78f), BubbleY + 10f);
            var toward = from - center;
            if (toward.sqrMagnitude < 1f)
            {
                return;
            }

            var to = center + (toward.normalized * (ring + 10f));
            if ((to - from).magnitude < 40f)
            {
                return; // 吹き出しのすぐそば（線が要らない）
            }

            var mid = (from + to) * 0.5f;
            var side = new Vector2(-(to - from).y, (to - from).x).normalized;
            if (side.x < 0f)
            {
                side = -side;
            }

            var control = mid + (side * 110f);
            var points = new List<Vector2>();
            const int Steps = 32;
            for (var i = 0; i <= Steps; i++)
            {
                var t = i / (float)Steps;
                var u = 1f - t;
                points.Add((u * u * from) + (2f * u * t * control) + (t * t * to));
            }

            _focus.Stroke(points, 15f, ink, false);
            DashedStroke(points, 7f, color, 24f, 14f, _time * 60f);
        }

        /// <summary>折れ線を点線で引く（offset で点線が流れる）。</summary>
        private void DashedStroke(List<Vector2> points, float width, Color color, float dash, float gap, float offset)
        {
            var period = dash + gap;
            var pos = -Mathf.Repeat(offset, period); // 線の頭から、この長さの所で点線の周期が始まる
            var segment = new List<Vector2>();
            var walked = 0f;
            for (var i = 0; i + 1 < points.Count; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                var len = (b - a).magnitude;
                var t = 0f;
                while (t < len)
                {
                    var phase = Mathf.Repeat(walked + t - pos, period);
                    var inDash = phase < dash;
                    var left = inDash ? dash - phase : period - phase;
                    var stepLen = Mathf.Max(0.01f, Mathf.Min(left, len - t)); // 0.01 = 小数の誤差で進まなくならないように
                    if (inDash)
                    {
                        if (segment.Count == 0)
                        {
                            segment.Add(Vector2.Lerp(a, b, t / len));
                        }

                        segment.Add(Vector2.Lerp(a, b, (t + stepLen) / len));
                    }

                    t += stepLen;
                    if (inDash && stepLen >= left - 0.001f)
                    {
                        _focus.Stroke(segment, width, color, false);
                        segment = new List<Vector2>();
                    }
                }

                walked += len;
            }

            if (segment.Count >= 2)
            {
                _focus.Stroke(segment, width, color, false);
            }
        }

        // ───────── 説明している物の場所 ─────────

        /// <summary>今の説明で明るく残す所（画面の位置）と丸の大きさ。分からなければ false（全体を暗くするだけ）。</summary>
        private bool TryFocusTarget(out Vector2 position, out float radius)
        {
            position = Vector2.zero;
            radius = 0f;
            Vector2 field;
            if (_explainingIntro)
            {
                // あいさつ「真ん中の歯を守ろう」: 歯（コア）。
                if (!CorePoint(out field))
                {
                    return false;
                }

                radius = 115f;
            }
            else
            {
                switch (_explainStep)
                {
                    case PracticeStep.Grip:
                    case PracticeStep.Release:
                    case PracticeStep.Overheat:
                    case PracticeStep.Cool:
                        // 研修2の熱は、砲台のまわりの輪で見える（砲台の下の熱のゲージは 2026-12-03 に消した）。
                        if (!TurretPoint(out field))
                        {
                            return false;
                        }

                        radius = _explainStep == PracticeStep.Overheat || _explainStep == PracticeStep.Cool ? 120f : 95f; // 熱の輪まで入るように
                        break;
                    case PracticeStep.Skill:
                        if (!TurretPoint(out field))
                        {
                            return false;
                        }

                        radius = 125f;
                        break;
                    case PracticeStep.Hold:
                    {
                        // ばい菌が来る所: 自分の砲台から外側（歯と反対の向き）へ。
                        if (!TurretPoint(out var turret))
                        {
                            return false;
                        }

                        var outward = CorePoint(out var core) ? turret - core : Vector2.up;
                        if (outward.sqrMagnitude < 1f)
                        {
                            outward = Vector2.up;
                        }

                        field = turret + (outward.normalized * 170f);
                        radius = 175f;
                        break;
                    }

                    case PracticeStep.Bubble:
                        if (!BallPoint(out field) && !TurretPoint(out field))
                        {
                            return false;
                        }

                        radius = 90f;
                        break;
                    default:
                        return false;
                }
            }

            // 枠の中に収める（丸の真ん中だけ）。
            field.x = Mathf.Clamp(field.x, -(FieldW * 0.5f) + 40f, (FieldW * 0.5f) - 40f);
            field.y = Mathf.Clamp(field.y, -(FieldH * 0.5f) + 40f, (FieldH * 0.5f) - 40f);
            position = _root.InverseTransformPoint(_field.TransformPoint(field));
            return true;
        }

        private PracticeSceneDriver FocusDriver => _sceneMode && !_sceneUnloadRequested ? PracticeSceneDriver.Current : null;

        /// <summary>練習のシーンの物の場所を、フィールドの中の位置にする。</summary>
        private bool WorldToField(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            var driver = FocusDriver;
            var cam = driver != null ? driver.ViewCamera : null;
            if (cam == null)
            {
                return false;
            }

            var screen = cam.WorldToScreenPoint(world);
            return screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_field, screen, null, out local);
        }

        private bool TurretPoint(out Vector2 local)
        {
            var driver = FocusDriver;
            if (driver != null)
            {
                var turret = driver.LocalTurret;
                local = Vector2.zero;
                return turret != null && WorldToField(turret.transform.position, out local);
            }

            var view = PracticeBoard.IsValid(_local) ? _turrets[_local] : null;
            local = view != null ? view.Pos : Vector2.zero;
            return view != null;
        }

        private bool CorePoint(out Vector2 local)
        {
            var driver = FocusDriver;
            if (driver != null)
            {
                local = Vector2.zero;
                return driver.TryGetCorePosition(out var core) && WorldToField(core, out local);
            }

            local = Vector2.zero; // 絵のフィールドでは、歯はフィールドの真ん中
            return true;
        }

        private bool BallPoint(out Vector2 local)
        {
            local = Vector2.zero;
            var driver = FocusDriver;
            if (driver != null)
            {
                for (var i = 0; i < driver.BallCount; i++)
                {
                    if (driver.TryGetBall(i, out var world, out var owner) && owner == _local && WorldToField(world, out local))
                    {
                        return true;
                    }
                }

                return false;
            }

            var view = PracticeBoard.IsValid(_local) ? _turrets[_local] : null;
            if (view == null || view.Bubble == null || !view.Bubble.gameObject.activeInHierarchy)
            {
                return false;
            }

            local = view.Bubble.anchoredPosition;
            return true;
        }
    }
}
