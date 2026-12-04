using UnityEngine;

namespace Qiling
{
    public sealed class RapidArrowWake : MonoBehaviour
    {
        const float TrailLifetime = .105f;
        const float SampleInterval = .048f;
        const float EchoLifetime = .067f;

        [SerializeField] SpriteRenderer arrow;
        [SerializeField] SpriteRenderer stockTrail;
        [SerializeField] Material trailMaterial;

        TrailRenderer trail;
        SpriteRenderer echo;
        Vector3 samplePosition, echoPosition;
        Quaternion sampleRotation, echoRotation;
        float sampleAt, echoAt = float.NegativeInfinity;
        bool flying;
        public int LaunchEventIndex { get; private set; } = -1;

        public void BeginFlight(int eventIndex)
        {
            LaunchEventIndex = eventIndex;
            flying = true;
            stockTrail.enabled = false;
            samplePosition = arrow.transform.position;
            sampleRotation = arrow.transform.rotation;
            sampleAt = Time.unscaledTime;

            var tail = new GameObject("Fletching wind", typeof(TrailRenderer));
            tail.layer = arrow.gameObject.layer;
            tail.transform.SetParent(transform, false);
            tail.transform.localPosition = new Vector3(-1.29f, 0, .02f);
            trail = tail.GetComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.sortingLayerID = arrow.sortingLayerID;
            trail.sortingOrder = arrow.sortingOrder - 2;
            trail.time = TrailLifetime;
            trail.minVertexDistance = .035f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, .058f), new Keyframe(.44f, .035f), new Keyframe(1, 0));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(.67f, .94f, .91f), 0),
                    new GradientColorKey(new Color(.25f, .76f, .81f), 1) },
                alphaKeys = new[] { new GradientAlphaKey(.66f, 0),
                    new GradientAlphaKey(.38f, .46f), new GradientAlphaKey(0, 1) }
            };

            var afterimage = new GameObject("Arrow afterimage", typeof(SpriteRenderer));
            afterimage.layer = arrow.gameObject.layer;
            afterimage.transform.SetParent(transform, false);
            afterimage.transform.localScale = Vector3.Scale(arrow.transform.localScale, new Vector3(.64f, .90f, 1));
            echo = afterimage.GetComponent<SpriteRenderer>();
            echo.sprite = arrow.sprite;
            echo.sharedMaterial = arrow.sharedMaterial;
            echo.sortingLayerID = arrow.sortingLayerID;
            echo.sortingOrder = arrow.sortingOrder - 1;
            echo.enabled = false;
        }

        void LateUpdate()
        {
            if (echo == null) return;
            float now = Time.unscaledTime;
            if (flying) SampleEcho(now);

            float remaining = 1 - Mathf.Clamp01((now - echoAt) / EchoLifetime);
            echo.enabled = remaining > 0;
            if (!echo.enabled) return;
            echo.transform.SetPositionAndRotation(echoPosition, echoRotation);
            echo.color = new Color(.76f, .93f, .90f, .22f * remaining);
        }

        void SampleEcho(float now)
        {
            if (now - sampleAt < SampleInterval) return;
            var current = arrow.transform.position;
            float distance = Vector3.Distance(current, samplePosition);
            const float echoGap = .88f;
            if (distance < echoGap) return;
            // Sample a point on the already traversed segment, including when a render frame was missed.
            float back = echoGap / distance;
            echoPosition = Vector3.Lerp(current, samplePosition, back);
            echoRotation = Quaternion.Slerp(arrow.transform.rotation, sampleRotation, back);
            echoAt = now;
            samplePosition = current;
            sampleRotation = arrow.transform.rotation;
            sampleAt = now;
        }

        public void EndFlight()
        {
            SampleEcho(Time.unscaledTime);
            flying = false;
            arrow.enabled = false;
            trail.emitting = false;
            Destroy(gameObject, Mathf.Max(TrailLifetime, EchoLifetime) + .02f);
        }
    }
}
