using System;
using UnityEngine;

namespace Qiling
{
    public sealed class PaperFlurry : MonoBehaviour
    {
        [Serializable] public struct Flake
        {
            public SpriteRenderer sprite;
            public Vector2 velocity;
            public float spin;
        }
        [SerializeField] Flake[] flakes = Array.Empty<Flake>();
        [SerializeField, Min(.02f)] float duration = .33f;
        [SerializeField] float gravity = 1.8f;
        Vector3[] positions;
        Quaternion[] rotations;
        Color[] colors;
        float time;
        public void Tint(Color tint)
        {
            if (colors == null) return;
            for (int i=0; i<colors.Length; i++) colors[i] *= tint;
        }

        void Awake()
        {
            positions = new Vector3[flakes.Length]; rotations = new Quaternion[flakes.Length]; colors = new Color[flakes.Length];
            for (int i = 0; i < flakes.Length; i++)
            {
                var sprite = flakes[i].sprite;
                if (sprite == null) continue;
                positions[i] = sprite.transform.localPosition;
                rotations[i] = sprite.transform.localRotation;
                colors[i] = sprite.color;
            }
        }

        void Update()
        {
            time = Mathf.Min(time + Time.unscaledDeltaTime, duration);
            float phase = Mathf.Clamp01(time / Mathf.Max(.02f, duration));
            for (int i = 0; i < flakes.Length; i++)
            {
                var flake = flakes[i];
                if (flake.sprite == null) continue;
                var visual = flake.sprite.transform;
                visual.localPosition = positions[i] + (Vector3)(flake.velocity*time - Vector2.up*(gravity*time*time*.5f));
                visual.localRotation = rotations[i] * Quaternion.Euler(0, 0, flake.spin * phase);
                var color = colors[i]; color.a *= 1 - phase*phase; flake.sprite.color = color;
            }
        }
    }
}
