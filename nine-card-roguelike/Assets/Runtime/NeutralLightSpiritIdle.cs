using System.Collections;
using UnityEngine;

namespace Qiling
{
    public sealed class NeutralLightSpiritIdle : MonoBehaviour
    {
        const int BlinkFrameIndex = 3;

        [System.Serializable]
        public struct FrameNocks
        {
            public Sprite sprite;
            public Vector2 upperPixels, lowerPixels;
        }

        public PaperSpriteBook sequence;
        public PaperSpriteBook actions;
        [SerializeField, Min(1)] int blinkEveryNthLoop = 1;
        public SpriteRenderer artwork, shadow;
        public LineRenderer stringLine;
        [Tooltip("These two points use the sprite slice's bottom-left pixel origin.")]
        public FrameNocks[] nocks = System.Array.Empty<FrameNocks>();
        public Renderer[] actionRenderers;
        bool[] restore;
        PaperSpriteBook.Strip strip;
        PaperSpriteBook.Strip action;
        bool awaitingRelease;
        float began, blinkLength, plainLoop, cadenceLength;
        public bool Visible { get; private set; }
        public bool HasActions => isActiveAndEnabled && actions != null;
        public bool Defeated => action?.holdFinal == true;
        public string CurrentAction => action?.key ?? (Visible ? "idle" : null);
        public Vector3 ArrowOrigin => artwork.transform.TransformPoint(actions.Find("attack").launchPoint);

        public void BeginAttack() => BeginAction("attack");
        public void BeginBuff() => BeginAction("buff");
        public void BeginDefeat() => BeginAction("defeat");

        public IEnumerator ReleaseArrow()
        {
            if (!HasActions || Defeated) yield break;
            if (!awaitingRelease)
            {
                yield return FinishAction();
                if (!HasActions || Defeated) yield break;
                BeginAttack();
            }
            while (HasActions && awaitingRelease && Time.unscaledTime - began < action.releaseTime)
                yield return null;
            if (!HasActions || !awaitingRelease) yield break;
            awaitingRelease = false;
            began = Time.unscaledTime - action.releaseTime;
            ApplyFrame(action.At(action.releaseTime + .0001f));
        }

        public IEnumerator PlayAction(string key)
        {
            BeginAction(key);
            yield return FinishAction();
        }

        public IEnumerator FinishAction()
        {
            while (HasActions && action != null && Time.unscaledTime - began < action.Duration)
                yield return null;
        }

        public void EndCast()
        {
            if (awaitingRelease)
            {
                action = null;
                awaitingRelease = false;
                Show();
            }
        }

        void BeginAction(string key)
        {
            if (!HasActions || Defeated) return;
            var next = actions.Find(key);
            if (next == null || next.frames.Length == 0) return;
            if (!Visible) Show();
            action = next;
            awaitingRelease = key == "attack";
            began = Time.unscaledTime;
            ApplyFrame(action.frames[0].sprite);
        }

        public void Show()
        {
            if (action != null && Visible) return;
            strip = HasActions ? actions.Find("idle") : sequence != null ? sequence.Find("idle") : null;
            if (strip == null || strip.frames.Length == 0 || artwork == null) return;
            if (!Visible)
            {
                restore ??= new bool[actionRenderers.Length];
                for (int i = 0; i < actionRenderers.Length; i++)
                {
                    var renderer = actionRenderers[i];
                    if (renderer == null) continue;
                    restore[i] = renderer.enabled;
                    renderer.enabled = false;
                }
            }
            Visible = true;
            if (action == null)
            {
                PrepareCadence();
                began = Time.unscaledTime;
                ApplyFrame(strip.frames[0].sprite);
            }
            else Update();
            artwork.enabled = true;
            if (shadow != null) shadow.enabled = true;
        }

        public void Hide()
        {
            if (!Visible) return;
            Visible = false;
            artwork.enabled = false;
            if (shadow != null) shadow.enabled = false;
            if (stringLine != null) stringLine.enabled = false;
            for (int i = 0; i < actionRenderers.Length; i++)
                if (actionRenderers[i] != null) actionRenderers[i].enabled = restore[i];
        }

        void Update()
        {
            if (!Visible) return;
            if (action != null)
            {
                float elapsed = Time.unscaledTime - began;
                if (!awaitingRelease && !action.holdFinal && elapsed >= action.Duration)
                {
                    action = null;
                    Show();
                    return;
                }
                if (awaitingRelease) elapsed = Mathf.Min(elapsed, action.releaseTime - .0001f);
                var pose = action.At(elapsed);
                if (artwork.sprite != pose) ApplyFrame(pose);
                return;
            }
            var sprite = SampleIdle(Time.unscaledTime - began);
            if (artwork.sprite != sprite) ApplyFrame(sprite);
        }

        void PrepareCadence()
        {
            blinkLength = 0;
            if (HasActions || blinkEveryNthLoop <= 1 || strip.frames.Length <= BlinkFrameIndex) return;

            blinkLength = Mathf.Max(.01f, strip.frames[BlinkFrameIndex].seconds);
            plainLoop = strip.Duration - blinkLength;
            cadenceLength = plainLoop * blinkEveryNthLoop + blinkLength;
        }

        Sprite SampleIdle(float elapsed)
        {
            if (blinkLength <= 0) return strip.At(elapsed, true);

            float groupTime = Mathf.Repeat(elapsed, cadenceLength);
            float blinkLoopStart = plainLoop * (blinkEveryNthLoop - 1);
            if (groupTime >= blinkLoopStart) return strip.At(groupTime - blinkLoopStart);

            float plainTime = Mathf.Repeat(groupTime, plainLoop);
            for (int i = 0; i < strip.frames.Length; i++)
            {
                if (i == BlinkFrameIndex) continue;
                plainTime -= Mathf.Max(.01f, strip.frames[i].seconds);
                if (plainTime < 0) return strip.frames[i].sprite;
            }
            return strip.frames[strip.frames.Length - 1].sprite;
        }

        void ApplyFrame(Sprite sprite)
        {
            artwork.sprite = sprite;
            if (stringLine == null) return;
            foreach (var pair in nocks)
            {
                if (pair.sprite != sprite || sprite == null) continue;
                stringLine.SetPosition(0, InLineSpace(pair.upperPixels, sprite));
                stringLine.SetPosition(1, InLineSpace(pair.lowerPixels, sprite));
                stringLine.enabled = true;
                return;
            }
            stringLine.enabled = false;
        }

        Vector3 InLineSpace(Vector2 pixels, Sprite sprite)
        {
            Vector2 local = (pixels - sprite.pivot) / sprite.pixelsPerUnit;
            return stringLine.transform.InverseTransformPoint(artwork.transform.TransformPoint(local));
        }

        void OnEnable() => Show();
        void OnDisable() => Hide();
    }
}
