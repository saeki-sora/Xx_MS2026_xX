using UnityEngine;
using UnityEngine.UI;

namespace MS2026.CharacterSelect
{
    /// <summary>
    /// 画面の下に並ぶキャラのボタン（キャラの一覧の順。1キャラ = 1ボタン）と、その上に付く札・矢印。
    /// ・自分のカーソルが乗っているボタンは「on」の絵（大きく光る）、ほかは「off」の絵
    /// ・1P〜4P の札: その人のカーソルが今いるボタンの左上に付く（同じボタンに何人もいるときは横に並ぶ）。決定した人の札は光る
    /// ・矢印: 自分のボタンの右に付き、「短く握るとこっちへ進む」を示す（自分が決定したら消える）
    /// ・ほかの人が決定したキャラ（自分は選べない）のボタンは暗くなる
    /// </summary>
    [AddComponentMenu("キャラ選択/キャラのボタン (CharacterButtonRow)")]
    public sealed class CharacterButtonRow : MonoBehaviour
    {
        [Tooltip("ボタン（キャラの一覧の順）。")]
        public CharacterButton[] buttons = System.Array.Empty<CharacterButton>();

        [Tooltip("1P・2P・3P・4P の札（この順）。")]
        public RectTransform[] badges = new RectTransform[CharacterSelectBoard.SeatCount];

        [Tooltip("決定した人の札の後ろに光る物（札と同じ順。空でもよい）。")]
        public Graphic[] badgeGlows = new Graphic[CharacterSelectBoard.SeatCount];

        [Tooltip("自分のボタンの右に付く矢印。")]
        public RectTransform arrow;

        [Tooltip("札の位置（ボタンの左上の角からのずれ。ピクセル）。")]
        public Vector2 badgeOffset = new Vector2(34f, -58f);

        [Tooltip("同じボタンに何人もいるときの札の間隔（ピクセル）。")]
        public float badgeSpacing = 52f;

        [Tooltip("矢印の位置（自分のボタンの右の端からのずれ。ピクセル）。")]
        public Vector2 arrowOffset = new Vector2(-32f, 0f);

        [Tooltip("矢印が右に揺れる幅（ピクセル。0 で揺れない）。")]
        public float arrowBobPixels = 8f;

        [Tooltip("札と矢印が次の場所へ移る速さ（大きいほど速い）。")]
        public float followSpeed = 18f;

        [Tooltip("ほかの人が決定したキャラのボタンにかける色。")]
        public Color lockedTint = new Color(0.55f, 0.55f, 0.6f, 1f);

        [Header("「あなた」の札（2026-12-03、ユーザー依頼）")]
        [Tooltip("このPCのプレイヤーの札を「1P」などの代わりにこの絵にする（どれが自分か分かるように）。\n" +
                 "空なら Resources/CharacterSelect_YouBadge を使う。それも無ければ今まで通り 1P〜4P のまま。")]
        public Sprite youBadge;

        [Tooltip("「あなた」の札の高さ（ピクセル）。幅は絵の縦横の比のまま。")]
        public float youBadgeHeight = 40f;

        /// <summary>「あなた」の絵（Resources の中の名前）。自分の区画の左上の札にも使う。</summary>
        public const string YouBadgeResource = "CharacterSelect_YouBadge";

        private readonly bool[] _placed = new bool[CharacterSelectBoard.SeatCount];
        private bool _arrowPlaced;
        private float[] _stack = System.Array.Empty<float>();
        private readonly float[] _badgePop = new float[CharacterSelectBoard.SeatCount];

        // 札の元の絵と大きさ（「あなた」から元に戻すため）。
        private bool _badgesCaptured;
        private readonly Image[] _badgeIcons = new Image[CharacterSelectBoard.SeatCount];
        private readonly Sprite[] _badgeSprites = new Sprite[CharacterSelectBoard.SeatCount];
        private readonly Vector2[] _badgeSizes = new Vector2[CharacterSelectBoard.SeatCount];
        private readonly Vector2[] _glowSizes = new Vector2[CharacterSelectBoard.SeatCount];
        private int _youSeat = -1;
        private bool _youLoaded;

        /// <summary>状態を表示する（毎フレーム呼ばれる）。</summary>
        public void Show(CharacterSelectController controller, int mainSeat)
        {
            var board = controller.Board;
            var ready = controller.HasState;
            var dt = Time.unscaledDeltaTime;
            var mainCursor = ready && CharacterSelectBoard.IsValidSeat(mainSeat) && board.seats[mainSeat].active ? board.seats[mainSeat].cursor : -1;

            for (var i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                if (button == null)
                {
                    continue;
                }

                var locked = ready && i != mainCursor && board.ConfirmedOwner(i) >= 0;
                button.Show(controller.GetCharacter(i), i == mainCursor, locked ? lockedTint : Color.white);
            }

            // このPCのプレイヤーの札だけ「あなた」の絵にする。
            ApplyYouBadge(controller.YouSeat);

            // 札: 同じボタンにいる人を、席の順に横に並べる（「あなた」の札は横に長いので、その分ずらす）。
            if (_stack.Length != buttons.Length)
            {
                _stack = new float[buttons.Length];
            }

            System.Array.Clear(_stack, 0, _stack.Length);
            var stack = _stack;
            for (var seat = 0; seat < CharacterSelectBoard.SeatCount && seat < badges.Length; seat++)
            {
                var badge = badges[seat];
                if (badge == null)
                {
                    continue;
                }

                var s = board.seats[seat];
                var visible = ready && s.active && s.cursor >= 0 && s.cursor < buttons.Length && buttons[s.cursor] != null;
                if (badge.gameObject.activeSelf != visible)
                {
                    badge.gameObject.SetActive(visible);
                }

                if (!visible)
                {
                    _placed[seat] = false;
                    continue;
                }

                // badgeOffset・badgeSpacing はふつうの札（元の大きさ）の真ん中で決めてある。幅の違う札は左の端をそろえる。
                var baseWidth = _badgesCaptured ? _badgeSizes[seat].x : badge.sizeDelta.x;
                var width = badge.sizeDelta.x;
                var target = buttons[s.cursor].TopLeft + badgeOffset + new Vector2(stack[s.cursor] + ((width - baseWidth) * 0.5f), 0f);
                stack[s.cursor] += width + (badgeSpacing - baseWidth);
                badge.anchoredPosition = _placed[seat] ? Vector2.Lerp(badge.anchoredPosition, target, 1f - Mathf.Exp(-followSpeed * dt)) : target;
                _placed[seat] = true;

                _badgePop[seat] = Mathf.Max(0f, _badgePop[seat] - dt * 3f);
                badge.localScale = Vector3.one * ((s.confirmed ? 1.12f : 1f) + Mathf.Sin(_badgePop[seat] * Mathf.PI) * 0.35f);
                var glow = seat < badgeGlows.Length ? badgeGlows[seat] : null;
                if (glow != null)
                {
                    var c = glow.color;
                    c.a = s.confirmed ? 0.75f + Mathf.Sin(Time.unscaledTime * 6f) * 0.2f : 0f;
                    glow.color = c;
                }
            }

            if (arrow != null)
            {
                var visible = mainCursor >= 0 && mainCursor < buttons.Length && buttons[mainCursor] != null && !board.seats[mainSeat].confirmed && !board.Finished;
                if (arrow.gameObject.activeSelf != visible)
                {
                    arrow.gameObject.SetActive(visible);
                }

                if (visible)
                {
                    // 右へ進むのを促すように、小さく右に揺れる。
                    var bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.2f)) * arrowBobPixels;
                    var target = buttons[mainCursor].RightMiddle + arrowOffset;
                    _arrowPosition = _arrowPlaced ? Vector2.Lerp(_arrowPosition, target, 1f - Mathf.Exp(-followSpeed * dt)) : target;
                    arrow.anchoredPosition = _arrowPosition + new Vector2(bob, 0f);
                    _arrowPlaced = true;
                }
                else
                {
                    _arrowPlaced = false;
                }
            }
        }

        private Vector2 _arrowPosition;

        /// <summary>その席の札を「あなた」の絵にし、ほかの席は元の絵（1P〜4P）に戻す。</summary>
        private void ApplyYouBadge(int youSeat)
        {
            if (!_youLoaded)
            {
                _youLoaded = true;
                if (youBadge == null)
                {
                    youBadge = Resources.Load<Sprite>(YouBadgeResource);
                }
            }

            if (youBadge == null || youSeat == _youSeat)
            {
                return;
            }

            CaptureBadges();
            for (var seat = 0; seat < CharacterSelectBoard.SeatCount && seat < badges.Length; seat++)
            {
                var badge = badges[seat];
                var icon = _badgeIcons[seat];
                if (badge == null || icon == null)
                {
                    continue;
                }

                var glow = seat < badgeGlows.Length ? badgeGlows[seat] : null;
                if (seat == youSeat)
                {
                    var rect = youBadge.rect;
                    var height = youBadgeHeight > 0f ? youBadgeHeight : _badgeSizes[seat].y;
                    var size = new Vector2(rect.height > 0f ? height * rect.width / rect.height : height, height);
                    icon.sprite = youBadge;
                    icon.preserveAspect = true;
                    badge.sizeDelta = size;
                    if (glow != null)
                    {
                        // 光る物も札の形に合わせて広げる（元の札との差の分だけ大きく）。
                        glow.rectTransform.sizeDelta = size + (_glowSizes[seat] - _badgeSizes[seat]);
                    }
                }
                else
                {
                    icon.sprite = _badgeSprites[seat];
                    badge.sizeDelta = _badgeSizes[seat];
                    if (glow != null)
                    {
                        glow.rectTransform.sizeDelta = _glowSizes[seat];
                    }
                }
            }

            _youSeat = youSeat;
        }

        private void CaptureBadges()
        {
            if (_badgesCaptured)
            {
                return;
            }

            _badgesCaptured = true;
            for (var seat = 0; seat < CharacterSelectBoard.SeatCount && seat < badges.Length; seat++)
            {
                var badge = badges[seat];
                if (badge == null)
                {
                    continue;
                }

                var glow = seat < badgeGlows.Length ? badgeGlows[seat] : null;
                _badgeSizes[seat] = badge.sizeDelta;
                _glowSizes[seat] = glow != null ? glow.rectTransform.sizeDelta : badge.sizeDelta;

                // 札の絵（シーンを組み立てる係が作る「Icon」。無ければ光る物以外の最初の絵）。
                var iconTransform = badge.Find("Icon");
                var icon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
                if (icon == null)
                {
                    foreach (var image in badge.GetComponentsInChildren<Image>(true))
                    {
                        if (image != glow)
                        {
                            icon = image;
                            break;
                        }
                    }
                }

                _badgeIcons[seat] = icon;
                _badgeSprites[seat] = icon != null ? icon.sprite : null;
            }
        }

        /// <summary>そのキャラのボタンを跳ねさせる（カーソルが来たとき）。</summary>
        public void Punch(int character)
        {
            if (character >= 0 && character < buttons.Length && buttons[character] != null)
            {
                buttons[character].Punch();
            }
        }

        /// <summary>決定したとき（そのキャラのボタンが跳ね、その人の札が弾む）。</summary>
        public void Pop(int seat, int character)
        {
            if (character >= 0 && character < buttons.Length && buttons[character] != null)
            {
                buttons[character].Pop();
            }

            if (seat >= 0 && seat < _badgePop.Length)
            {
                _badgePop[seat] = 1f;
            }
        }
    }
}
