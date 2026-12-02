using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// デザイナーの絵でボスの体を組み立てて描く（<see cref="BossArtSettings"/>。2026-11-27）。<see cref="BossActor"/> の子に作る。
    /// 重なり順: 体（口を閉じた／開けた）→ 足（少しずつ揺らす）→ … 目玉（部位）… → まわりのエフェクト（一番上。デザイナーさんの指定）。
    /// 目玉と舌は別の係（<see cref="BossPart"/>・<see cref="BossTongue"/>）が描く。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossBodyView : MonoBehaviour
    {
        internal const int BodyOrder = 1;
        internal const int LegOrder = 2;
        internal const int AuraOrder = 9;

        private readonly List<(Transform pivot, SpriteRenderer renderer, BossArtLayer layer, float phase)> _legs =
            new List<(Transform, SpriteRenderer, BossArtLayer, float)>();

        private BossArtSettings _art;
        private float _radius;
        private Transform _bodyPivot;
        private SpriteRenderer _body;
        private float _bodyScale;
        private Transform _auraPivot;
        private SpriteRenderer _aura;
        private float _auraScale;

        public static BossBodyView Create(Transform parent, BossArtSettings art, float radius)
        {
            var go = new GameObject("BodyArt");
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var view = go.AddComponent<BossBodyView>();
            view.Build(art, radius);
            return view;
        }

        private void Build(BossArtSettings art, float radius)
        {
            _art = art;
            _radius = radius;

            _bodyPivot = new GameObject("Body").transform;
            _bodyPivot.SetParent(transform, false);
            _bodyPivot.localPosition = new Vector3(art.bodyOffset.x * radius, art.bodyOffset.y * radius, 0.02f);
            _body = _bodyPivot.gameObject.AddComponent<SpriteRenderer>();
            _body.sprite = art.bodyMouthClosed;
            _body.sortingOrder = BodyOrder;
            _bodyScale = WidthScale(art.bodyMouthClosed, art.bodyWidth * radius);

            var i = 0;
            foreach (var layer in art.legs ?? new List<BossArtLayer>())
            {
                if (layer == null || !layer.HasSprite)
                {
                    continue;
                }

                // 足は上の端（付け根）を中心に揺らす。
                var height = HeightOf(layer.sprite, layer.width * radius);
                var pivot = new GameObject($"Leg{i}").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(layer.offset.x * radius, layer.offset.y * radius + height * 0.5f, 0.01f);
                var child = new GameObject("Sprite");
                child.transform.SetParent(pivot, false);
                child.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);
                child.transform.localScale = Vector3.one * WidthScale(layer.sprite, layer.width * radius);
                var renderer = child.AddComponent<SpriteRenderer>();
                renderer.sprite = layer.sprite;
                renderer.sortingOrder = LegOrder;
                _legs.Add((pivot, renderer, layer, i * 1.7f));
                i++;
            }

            if (art.aura != null && art.aura.HasSprite)
            {
                _auraPivot = new GameObject("Aura").transform;
                _auraPivot.SetParent(transform, false);
                _auraPivot.localPosition = new Vector3(art.aura.offset.x * radius, art.aura.offset.y * radius, -0.05f);
                _aura = _auraPivot.gameObject.AddComponent<SpriteRenderer>();
                _aura.sprite = art.aura.sprite;
                _aura.sortingOrder = AuraOrder;
                _auraScale = WidthScale(art.aura.sprite, art.aura.width * radius);
            }

            Tick(false, 1f, 0f);
        }

        /// <summary>毎フレーム: 口の絵・息をするふくらみ・足の揺れ・まわりのエフェクトの脈・透明度・ふるえ（度）。</summary>
        public void Tick(bool mouthOpen, float alpha, float wobbleDegrees)
        {
            var t = Time.time;
            if (_body != null)
            {
                var sprite = mouthOpen && _art.bodyMouthOpen != null ? _art.bodyMouthOpen : _art.bodyMouthClosed;
                if (_body.sprite != sprite)
                {
                    _body.sprite = sprite;
                }

                // ぷるぷる（ゆっくり息をするように少しふくらむ）。
                var breathe = 1f + 0.012f * Mathf.Sin(t * 2.2f);
                _bodyPivot.localScale = new Vector3(breathe, 2f - breathe, 1f) * _bodyScale;
                _body.color = new Color(1f, 1f, 1f, alpha);
            }

            transform.localRotation = Quaternion.Euler(0f, 0f, wobbleDegrees);

            foreach (var (pivot, renderer, layer, phase) in _legs)
            {
                var angle = layer.wiggleDegrees * Mathf.Sin(t * layer.wigglePerSecond * Mathf.PI * 2f + phase);
                pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
                renderer.color = new Color(1f, 1f, 1f, alpha);
            }

            if (_aura != null)
            {
                var pulse = 1f + _art.auraPulse * Mathf.Sin(t * 3.1f);
                _auraPivot.localScale = Vector3.one * (_auraScale * pulse);
                _aura.color = new Color(1f, 1f, 1f, alpha * (0.82f + 0.18f * Mathf.Sin(t * 5.3f)));
            }
        }

        private static float WidthScale(Sprite sprite, float width) =>
            sprite != null && sprite.bounds.size.x > 1e-4f ? width / sprite.bounds.size.x : 1f;

        private static float HeightOf(Sprite sprite, float width) =>
            sprite != null && sprite.bounds.size.x > 1e-4f ? width * sprite.bounds.size.y / sprite.bounds.size.x : width;
    }
}
