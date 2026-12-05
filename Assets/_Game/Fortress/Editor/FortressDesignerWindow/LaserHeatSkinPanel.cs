using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 「砲台配置」タブの「砲台の焼け」（2026-12-04 見本の案 A＋1）。
    /// 近づいているときは砲台が赤→白に焼けて火花、オーバーヒートで白く光って止まり「ボフッ」→黒焦げが冷めていく。
    /// 開いた瞬間はよく触る3つだけを見せ、演出欄と細かい設定は1段奥にしまう（Tool_UI_Analysis T2）。
    /// Play中は、試しに熱くする・オーバーヒートさせるボタンを出す。
    /// </summary>
    public static class LaserHeatSkinPanel
    {
        private const string EffectsKey = "Fortress.LaserHeatSkin.Effects";
        private const string DetailKey = "Fortress.LaserHeatSkin.Detail";

        private static readonly (string path, string label)[] MainFields =
        {
            ("heatLook.skinEnabled", "砲台を焼けさせる"),
            ("heatLook.skinGlowStrength", "焼ける光の強さ"),
            ("heatLook.charStrength", "黒焦げの濃さ")
        };

        private static readonly (string path, string label)[] EffectFields =
        {
            ("effects.heatSparks", "火花（危ない所を越えて撃っている間）"),
            ("effects.overheatBurst", "ボフッ（止まったあとに弾ける）"),
            ("effects.charEmbers", "燃えさし（黒焦げの間）")
        };

        private static readonly (string path, string label)[] DetailFields =
        {
            ("heatLook.skinGlowColors", "焼けの色（左＝危ない所、右＝直前）"),
            ("heatLook.skinHaloStrength", "まわりの床の光の強さ"),
            ("heatLook.skinHaloRadius", "まわりの床の光の半径（m）"),
            ("heatLook.skinShimmer", "光のゆらぎ（陽炎）"),
            ("heatLook.overheatFreezeSeconds", "オーバーヒートで止まる時間（秒）"),
            ("heatLook.overheatFlashStrength", "白い光の強さ"),
            ("heatLook.overheatFlashFadeSeconds", "白い光が消えるまで（秒）"),
            ("heatLook.charColor", "黒焦げの色"),
            ("heatLook.charEmberColor", "くすぶる火の色"),
            ("heatLook.charEmberGlow", "くすぶる火の明るさ"),
            ("effects.heatSparkIntervalStart", "火花の間隔（始め・秒）"),
            ("effects.heatSparkIntervalEnd", "火花の間隔（直前・秒）"),
            ("effects.charEmberInterval", "燃えさしの間隔（秒）")
        };

        private static readonly string[] PlayerLabels = { "P1", "P2", "P3", "P4" };

        private static SerializedObject _serialized;

        public static void Draw(LaserTuningConfig tuning)
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("砲台の焼け（赤く焼ける・ボフッと黒焦げ）", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(
                "熱が危ない所（点滅が始まる所）を越えると、砲台が 赤→白 に焼けて火花が散ります。" +
                "オーバーヒートすると白く光ったまま一瞬止まり、「ボフッ」と弾けて黒焦げになり、止まっている間に冷めて元の色に戻ります。" +
                "止まるのはその砲台の回転だけで、試合は止まりません。見た目だけの設定です。",
                MessageType.None);

            if (_serialized == null || _serialized.targetObject != tuning)
            {
                _serialized = new SerializedObject(tuning);
            }

            _serialized.Update();
            DrawFields(MainFields);
            DrawFoldout(EffectsKey, "演出（火花・ボフッ・燃えさし）", EffectFields);
            DrawFoldout(DetailKey, "詳しい設定", DetailFields);
            _serialized.ApplyModifiedProperties();

            DrawTryButtons();
        }

        private static void DrawFoldout(string key, string label, (string path, string label)[] fields)
        {
            var open = EditorGUILayout.Foldout(EditorPrefs.GetBool(key, false), label, true);
            EditorPrefs.SetBool(key, open);
            if (!open)
            {
                return;
            }

            using (new EditorGUI.IndentLevelScope())
            {
                DrawFields(fields);
            }
        }

        private static void DrawTryButtons()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("Play中は、ここで焼けを試せます。", EditorStyles.miniLabel);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                FortressEffectPreview.PreferredPlayer = EditorGUILayout.Popup(
                    Mathf.Clamp(FortressEffectPreview.PreferredPlayer, 0, PlayerLabels.Length - 1), PlayerLabels, GUILayout.Width(52));

                var turret = FindTurret(FortressEffectPreview.PreferredPlayer);
                using (new EditorGUI.DisabledScope(turret == null || turret.IsReplica))
                {
                    if (GUILayout.Button(new GUIContent("危ない所まで熱くする", "熱を 95% にします。握っていないとすぐ冷めるので、握りながら押すと焼けと火花が見られます。")))
                    {
                        turret.DebugSetHeat01(0.95f);
                    }

                    if (GUILayout.Button(new GUIContent("オーバーヒートさせる", "今すぐオーバーヒートさせます（止め → ボフッ → 黒焦げ → 冷める）。")))
                    {
                        turret.DebugOverheat();
                    }
                }
            }
        }

        private static LaserTurret FindTurret(int player)
        {
            foreach (var turret in Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret.playerIndex == player)
                {
                    return turret;
                }
            }

            return null;
        }

        private static void DrawFields((string path, string label)[] fields)
        {
            foreach (var field in fields)
            {
                var property = _serialized.FindProperty(field.path);
                if (property != null)
                {
                    EditorGUILayout.PropertyField(property, new GUIContent(field.label, property.tooltip), true);
                }
            }
        }
    }
}
