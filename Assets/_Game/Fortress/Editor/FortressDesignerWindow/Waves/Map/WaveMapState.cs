using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>地図ページで、いま運んでいる物。</summary>
    public enum WaveMapDragKind
    {
        None,

        /// <summary>左の敵の札を運んでいる（湧き位置の丸に落とすと群れが増える）。</summary>
        NewFromPalette,

        /// <summary>地図の群れの札を運んでいる（別の丸へ＝移す、地図の外へ＝消す）。</summary>
        MoveGroupOnMap,

        /// <summary>時間の帯の棒を左右に動かしている（出始める時刻）。</summary>
        StripMove,

        /// <summary>時間の帯の棒の右端を動かしている（かける秒数）。</summary>
        StripResize,

        /// <summary>時間の帯の空いた所をなぞっている（赤い線＝見ている時刻）。</summary>
        StripScrub,
    }

    /// <summary>
    /// 地図ページの部品（見積もりの帯・札・地図・時間の帯・つまみ・メニュー）が共有する状態。
    /// 選んでいる行は、地図・帯・表で1つ。
    /// </summary>
    public sealed class WaveMapState
    {
        /// <summary>選んでいる行（無ければ −1）。</summary>
        public int SelectedIndex = -1;

        /// <summary>見ている時刻（秒、ウェーブが始まってから）。赤い線。札を落とした群れはこの時刻から出る。</summary>
        public float ViewTime;

        /// <summary>▶ 試しに流している最中か。</summary>
        public bool Previewing;

        /// <summary>マウスが乗っている物の説明（下の帯。毎回の描画のはじめに null に戻す）。</summary>
        public string Hover;

        /// <summary>操作の結果の知らせ（下の帯に少しの間、説明より優先して出す）。</summary>
        public string Notice;

        public double NoticeUntil;

        /// <summary>ドラッグ中にマウスを独り占めする番号（ページが毎回の描画のはじめに入れる）。</summary>
        public int ControlId;

        public WaveMapDragKind DragKind;
        public EnemyTypeDefinition DragType;
        public int DragIndex = -1;
        public Vector2 DragStartMouse;
        public float DragStartValue;

        /// <summary>帯の棒をつかんだときの目盛り（秒/px）。ドラッグ中は変えない。</summary>
        public float DragSecondsPerPixel;

        /// <summary>運んでいる間、つかんだ所から動いたか（少ししか動いていなければ「押した」扱い）。</summary>
        public bool DragMoved;

        /// <summary>選んでいる行が範囲外なら外す（Undo で行が減ったときなど）。</summary>
        public void ClampSelection(int count)
        {
            if (SelectedIndex < 0 || SelectedIndex >= count)
            {
                SelectedIndex = -1;
            }
        }

        public void Notify(string message, double seconds = 2.5)
        {
            Notice = message;
            NoticeUntil = EditorApplication.timeSinceStartup + seconds;
        }

        public string CurrentNotice => Notice != null && EditorApplication.timeSinceStartup < NoticeUntil ? Notice : null;

        /// <summary>運び始める（マウスを独り占めにする）。</summary>
        public void StartDrag(WaveMapDragKind kind, int index, float startValue)
        {
            DragKind = kind;
            DragIndex = index;
            DragStartMouse = Event.current.mousePosition;
            DragStartValue = startValue;
            DragMoved = false;
            GUIUtility.hotControl = ControlId;
        }

        public void EndDrag()
        {
            if (GUIUtility.hotControl == ControlId)
            {
                GUIUtility.hotControl = 0;
            }

            DragKind = WaveMapDragKind.None;
            DragType = null;
            DragIndex = -1;
            DragMoved = false;
        }

        /// <summary>0.5 秒ごとに丸める。</summary>
        public static float Snap(float seconds) => Mathf.Max(0f, Mathf.Round(seconds * 2f) / 2f);
    }
}
