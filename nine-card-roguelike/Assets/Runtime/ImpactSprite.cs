using UnityEngine;

namespace Qiling
{
    public sealed class ImpactSprite : MonoBehaviour
    {
        [SerializeField] SpriteRenderer artwork = null;
        [SerializeField, Min(.01f)] float duration = .32f;
        [SerializeField] AnimationCurve expansion = AnimationCurve.EaseInOut(0, .45f, 1, 1.2f);
        [SerializeField] AnimationCurve opacity = AnimationCurve.EaseInOut(0, 1, 1, 0);
        public PaperSpriteBook paintedBook;
        public string paintedStrip;
        PaperSpriteBook.Strip paintedFrames;
        Vector3 authoredScale;
        Color authoredColor;
        float elapsed;
        public void Tint(Color tint) => authoredColor *= tint;

        void Awake()
        {
            authoredScale = transform.localScale;
            if (artwork != null) authoredColor = artwork.color;
            if (paintedBook != null) paintedFrames = paintedBook.Find(paintedStrip);
        }

        void OnEnable()
        {
            elapsed = 0;
            Apply(0);
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            Apply(Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration)));
        }

        void Apply(float progress)
        {
            if (artwork == null) return;
            if (paintedFrames != null)
            {
                artwork.sprite = paintedFrames.At(progress * paintedFrames.Duration);
                artwork.color = authoredColor;
                return;
            }
            transform.localScale = authoredScale * expansion.Evaluate(progress);
            var color = authoredColor;
            color.a *= Mathf.Clamp01(opacity.Evaluate(progress));
            artwork.color = color;
        }
    }
}
