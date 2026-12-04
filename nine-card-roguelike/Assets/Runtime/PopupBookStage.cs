using System;
using UnityEngine;

namespace Qiling
{
    public sealed class PopupBookStage : MonoBehaviour
    {
        [SerializeField] Transform[] pages = Array.Empty<Transform>();
        [SerializeField] Transform[] scenery = Array.Empty<Transform>();
        [SerializeField] Transform[] unitMounts = Array.Empty<Transform>();
        [SerializeField, Min(0)] float duration = .78f;
        [SerializeField, Range(0, .24f)] float sceneryStagger = .055f;
        [SerializeField] AnimationCurve unfold = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [SerializeField] AnimationCurve lift = AnimationCurve.EaseInOut(.22f, 0, .95f, 1);
        Vector3[] pageScales, sceneryScales;
        Quaternion[] pageRotations;
        float elapsed;
        Action finished;
        public bool IsOpening { get; private set; }
        public Transform UnitMount(int index) => index >= 0 && index < unitMounts.Length ? unitMounts[index] : null;

        public void Begin(Action onFinished)
        {
            if (duration <= 0) { onFinished?.Invoke(); return; }
            pageScales = Capture(pages);
            pageRotations = new Quaternion[pages.Length];
            for (int i = 0; i < pages.Length; i++)
                if (pages[i] != null) pageRotations[i] = pages[i].localRotation;
            sceneryScales = Capture(scenery);
            elapsed = 0;
            finished = onFinished;
            IsOpening = true;
            Sample(0);
        }

        static Vector3[] Capture(Transform[] layers)
        {
            var values = new Vector3[layers.Length];
            for (int i = 0; i < layers.Length; i++)
                if (layers[i] != null) values[i] = layers[i].localScale;
            return values;
        }

        void Update()
        {
            if (!IsOpening) return;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Sample(t);
            if (t < 1) return;
            IsOpening = false;
            finished?.Invoke();
            finished = null;
        }

        void Sample(float t)
        {
            float spread = t >= 1 ? 1 : Mathf.Clamp01(unfold.Evaluate(t));
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] == null) continue;
                pages[i].localRotation = pageRotations[i] * Quaternion.Euler(0, (i % 2 == 0 ? -1 : 1) * (1-spread) * 87, 0);
                pages[i].localScale = Vector3.Scale(pageScales[i], new Vector3(1, .88f + .12f*spread, 1));
            }
            for (int i = 0; i < scenery.Length; i++)
            {
                if (scenery[i] == null) continue;
                float delay = Mathf.Min(.8f, i * sceneryStagger);
                float phase = Mathf.InverseLerp(delay, 1, t);
                float upright = Mathf.Lerp(.006f, 1, t >= 1 ? 1 : Mathf.Clamp01(lift.Evaluate(phase)));
                scenery[i].localScale = Vector3.Scale(sceneryScales[i], new Vector3(1, upright, 1));
            }
        }
    }
}
