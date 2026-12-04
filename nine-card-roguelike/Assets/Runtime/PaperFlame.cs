using UnityEngine;

namespace Qiling
{
    public sealed class PaperFlame : MonoBehaviour
    {
        [SerializeField] SpriteRenderer flame = null;
        [SerializeField, Range(0, .2f)] float amplitude = .065f;
        [SerializeField, Min(.1f)] float speed = 7;
        Vector3 rest;
        Color tint;

        void Awake()
        {
            if (flame == null) { enabled = false; return; }
            rest = flame.transform.localScale;
            tint = flame.color;
        }

        void Update()
        {
            float t = Time.unscaledTime * speed;
            float sway = (Mathf.Sin(t) + .4f*Mathf.Sin(t*1.67f)) * amplitude;
            flame.transform.localScale = Vector3.Scale(rest, new Vector3(1-.45f*sway, 1+sway, 1));
            var color = tint;
            color.a *= Mathf.Clamp01(.95f + sway);
            flame.color = color;
        }
    }
}
