using System.Linq;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>「砲台配置」タブ。シーン内の砲台一覧と、共有チューニング設定の即時編集を提供する。</summary>
    public sealed class TurretsTabView : VisualElement
    {
        private readonly IMGUIContainer _imgui;

        public TurretsTabView()
        {
            AddToClassList("fd-tab-content");
            _imgui = new IMGUIContainer(OnIMGUI);
            Add(_imgui);
        }

        public void Refresh()
        {
            _imgui.MarkDirtyRepaint();
        }

        private void OnIMGUI()
        {
            EditorGUILayout.LabelField("シーン内の砲台", EditorStyles.boldLabel);

            var controller = Object.FindFirstObjectByType<FortressLayoutController>();
            if (controller == null)
            {
                EditorGUILayout.HelpBox(
                    "シーンに FortressLayoutController が見つかりません。「はじめに」タブのテストシーン生成、" +
                    "または手動でGameObjectに FortressLayoutController を追加してください。",
                    MessageType.Warning);
                return;
            }

            controller.EnsureTurrets();
            var turrets = (controller.turrets ?? System.Array.Empty<LaserTurret>())
                .Where(t => t != null)
                .OrderBy(t => t.playerIndex)
                .ToArray();

            if (turrets.Length == 0)
            {
                EditorGUILayout.HelpBox("砲台(LaserTurret)が1つも見つかりません。", MessageType.Warning);
            }

            foreach (var turret in turrets)
            {
                DrawTurretRow(turret);
            }

            if (controller.HasDuplicatePlayerIndex())
            {
                EditorGUILayout.HelpBox("Player Indexが重複している砲台があります。0-3が一意になるよう調整してください。", MessageType.Warning);
            }

            EditorGUILayout.Space(6);
            DrawVisualSection(turrets);

            EditorGUILayout.Space(12);
            DrawSharedTuningSection(turrets);
        }

        private static void DrawTurretRow(LaserTurret turret)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawTurretHeader(turret);
                DrawRotationRow(turret);
            }
        }

        private static readonly string[] DirectionLabels = { "時計回り", "反時計回り" };

        private static void DrawRotationRow(LaserTurret turret)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(20);

                EditorGUI.BeginChangeCheck();
                var auto = EditorGUILayout.ToggleLeft(
                    new GUIContent("自動回転", "OFFなら初期の向きのまま固定します。"), turret.autoRotate, GUILayout.Width(80));
                var direction = EditorGUILayout.Popup((int)turret.rotationDirection, DirectionLabels, GUILayout.Width(90));
                EditorGUILayout.LabelField(new GUIContent("速度倍率", "この砲台だけの回転速度の倍率。"), GUILayout.Width(56));
                var scale = EditorGUILayout.FloatField(turret.rotationSpeedScale, GUILayout.Width(44));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(turret, "Edit Turret Rotation");
                    turret.autoRotate = auto;
                    turret.rotationDirection = (TurretRotationDirection)direction;
                    turret.rotationSpeedScale = Mathf.Max(0f, scale);
                    EditorUtility.SetDirty(turret);
                }

                if (Application.isPlaying)
                {
                    EditorGUILayout.LabelField(
                        $"回転 {turret.CurrentRotationSpeed:0}°/秒 (x{turret.CurrentRotationMultiplier:0.00})  向き {turret.AimAngleDegrees:0}°",
                        EditorStyles.miniLabel);
                }
            }
        }

        private static void DrawTurretHeader(LaserTurret turret)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var color = FortressColors.PlayerColor(turret.playerIndex);
                var prevColor = GUI.color;
                GUI.color = color;
                GUILayout.Box(GUIContent.none, GUILayout.Width(14), GUILayout.Height(14));
                GUI.color = prevColor;

                EditorGUILayout.LabelField($"Player {turret.playerIndex}", GUILayout.Width(70));
                EditorGUILayout.LabelField(turret.name, GUILayout.Width(140));

                var pos = turret.transform.position;
                EditorGUILayout.LabelField($"({pos.x:0.00}, {pos.y:0.00})", GUILayout.Width(120));

                if (Application.isPlaying)
                {
                    EditorGUILayout.LabelField(turret.State.ToString(), GUILayout.Width(90));
                }

                if (GUILayout.Button("シーンで選択", GUILayout.Width(90)))
                {
                    Selection.activeGameObject = turret.gameObject;
                    SceneView.lastActiveSceneView?.FrameSelected();
                }
            }
        }

        private static void DrawVisualSection(LaserTurret[] turrets)
        {
            EditorGUILayout.HelpBox(
                "砲台の見た目は、体（本体のSpriteRenderer）・Barrel（砲身）・Muzzle（レーザーの発射位置）の3つで構成しています。" +
                "本番の絵に差し替えるときは、SpriteRendererの絵を入れ替え、Muzzleを砲身の先端に合わせてください。",
                MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("仮の見た目を作成（足りない部分だけ）", "既にあるパーツには触りません。")))
                {
                    foreach (var turret in turrets)
                    {
                        TurretVisualFactory.EnsureVisual(turret, false);
                    }
                }

                if (GUILayout.Button(new GUIContent("仮の見た目を作り直す", "砲身とMuzzleを削除して、仮の見た目で作り直します。")))
                {
                    foreach (var turret in turrets)
                    {
                        TurretVisualFactory.EnsureVisual(turret, true);
                    }
                }
            }
        }

        private static SerializedObject _tuningSerialized;

        private static readonly (string path, string label)[] RotationFields =
        {
            ("rotationSpeedDegPerSec", "通常の回転速度(度/秒)"),
            ("firingRotationMultiplierCurve", "射出中の速度倍率（横=強さ 縦=倍率）"),
            ("weakGripRotationBoost", "弱く握っている間は速く回す"),
            ("weakGripThreshold01", "弱く握る境目（握力0-1）"),
            ("weakGripRotationMultiplier", "弱く握っている間の速度倍率"),
            ("chargingRotationMultiplier", "チャージ中の速度倍率"),
            ("overheatedRotationMultiplier", "オーバーヒート中の速度倍率"),
            ("rotationResponse", "速度変化の追従の速さ")
        };

        private static readonly (string path, string label)[] AimFields =
        {
            ("showAimIndicator", "照準線を表示"),
            ("aimIndicatorLength", "照準線の長さ"),
            ("aimIndicatorWidth", "照準線の太さ"),
            ("aimIndicatorAlpha", "照準線の濃さ")
        };

        private static void DrawRotationAndAim(LaserTuningConfig tuning)
        {
            if (_tuningSerialized == null || _tuningSerialized.targetObject != tuning)
            {
                _tuningSerialized = new SerializedObject(tuning);
            }

            _tuningSerialized.Update();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("回転（自動で360度）", EditorStyles.miniBoldLabel);
            DrawSerializedFields(_tuningSerialized, RotationFields);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("照準表示", EditorStyles.miniBoldLabel);
            DrawSerializedFields(_tuningSerialized, AimFields);

            _tuningSerialized.ApplyModifiedProperties();
        }

        private static void DrawSerializedFields(SerializedObject serialized, (string path, string label)[] fields)
        {
            foreach (var field in fields)
            {
                var property = serialized.FindProperty(field.path);
                if (property != null)
                {
                    EditorGUILayout.PropertyField(property, new GUIContent(field.label, property.tooltip));
                }
            }
        }

        private static void DrawSharedTuningSection(LaserTurret[] turrets)
        {
            EditorGUILayout.LabelField("レーザー・熱チューニング", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "ここでの変更は選択中の Laser Tuning Config アセットそのものを書き換えます。" +
                "同じアセットを参照している砲台すべてに即反映されます。",
                MessageType.None);

            var tuning = turrets.Select(t => t.tuning).FirstOrDefault(t => t != null);
            tuning = (LaserTuningConfig)EditorGUILayout.ObjectField(
                new GUIContent("対象の Laser Tuning Config"), tuning, typeof(LaserTuningConfig), false);

            if (tuning == null)
            {
                return;
            }

            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField("チャージ発射", EditorStyles.miniBoldLabel);
            var chargeEnabled = EditorGUILayout.Toggle(
                new GUIContent("チャージ発射を使う", "OFFなら、握った瞬間からレーザーが出る（初期の方式）。"),
                tuning.chargeToFireEnabled);
            EditorGUI.BeginDisabledGroup(!chargeEnabled);
            var chargeSeconds = EditorGUILayout.FloatField(
                new GUIContent("チャージ時間(秒)", "この秒数だけ最大握力をキープし続けると発射が始まる。"), tuning.chargeToFireSeconds);
            var chargeThreshold = EditorGUILayout.Slider(
                new GUIContent("チャージ判定しきい値", "この割合以上の握力をキープしている間だけチャージが進む。1.0で完全な最大握力のみ。"),
                tuning.chargeGripThreshold01, 0f, 1f);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("太さ・熱", EditorStyles.miniBoldLabel);
            var fullPowerGrip = EditorGUILayout.Slider(
                new GUIContent("最大出力になる握力", "この握力で太さ・熱が最大になる。これより強く握っても同じ。1.0で握力いっぱいのときだけ最大。"),
                tuning.fullPowerGrip01, 0.1f, 1f);
            var minThickness = EditorGUILayout.FloatField(
                new GUIContent("最小の太さ", "握力0のときのレーザーの太さ。"), tuning.minThickness);
            var maxThickness = EditorGUILayout.FloatField(
                new GUIContent("最大の太さ", "「最大出力になる握力」のときのレーザーの太さ。"), tuning.maxThickness);
            var heatGain = EditorGUILayout.FloatField(
                new GUIContent("熱上昇係数", "熱 = 握力^2 × この値 × 時間、で積分される。"), tuning.heatGainPerSecond);
            var heatCooling = EditorGUILayout.FloatField(
                new GUIContent("熱冷却速度", "握っていない間、熱が下がる速度(熱量/秒)。"), tuning.heatCoolingPerSecond);
            var overheatThreshold = EditorGUILayout.FloatField(
                new GUIContent("オーバーヒートしきい値", "この熱量に達すると沈黙する。"), tuning.overheatThreshold);
            var silenceDuration = EditorGUILayout.FloatField(
                new GUIContent("沈黙時間(秒)", "オーバーヒート後、再び発射できるまでの時間。"), tuning.overheatSilenceDuration);
            var infiniteRange = EditorGUILayout.Toggle(
                new GUIContent("射程を無限にする", "ONなら敵が動ける範囲（ステージ）の端まで届く。下の射程はそのときの最低の長さ。"), tuning.infiniteRange);
            var range = EditorGUILayout.FloatField(
                new GUIContent(infiniteRange ? "射程（最低）" : "射程", infiniteRange ? "無限のときも、これより短くはならない。ボス戦の並び方の計算にも使う。" : "レーザーが届く最大距離。"), tuning.range);
            var maxDamage = EditorGUILayout.FloatField(
                new GUIContent("最大秒間ダメージ", "太さ最大時の秒間ダメージ。太さに比例してスケールする。"), tuning.maxDamagePerSecond);
            var pierce = EditorGUILayout.Toggle(
                new GUIContent("敵を貫通する", "ONならレーザー上の敵全員にダメージ。OFFなら最初の1体だけ。"), tuning.pierceEnemies);
            var maxPierce = EditorGUILayout.IntField(
                new GUIContent("貫通数の上限", "砲台に近い順にこの数だけ当てる。0なら無制限。"), tuning.maxPierceCount);
            var obstacleMultiplier = EditorGUILayout.FloatField(
                new GUIContent("障害物へのダメージ倍率", "破壊可能な障害物へのダメージ倍率。1で敵と同じ。"), tuning.obstacleDamageMultiplier);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(tuning, "Edit Laser Tuning Config");
                tuning.chargeToFireEnabled = chargeEnabled;
                tuning.chargeToFireSeconds = Mathf.Max(0f, chargeSeconds);
                tuning.chargeGripThreshold01 = Mathf.Clamp01(chargeThreshold);
                tuning.fullPowerGrip01 = Mathf.Clamp(fullPowerGrip, 0.1f, 1f);
                tuning.minThickness = Mathf.Max(0f, minThickness);
                tuning.maxThickness = Mathf.Max(0f, maxThickness);
                tuning.heatGainPerSecond = Mathf.Max(0f, heatGain);
                tuning.heatCoolingPerSecond = Mathf.Max(0f, heatCooling);
                tuning.overheatThreshold = Mathf.Max(0.01f, overheatThreshold);
                tuning.overheatSilenceDuration = Mathf.Max(0f, silenceDuration);
                tuning.infiniteRange = infiniteRange;
                tuning.range = Mathf.Max(0.1f, range);
                tuning.maxDamagePerSecond = Mathf.Max(0f, maxDamage);
                tuning.obstacleDamageMultiplier = Mathf.Max(0f, obstacleMultiplier);
                tuning.pierceEnemies = pierce;
                tuning.maxPierceCount = Mathf.Max(0, maxPierce);
                EditorUtility.SetDirty(tuning);
            }

            DrawRotationAndAim(tuning);
            LaserEffectsPanel.Draw(tuning);
            LaserLookPanel.Draw(tuning, turrets);
            LaserHeatLookPanel.Draw(tuning);
            LaserHeatSkinPanel.Draw(tuning);
            LaserLightPanel.Draw(tuning);

            EditorGUILayout.Space(4);
            if (GUILayout.Button("この設定が未割り当ての砲台に適用"))
            {
                foreach (var turret in turrets)
                {
                    if (turret.tuning == null)
                    {
                        Undo.RecordObject(turret, "Assign Laser Tuning Config");
                        turret.tuning = tuning;
                    }
                }
            }
        }
    }
}
