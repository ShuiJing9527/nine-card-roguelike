using System.Collections;
using UnityEngine;

namespace Qiling
{
    public sealed class PaperSpritePlayer : MonoBehaviour
    {
        public PaperSpriteBook book;
        public SpriteRenderer artwork;
        public bool authoredSlime;
        [Tooltip("Rainbow uses palette-specific painted strips and transition sprites.")]
        public bool rainbow;
        [Tooltip("Adds an offset to this unit's idle beat, in seconds.")]
        public float idleOffset;

        int phase;
        string phaseTransition;
        float phaseAt, idleAt, releaseAt;
        int revision;
        bool idling;
        bool flip;
        PaperSpriteBook.Strip held, releaseStrip;
        PaperSpriteBook.Strip slimeAction;
        float slimeActionAt;
        bool awaitingLanding;
        int slimeHitAction = -1;
        public string CurrentStrip { get; private set; }
        public bool IsDrawn { get; private set; }
        public bool HasAim => held != null;
        public bool SlimeDefeated => slimeAction?.holdFinal == true;
        public bool AwaitingLanding => awaitingLanding;

        public void BeginSlimeAttack()
        {
            if (BeginSlimeAction("attack")) awaitingLanding = true;
        }

        public void BeginSlimeHit(int action)
        {
            if (action == slimeHitAction || awaitingLanding || slimeAction?.key == "hit") return;
            if (BeginSlimeAction("hit")) slimeHitAction = action;
        }

        public void BeginSlimeDefeat() => BeginSlimeAction("defeat");

        bool BeginSlimeAction(string key)
        {
            if (!authoredSlime || SlimeDefeated || !isActiveAndEnabled) return false;
            var strip = Get(key);
            if (strip == null) return false;
            awaitingLanding = false;
            slimeAction = strip;
            slimeActionAt = Time.unscaledTime;
            Put(strip, 0);
            return true;
        }

        public IEnumerator LandSlimeAttack()
        {
            while (awaitingLanding && Time.unscaledTime - slimeActionAt < slimeAction.landingTime)
                yield return null;
            if (!awaitingLanding) yield break;
            awaitingLanding = false;
            slimeActionAt = Time.unscaledTime - slimeAction.landingTime;
            Put(slimeAction, slimeAction.landingTime + .0001f);
        }

        public IEnumerator FinishSlimeAction()
        {
            awaitingLanding = false;
            while (slimeAction != null && Time.unscaledTime - slimeActionAt < slimeAction.Duration)
                yield return null;
            if (SlimeDefeated) Put(slimeAction, slimeAction.Duration);
        }

        public Vector3 LaunchPoint(Transform fallback)
        {
            if (held == null) return fallback.position;
            var point = held.launchPoint;
            if (flip) point.x = -point.x;
            return artwork.transform.TransformPoint(point);
        }

        PaperSpriteBook.Strip Get(string key)
        {
            if (!rainbow) return book.Find(key);
            var strip = book.Find(phase + "-" + key) ?? book.Find(key);
            if (strip != null) return strip;
            // A move can finish on the snapshot that changes the palette.
            for (int palette = 0; palette < 3; palette++)
            {
                strip = book.Find(palette + "-" + key);
                if (strip != null) return strip;
            }
            return null;
        }

        void Put(PaperSpriteBook.Strip strip, float time, bool loop = false)
        {
            if (strip == null || artwork == null) return;
            CurrentStrip = strip.key;
            artwork.sprite = strip.At(time, loop);
            artwork.flipX = flip;
        }

        public void Idle()
        {
            if (SlimeDefeated) return;
            revision++;
            held = null;
            releaseStrip = null;
            IsDrawn = false;
            flip = false;
            idling = true;
            idleAt = Time.unscaledTime;
            Update();
        }

        void Update()
        {
            if (book == null) return;
            if (slimeAction != null)
            {
                float elapsed = Time.unscaledTime - slimeActionAt;
                if (awaitingLanding) elapsed = Mathf.Min(elapsed, slimeAction.landingTime - .0001f);
                if (SlimeDefeated || elapsed < slimeAction.Duration)
                {
                    Put(slimeAction, elapsed);
                    return;
                }
                slimeAction = null;
                Idle();
                return;
            }
            if (releaseStrip != null) Put(releaseStrip, Time.unscaledTime - releaseAt);
            if (!idling) return;
            if (phaseTransition != null)
            {
                var change = book.Find(phaseTransition);
                if (change != null && Time.unscaledTime - phaseAt < change.Duration)
                {
                    Put(change, Time.unscaledTime - phaseAt);
                    return;
                }
                phaseTransition = null;
            }
            Put(Get("idle"), Time.unscaledTime - idleAt + idleOffset, true);
        }

        public void SetPhase(int next, bool immediate)
        {
            if (!rainbow || next == phase) return;
            phaseTransition = immediate ? null : $"phase-{phase}-{next}";
            phaseAt = Time.unscaledTime;
            phase = next;
            if (idling) Update();
        }

        public void Pose(string key, float progress)
        {
            if (authoredSlime) return;
            idling = false;
            var strip = Get(key);
            if (strip != null) Put(strip, strip.Duration * Mathf.Clamp01(progress));
        }

        public IEnumerator Play(string key, float seconds = -1, bool mirrored = false, bool aim = false, bool resumeIdle = false)
        {
            if (authoredSlime) yield break;
            var strip = Get(key);
            if (strip == null) yield break;
            int owner = ++revision;
            idling = false;
            releaseStrip = null;
            flip = mirrored;
            if (aim) { held = strip; IsDrawn = false; }
            float native = strip.Duration;
            float length = seconds >= 0 ? seconds : native;
            for (float elapsed = 0; elapsed < length && owner == revision; elapsed += Time.unscaledDeltaTime)
            {
                Put(strip, native * (elapsed / length));
                if (aim && strip.frames.Length > 0)
                    IsDrawn = artwork.sprite == strip.frames[strip.frames.Length - 1].sprite;
                yield return null;
            }
            if (owner != revision) yield break;
            Put(strip, native);
            if (aim) IsDrawn = true;
            if (resumeIdle) Idle();
        }

        public void Release(string key)
        {
            if (authoredSlime) return;
            IsDrawn = false;
            releaseStrip = Get(key);
            releaseAt = Time.unscaledTime;
            if (releaseStrip != null) Put(releaseStrip, 0);
        }
    }
}
