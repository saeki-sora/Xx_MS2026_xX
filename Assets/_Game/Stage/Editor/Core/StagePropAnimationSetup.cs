using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// 背景オブジェクトに「アニメ再生」（StagePropAnimation）を付け外しする。
    /// モデルのアセット（FBX）からアニメを探し、アニメの骨の名前がそろう所（モデルの根元）に Animator を用意する。
    /// </summary>
    public static class StagePropAnimationSetup
    {
        private const string PreviewClipPrefix = "__preview__";
        private const int MaxPathsToCheck = 64;

        /// <summary>この物のモデル（元の FBX / Prefab）に入っているアニメ。</summary>
        public static List<AnimationClip> FindClips(StageProp prop)
        {
            var clips = new List<AnimationClip>();
            var path = SourceAssetPath(prop);
            if (string.IsNullOrEmpty(path))
            {
                return clips;
            }

            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith(PreviewClipPrefix))
                {
                    clips.Add(clip);
                }
            }

            return clips;
        }

        /// <summary>スタジオに「動き」の欄を出すか（アニメが入っているか、もう付いているか）。</summary>
        public static bool CanAnimate(StageProp prop)
        {
            return prop != null && (prop.TryGetComponent<StagePropAnimation>(out _) || FindClips(prop).Count > 0);
        }

        /// <summary>アニメ再生を付ける（もう付いていれば、アニメと当てる先を合わせ直す）。アニメが無ければ null。</summary>
        public static StagePropAnimation Enable(StageProp prop)
        {
            if (prop == null)
            {
                return null;
            }

            var clips = FindClips(prop);
            var existing = prop.GetComponent<StagePropAnimation>();
            var clip = existing != null && existing.clip != null && clips.Contains(existing.clip) ? existing.clip : clips.Count > 0 ? clips[0] : null;
            if (clip == null)
            {
                return null;
            }

            const string label = "アニメさせる";
            var animation = existing != null ? existing : Undo.AddComponent<StagePropAnimation>(prop.gameObject);
            Undo.RecordObject(animation, label);
            animation.clip = clip;
            animation.animator = EnsureAnimator(prop, clip, label);
            EditorUtility.SetDirty(animation);
            return animation;
        }

        /// <summary>アニメ再生を外す（モデルの Animator は FBX に元からある物なので残す）。</summary>
        public static void Disable(StageProp prop)
        {
            if (prop != null && prop.TryGetComponent<StagePropAnimation>(out var animation))
            {
                StagePropAnimationPreview.Stop();
                Undo.DestroyObjectImmediate(animation);
            }
        }

        /// <summary>モデルを差し替えたあと: 新しいモデルにアニメがあれば当て直し、無ければ外す。</summary>
        public static void RefitAfterModelChange(StageProp prop)
        {
            if (prop == null || !prop.TryGetComponent<StagePropAnimation>(out _))
            {
                return;
            }

            if (FindClips(prop).Count > 0)
            {
                Enable(prop);
            }
            else
            {
                Disable(prop);
                Debug.Log($"[StageStudio] {prop.name}: 新しいモデルにはアニメが無いので、アニメ再生を外しました。");
            }
        }

        /// <summary>
        /// 骨がモデルの中に無いか（「中の物を別々にする」で形だけ取り込まれた古い物）。
        /// 形のコピーが元の FBX の骨を指したままなので、アニメを当てても動かない。
        /// </summary>
        public static bool IsSkeletonMissing(StageProp prop)
        {
            if (prop == null || prop.modelRoot == null)
            {
                return false;
            }

            foreach (var skinned in prop.modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.rootBone != null && !skinned.rootBone.IsChildOf(prop.modelRoot))
                {
                    return true;
                }

                foreach (var bone in skinned.bones)
                {
                    if (bone == null || !bone.IsChildOf(prop.modelRoot))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 形だけの物を、元のモデル全体（骨ごと・FBX とのつながりも保つ）に入れ直し、アニメ再生を付ける。
        /// 見た目の位置・向き・大きさは今の形に合わせる。マテリアルが専用シェーダーなら入れ直した後も切り替える。
        /// </summary>
        public static StagePropAnimation ReimportWhole(StageProp prop)
        {
            var path = SourceAssetPath(prop);
            var asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prop == null || asset == null)
            {
                return null;
            }

            const string label = "骨ごと入れ直す";
            Undo.SetCurrentGroupName(label);
            var group = Undo.GetCurrentGroup();

            // 今の形が、モデル全体のどこにあたるか（例: group1/allMaster/group2/polySurface2）から、全体の根元を置く場所を逆算する。
            var old = prop.modelRoot;
            var node = string.IsNullOrEmpty(prop.sourceNodePath) ? asset.transform : asset.transform.Find(prop.sourceNodePath);
            var nodeInAsset = node != null ? asset.transform.worldToLocalMatrix * node.localToWorldMatrix : Matrix4x4.identity;
            var rootWorld = old != null ? old.localToWorldMatrix * nodeInAsset.inverse : prop.transform.localToWorldMatrix;
            var hadStageShader = old != null && StageMaterialConverter.CountUnconverted(prop) == 0;

            var model = StageModelImporter.InstantiateNode(asset, string.Empty);
            Undo.RegisterCreatedObjectUndo(model, label);
            StagePropComposer.ReplaceModel(prop, model, asset, string.Empty);

            var local = prop.visualRoot.worldToLocalMatrix * rootWorld;
            Undo.RecordObject(model.transform, label);
            model.transform.localPosition = local.GetColumn(3);
            model.transform.localRotation = local.rotation;
            model.transform.localScale = local.lossyScale;
            StagePropComposer.RebuildFootprint(prop);

            if (hadStageShader)
            {
                PropDetailPanel.ConvertMaterials(prop);
            }

            var animation = Enable(prop);
            Undo.CollapseUndoOperations(group);
            return animation;
        }

        /// <summary>アニメの骨の名前（パス）が一番多く見つかる所に Animator を用意する。</summary>
        private static Animator EnsureAnimator(StageProp prop, AnimationClip clip, string label)
        {
            var modelRoot = prop.modelRoot != null ? prop.modelRoot : prop.visualRoot != null ? prop.visualRoot : prop.transform;
            var host = FindHost(modelRoot, clip, out var matched);
            if (matched == 0)
            {
                Debug.LogWarning($"[StageStudio] {prop.name}: アニメ「{clip.name}」の骨がモデルの中に見つかりません。モデルを骨ごと入れ直してください。", prop);
            }
            if (host.TryGetComponent<Animator>(out var animator))
            {
                Undo.RecordObject(animator, label);
            }
            else
            {
                animator = Undo.AddComponent<Animator>(host.gameObject);
            }

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(animator);
            return animator;
        }

        /// <summary>モデルの中で、アニメの骨のパスが一番多く解決できる Transform（同じなら根元に近い方）。</summary>
        internal static Transform FindHost(Transform modelRoot, AnimationClip clip, out int matched)
        {
            var paths = new HashSet<string>();
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                paths.Add(binding.path);
                if (paths.Count >= MaxPathsToCheck)
                {
                    break;
                }
            }

            var best = modelRoot;
            var bestScore = -1;
            foreach (var candidate in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                var score = 0;
                foreach (var path in paths)
                {
                    if (path.Length > 0 && candidate.Find(path) != null)
                    {
                        score++;
                    }
                }

                if (score > bestScore)
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            matched = System.Math.Max(0, bestScore);
            return best;
        }

        private static string SourceAssetPath(StageProp prop)
        {
            if (prop == null)
            {
                return null;
            }

            if (prop.sourceModel != null)
            {
                var path = AssetDatabase.GetAssetPath(prop.sourceModel);
                if (!string.IsNullOrEmpty(path))
                {
                    return path;
                }
            }

            // 古い物で sourceModel が空でも、モデルが FBX の実体なら元をたどれる。
            if (prop.modelRoot != null && PrefabUtility.IsPartOfPrefabInstance(prop.modelRoot.gameObject))
            {
                var original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(prop.modelRoot.gameObject);
                return original != null ? AssetDatabase.GetAssetPath(original) : null;
            }

            return null;
        }
    }
}
