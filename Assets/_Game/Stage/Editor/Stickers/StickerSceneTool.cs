using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// シーンビューでシールを1枚ずつ直す（ステージ背景スタジオの「シール」欄 › 「1枚ずつ直す」から始める）。
    /// クリック=選ぶ / Shift+クリック=足す / ドラッグ=動かす / Q・E=回す / [ ]=大きさ / Delete=消す / Esc=やめる。
    /// 「1枚ずつ貼る」（<see cref="StageStickerLayer.handOnly"/>）のときは、シールの無い所をクリックするだけで貼れて、マウスの下に貼る大きさの丸が出る。
    /// 直したシールは「手で直した」印が付き、重ね順の一番上（list の最後）へ移る。
    /// </summary>
    public static class StickerSceneTool
    {
        private const float PickPixels = 20f;
        private const float RotateStep = 15f;
        private const float ScaleStep = 1.1f;

        private static StickerSurface _surface;
        private static StageProp _prop;
        private static bool _dragging;
        private static int _hotId;
        private static readonly int ControlHash = "StickerSceneTool".GetHashCode();
        private static readonly List<Vector2> ScreenPoints = new List<Vector2>();

        public static StageStickerLayer Active { get; private set; }

        public static int Selected { get; private set; } = -1;

        /// <summary>Shift+クリックで足す絵柄（スタジオの「足す絵柄」が入れる）。</summary>
        public static string AddDesignId { get; set; }

        public static void Begin(StageStickerLayer layer)
        {
            End();
            if (layer == null)
            {
                return;
            }

            _prop = layer.GetComponentInParent<StageProp>();
            _surface = StickerSurface.FromProp(_prop, layer.transform);
            if (_surface == null)
            {
                return;
            }

            Active = layer;
            Selected = -1;
            SceneView.beforeSceneGui += OnBeforeSceneGui;
            SceneView.duringSceneGui += OnSceneGui;
            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.sceneClosing += OnSceneClosing;
            SceneView.RepaintAll();
        }

        public static void End()
        {
            SceneView.beforeSceneGui -= OnBeforeSceneGui;
            SceneView.duringSceneGui -= OnSceneGui;
            Selection.selectionChanged -= OnSelectionChanged;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorSceneManager.sceneClosing -= OnSceneClosing;
            if (Active != null && _dragging)
            {
                StickerLayerOps.Commit(Active);
            }

            if (_hotId != 0 && GUIUtility.hotControl == _hotId)
            {
                GUIUtility.hotControl = 0;
            }

            _hotId = 0;

            Active = null;
            _surface = null;
            _prop = null;
            _dragging = false;
            Selected = -1;
            SceneView.RepaintAll();
        }

        private static void OnSelectionChanged()
        {
            if (Active == null || _prop == null)
            {
                End();
                return;
            }

            var go = Selection.activeGameObject;
            if (go == null || !(go.transform == _prop.transform || go.transform.IsChildOf(_prop.transform)))
            {
                End();
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange change) => End();

        private static void OnSceneClosing(UnityEngine.SceneManagement.Scene scene, bool removing) => End();

        // 描くだけ（シールの中心の円・選んだシールの説明）。
        private static void OnSceneGui(SceneView view)
        {
            var layer = Active;
            if (layer == null || Application.isPlaying)
            {
                End();
                return;
            }

            if (Event.current.type == EventType.Repaint)
            {
                Draw(layer);
            }
        }

        // マウス・キーは、ステージ背景スタジオの「つかんで動かす」などより先に受け取る（シールを直している間は障害物ごと動かさない）。
        private static void OnBeforeSceneGui(SceneView view)
        {
            var layer = Active;
            if (layer == null || Application.isPlaying)
            {
                return;
            }

            var e = Event.current;
            var id = GUIUtility.GetControlID(ControlHash, FocusType.Passive);
            if (e.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(id);
            }

            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0 && !e.alt:
                    if (e.shift)
                    {
                        Selected = -1;
                        AddAt(layer, e.mousePosition);
                    }
                    else
                    {
                        UpdateScreenPoints(layer);
                        Selected = StickerPick.Nearest(ScreenPoints, e.mousePosition, PickPixels);
                        if (Selected < 0 && layer.handOnly)
                        {
                            // 1枚ずつ貼るとき: シールの無い所をクリックしたら、そこに貼る
                            AddAt(layer, e.mousePosition);
                        }
                    }

                    // 選んだ・貼ったシールは、そのままドラッグで動かせる
                    if (Selected >= 0)
                    {
                        _hotId = id;
                        GUIUtility.hotControl = id;
                        _dragging = false;
                    }

                    e.Use();
                    view.Repaint();
                    break;

                case EventType.MouseMove when layer.handOnly:
                    // 貼る位置の丸をマウスに付いてこさせる
                    view.Repaint();
                    break;

                case EventType.MouseDrag when _hotId != 0 && GUIUtility.hotControl == _hotId && Selected >= 0:
                    if (MouseOnSurface(layer, e.mousePosition, out var point, out var normal))
                    {
                        if (!_dragging)
                        {
                            Undo.IncrementCurrentGroup();
                            _dragging = true;
                        }

                        Modify(layer, Selected, p =>
                        {
                            p.normal = normal;
                            p.center = point;
                        }, rebuildFromCenter: true, saveAssets: false);
                    }

                    e.Use();
                    break;

                case EventType.MouseUp when _hotId != 0 && GUIUtility.hotControl == _hotId:
                    GUIUtility.hotControl = 0;
                    _hotId = 0;
                    if (_dragging)
                    {
                        _dragging = false;
                        StickerLayerOps.Commit(layer);
                    }

                    e.Use();
                    break;

                case EventType.KeyDown:
                    HandleKey(layer, e);
                    break;
            }
        }

        private static void HandleKey(StageStickerLayer layer, Event e)
        {
            if (e.keyCode == KeyCode.Escape)
            {
                End();
                e.Use();
                return;
            }

            if (Selected < 0 || Selected >= layer.placements.Count)
            {
                return;
            }

            switch (e.keyCode)
            {
                case KeyCode.Q:
                    Modify(layer, Selected, p => p.rotationDegrees -= RotateStep);
                    break;
                case KeyCode.E:
                    Modify(layer, Selected, p => p.rotationDegrees += RotateStep);
                    break;
                case KeyCode.LeftBracket:
                    Modify(layer, Selected, p => p.size = Mathf.Max(0.03f, p.size / ScaleStep));
                    break;
                case KeyCode.RightBracket:
                    Modify(layer, Selected, p => p.size = Mathf.Min(5f, p.size * ScaleStep));
                    break;
                case KeyCode.Delete:
                case KeyCode.Backspace:
                    Undo.RecordObject(layer, "シールを消す");
                    layer.placements.RemoveAt(Selected);
                    Selected = -1;
                    Relayer(layer);
                    StickerLayerOps.Commit(layer);
                    break;
                default:
                    return;
            }

            e.Use();
        }

        // 選んだシールを変えて、手で直した印を付け、重ね順の一番上（list の最後）へ移して格子を作り直す。
        private static void Modify(StageStickerLayer layer, int index, System.Action<StickerPlacement> change,
            bool rebuildFromCenter = false, bool saveAssets = true)
        {
            if (index < 0 || index >= layer.placements.Count)
            {
                return;
            }

            Undo.RecordObject(layer, "シールを直す");
            var p = layer.placements[index];
            change(p);
            p.handEdited = true;
            layer.placements.RemoveAt(index);
            layer.placements.Add(p);
            Selected = layer.placements.Count - 1;

            var offset = StickerScatterSettings.From(layer).OffsetAt(Selected);
            if (rebuildFromCenter)
            {
                // ドラッグ: center にはマウスの下の面の点が入っている
                var design = layer.library != null ? layer.library.Find(p.designId) : null;
                var placed = StickerScatter.Place(_surface, p.center, p.normal, design, p.size, p.rotationDegrees, p.seed, offset);
                placed.designId = p.designId;
                placed.handEdited = true;
                layer.placements[Selected] = placed;
            }
            else
            {
                StickerScatter.Rebuild(_surface, p, offset);
            }

            Relayer(layer);
            StickerLayerOps.Commit(layer, saveAssets);
        }

        private static bool AddAt(StageStickerLayer layer, Vector2 mouse)
        {
            var max = StickerLayerOps.MaxStickers(layer);
            if (layer.placements.Count >= max)
            {
                Debug.LogWarning($"[シール] この物に貼れるのは {max} 枚までです。");
                return false;
            }

            var design = AddDesign(layer);
            if (design == null || !MouseOnSurface(layer, mouse, out var point, out var normal))
            {
                return false;
            }

            Undo.RecordObject(layer, "シールを足す");
            var size = Mathf.Max(0.05f, design.sizeMeters) * layer.sizeScale;
            var offset = StickerScatterSettings.From(layer).OffsetAt(layer.placements.Count);
            var placement = StickerScatter.Place(_surface, point, normal, design, size, 0f, Random.value, offset);
            placement.handEdited = true;
            layer.placements.Add(placement);
            Selected = layer.placements.Count - 1;
            StickerLayerOps.Commit(layer);
            return true;
        }

        /// <summary>次に貼る絵柄（「貼る絵柄」で選んだ物。無ければ使う絵柄の最初、それも無ければ一覧の最初）。</summary>
        public static StickerDesign AddDesign(StageStickerLayer layer)
        {
            if (layer == null || layer.library == null)
            {
                return null;
            }

            var design = layer.library.Find(AddDesignId);
            if (design != null)
            {
                return design;
            }

            foreach (var id in layer.designIds)
            {
                design = layer.library.Find(id);
                if (design != null)
                {
                    return design;
                }
            }

            foreach (var d in layer.library.designs)
            {
                if (d != null)
                {
                    return d;
                }
            }

            return null;
        }

        // 消したときなど、番号が詰まった分の浮かせる量をそろえ直す（後ろほど上の決まりを保つ）。
        private static void Relayer(StageStickerLayer layer)
        {
            var settings = StickerScatterSettings.From(layer);
            for (var i = 0; i < layer.placements.Count; i++)
            {
                var p = layer.placements[i];
                if (p == null)
                {
                    continue;
                }

                var expected = settings.OffsetAt(i);
                var current = p.gridPositions != null && p.gridPositions.Length > 0 ? CurrentOffset(p) : expected;
                if (Mathf.Abs(current - expected) > settings.LayerStep * 0.25f)
                {
                    StickerScatter.Rebuild(_surface, p, expected);
                }
            }
        }

        private static float CurrentOffset(StickerPlacement p)
        {
            if (_surface != null && _surface.Raycast(p.center + p.normal * (p.size * 0.5f), -p.normal, p.size, out var hit, out _))
            {
                return Vector3.Dot(p.center - hit, p.normal);
            }

            return 0f;
        }

        private static bool MouseOnSurface(StageStickerLayer layer, Vector2 mouse, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = default;
            if (_surface == null)
            {
                return false;
            }

            var ray = HandleUtility.GUIPointToWorldRay(mouse);
            var origin = layer.transform.InverseTransformPoint(ray.origin);
            var direction = layer.transform.InverseTransformDirection(ray.direction);
            return _surface.Raycast(origin, direction, 10000f, out point, out normal);
        }

        private static void UpdateScreenPoints(StageStickerLayer layer)
        {
            ScreenPoints.Clear();
            var t = layer.transform;
            foreach (var p in layer.placements)
            {
                ScreenPoints.Add(p != null ? HandleUtility.WorldToGUIPoint(t.TransformPoint(p.center)) : new Vector2(-99999f, -99999f));
            }
        }

        private static void Draw(StageStickerLayer layer)
        {
            var t = layer.transform;
            DrawStampPreview(layer);
            for (var i = 0; i < layer.placements.Count; i++)
            {
                var p = layer.placements[i];
                if (p == null)
                {
                    continue;
                }

                var center = t.TransformPoint(p.center);
                var normal = t.TransformDirection(p.normal);
                var selected = i == Selected;
                Handles.color = selected ? new Color(1f, 0.85f, 0.2f, 1f) : (p.handEdited ? new Color(0.6f, 1f, 0.8f, 0.9f) : new Color(1f, 1f, 1f, 0.7f));
                Handles.DrawWireDisc(center, normal, p.size * 0.5f, selected ? 3f : 1f);
                if (selected)
                {
                    Handles.Label(center + t.TransformDirection(Vector3.up) * (p.size * 0.6f), "Q/E 回す・[ ] 大きさ・Delete 消す", EditorStyles.whiteBoldLabel);
                }
            }
        }

        // 1枚ずつ貼るとき: マウスの下に、クリックすると貼られる大きさの丸と絵柄の名前を出す（シールの上なら出さない＝クリックは「選ぶ」）。
        private static void DrawStampPreview(StageStickerLayer layer)
        {
            if (!layer.handOnly || GUIUtility.hotControl != 0)
            {
                return;
            }

            var mouse = Event.current.mousePosition;
            UpdateScreenPoints(layer);
            if (StickerPick.Nearest(ScreenPoints, mouse, PickPixels) >= 0 || !MouseOnSurface(layer, mouse, out var point, out var normal))
            {
                return;
            }

            var design = AddDesign(layer);
            if (design == null)
            {
                return;
            }

            var t = layer.transform;
            var center = t.TransformPoint(point);
            var n = t.TransformDirection(normal);
            var size = Mathf.Max(0.05f, design.sizeMeters) * layer.sizeScale;
            Handles.color = new Color(1f, 0.55f, 0.85f, 0.95f);
            Handles.DrawWireDisc(center, n, size * 0.5f, 2f);
            Handles.Label(center + t.TransformDirection(Vector3.up) * (size * 0.6f),
                $"クリックで貼る: {(string.IsNullOrEmpty(design.displayName) ? "（名前なし）" : design.displayName)}", EditorStyles.whiteBoldLabel);
        }
    }
}
