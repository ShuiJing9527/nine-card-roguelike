using System.Collections;
using UnityEngine;

namespace Qiling
{
    public sealed partial class UnitPresentation
    {
        [Header("Grounded paper idle")]
        [SerializeField, Range(.05f, .9f)] float idlePulseWidth = .35f;
        [SerializeField, Range(0, .08f)] float slimeIdleRise = .022f;
        [SerializeField, Range(0, .08f)] float flameIdleBend = .02f, scarfIdleLift = .014f;
        [Header("Paper archer hit")]
        [SerializeField, Range(0, .4f)] float paperHitSlide = .13f;
        [SerializeField, Range(0, 20)] float paperHitLean = 14;
        [SerializeField, Range(0, 1)] float paperHitTintWeight = .21f;
        [SerializeField] AnimationCurve paperHitPose = new AnimationCurve(
            new Keyframe(0, 0), new Keyframe(.16f, 1), new Keyframe(.42f, .73f),
            new Keyframe(.73f, -.08f), new Keyframe(1, 0));

        static readonly int PaperLean = Shader.PropertyToID("_PaperLean");
        static readonly int PaperDetail = Shader.PropertyToID("_PaperDetail");
        MaterialPropertyBlock paperArtProperties;
        Vector3 headHome, paperPosition, hopLanding, pushEnd;
        Quaternion headRotation, pushEndRotation;
        float idleSince, landingLean, pushRecoveryElapsed, pushEndCharge;
        bool landingPending;

        void InitializePaperDetails()
        {
            paperPosition = home;
            idleSince = Time.unscaledTime;
            if (headRenderer == null) return;
            headHome = headRenderer.transform.localPosition;
            headRotation = headRenderer.transform.localRotation;
        }

        void ResetPaperDetails()
        {
            if (!trackPaperContact) return;
            idleSince = Time.unscaledTime;
            landingPending = false;
            pushRecoveryElapsed = 0;
            if (paperBow != null) PoseHunterDetails(0, 0, 0);
        }

        void UpdatePaperIdle()
        {
            float cycle = Mathf.Repeat((Time.unscaledTime - idleSince) / idlePeriod + paperIdlePhase, 1);
            float pulse = cycle >= idlePulseWidth ? 0 : Mathf.Pow(Mathf.Sin(Mathf.PI * cycle / idlePulseWidth), 2);
            if (paperBow != null)
            {
                PoseHunterDetails(0, pulse * flameIdleBend, pulse * scarfIdleLift);
                return;
            }
            // Vertical stretch around the paper foot leaves the width and the contact line fixed.
            float rise = slimeIdleRise * pulse;
            ApplyStance(home, homeRotation, -rise, .48f * rise);
        }

        void PoseHunterDetails(float lean, float flame, float scarf)
        {
            if (headRenderer != null)
            {
                headRenderer.transform.localPosition = headHome + Vector3.right * (lean * .018f);
                headRenderer.transform.localRotation = headRotation * Quaternion.Euler(0, 0, -lean);
                SetPaperArt(headRenderer, 0, flame);
            }
            SetPaperArt(spriteRenderer, lean * .01f, scarf);
        }

        void SetPaperArt(SpriteRenderer artwork, float lean, float detail)
        {
            if (artwork == null) return;
            paperArtProperties ??= new MaterialPropertyBlock();
            artwork.GetPropertyBlock(paperArtProperties);
            paperArtProperties.SetFloat(PaperLean, lean);
            paperArtProperties.SetFloat(PaperDetail, detail);
            artwork.SetPropertyBlock(paperArtProperties);
        }

        float PaperFacing(Vector3 target) => transform.InverseTransformPoint(target).x >= paperPosition.x ? 1 : -1;

        IEnumerator WindupPaper(Vector3 target, SkillPresentation style, float duration, bool bow)
        {
            moving = true;
            landingPending = false;
            Vector3 start = paperPosition;
            float initialSquash = 1 - visualRoot.localScale.y / Mathf.Max(.001f, homeScale.y);
            Quaternion startRotation = visualRoot.localRotation;
            float facing = PaperFacing(target);
            Vector3 destination = bow ? home : home + Vector3.right * (facing * style.lungeDistance);
            float angle = bow ? 0 : -facing * Mathf.Abs(style.attackSwing);
            var endRotation = homeRotation * Quaternion.Euler(0, 0, angle);
            float elevation = bow ? paperBow.Elevation : 0;
            Vector3 aim = bow ? visualRoot.InverseTransformDirection(target - Anchor(launchAnchor).position) : Vector3.right;
            float aimAngle = Mathf.Clamp(Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg, -paperAimLimit, paperAimLimit);
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float p = elapsed / duration;
                float k = Mathf.SmoothStep(0, 1, p);
                if (bow)
                {
                    paperBow.PresentDraw(p, elevation, aimAngle);
                    PoseHunterDetails(0, 0, scarfIdleLift * Mathf.Sin(p * Mathf.PI));
                }
                rainbowPhase?.Charge(k * style.phaseCharge);
                ApplyStance(Vector3.Lerp(start, destination, k), Quaternion.Slerp(startRotation, endRotation, k),
                    Mathf.Lerp(initialSquash, bow ? 0 : style.windupSquash, k));
                SetContactShadow(shadowHome + paperPosition - home, 0);
                yield return null;
            }
            if (bow) paperBow.PresentDraw(1, elevation, aimAngle);
            rainbowPhase?.Charge(style.phaseCharge);
            ApplyStance(destination, endRotation, bow ? 0 : style.windupSquash);
            SetContactShadow(shadowHome + destination - home, 0);
        }

        IEnumerator HopPaper(Vector3 targetFeet, SkillPresentation style, float duration)
        {
            moving = true;
            var start = paperPosition;
            var rotation = visualRoot.localRotation;
            float startSquash = 1 - visualRoot.localScale.y / Mathf.Max(.001f, homeScale.y);
            Vector3 approach = targetFeet - Anchor(groundAnchor).position;
            Vector3 horizontal = Vector3.ProjectOnPlane(approach, Vector3.up);
            float travelDistance = Mathf.Max(0, horizontal.magnitude - style.hopStopDistance);
            Vector3 travel = horizontal.normalized * travelDistance + Vector3.up * approach.y;
            hopLanding = start + transform.InverseTransformVector(travel);
            landingLean = -PaperFacing(targetFeet) * Mathf.Abs(style.segmentSwing);
            var up = transform.InverseTransformVector(Vector3.up) * style.hopHeight;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float p = elapsed / duration;
                float flight = Mathf.InverseLerp(.02f, 1, p);
                float lift = Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * flight)), .82f);
                float squash = Mathf.Lerp(startSquash, -.135f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .24f, p)));
                squash = Mathf.Lerp(squash, style.landingSquash * .45f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, 1, p)));
                var ground = Vector3.Lerp(start, hopLanding, Mathf.SmoothStep(0, 1, flight));
                var lean = Quaternion.Slerp(rotation, homeRotation * Quaternion.Euler(0, 0, landingLean),
                    Mathf.SmoothStep(0, 1, p));
                ApplyStance(ground + up * lift, lean, squash, style.hopDiveStretch * Mathf.SmoothStep(0, 1, flight));
                SetContactShadow(shadowHome + ground - home, lift);
                rainbowPhase?.Sweep(p);
                yield return null;
            }
            ApplyStance(hopLanding, homeRotation * Quaternion.Euler(0, 0, landingLean),
                style.landingSquash * .45f, style.contactStretch);
            SetContactShadow(shadowHome + hopLanding - home, 0);
            rainbowPhase?.Sweep(-1);
            landingPending = true;
        }

        public IEnumerator SettlePaperContact(SkillPresentation style)
        {
            if (!landingPending) yield break;
            landingPending = false;
            if (painted != null)
            {
                yield return painted.Play("settle");
                yield break;
            }
            for (float elapsed = 0; elapsed < style.contactHold; elapsed += Time.unscaledDeltaTime) yield return null;
            for (float elapsed = 0; elapsed < style.contactSettle; elapsed += Time.unscaledDeltaTime)
            {
                float p = elapsed / style.contactSettle;
                float squash = p < .35f ? Mathf.Lerp(style.landingSquash * .45f, style.landingSquash, Mathf.InverseLerp(0, .35f, p))
                    : Mathf.Lerp(style.landingSquash, -.045f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .76f, p)));
                if (p > .76f) squash = Mathf.Lerp(-.045f, 0, Mathf.InverseLerp(.76f, 1, p));
                ApplyStance(hopLanding, homeRotation * Quaternion.Euler(0, 0, landingLean * (1 - p)),
                    squash, style.contactStretch * (1 - p));
                yield return null;
            }
            ApplyStance(hopLanding, homeRotation, 0);
        }

        public IEnumerator PushGrounded(Vector3 target, SkillPresentation style)
        {
            if (painted != null)
            {
                bool mirror = target.x > transform.position.x;
                yield return painted.Play("push", style.groundedPushTime, mirrored: mirror);
                pushRecoveryElapsed = 0;
                yield break;
            }
            Vector3 start = paperPosition;
            Quaternion from = visualRoot.localRotation;
            float direction = PaperFacing(target);
            var end = start + Vector3.right * (direction * style.groundedPushDistance);
            var tip = homeRotation * Quaternion.Euler(0, 0, -direction * Mathf.Abs(style.segmentSwing));
            for (float elapsed = 0; elapsed < style.groundedPushTime; elapsed += Time.unscaledDeltaTime)
            {
                float p = Mathf.SmoothStep(0, 1, elapsed / style.groundedPushTime);
                ApplyStance(Vector3.Lerp(start, end, p), Quaternion.Slerp(from, tip, p),
                    Mathf.Lerp(style.windupSquash, -.045f, p), style.groundedPushStretch * p);
                rainbowPhase?.Charge(style.phaseCharge * (1 - .6f * p));
                SetContactShadow(shadowHome + paperPosition - home, 0);
                yield return null;
            }
            ApplyStance(end, tip, -.045f, style.groundedPushStretch);
            SetContactShadow(shadowHome + end - home, 0);
            pushEnd = end;
            pushEndRotation = tip;
            pushEndCharge = rainbowPhase != null ? rainbowPhase.ChargeLevel : 0;
            pushRecoveryElapsed = 0;
        }

        public IEnumerator ReturnPaperHop(SkillPresentation style)
        {
            if (painted != null)
            {
                yield return MovePaintedHop(home, style.returnHopHeight, style.recovery, "return");
                yield return painted.Play("home");
                ResetMotion();
                yield break;
            }
            Vector3 start = paperPosition;
            var up = transform.InverseTransformVector(Vector3.up) * style.returnHopHeight;
            for (float elapsed = 0; elapsed < style.recovery; elapsed += Time.unscaledDeltaTime)
            {
                float p = elapsed / style.recovery;
                float travel = Mathf.SmoothStep(0, 1, p);
                float lift = Mathf.Sin(Mathf.PI * p);
                Vector3 ground = Vector3.Lerp(start, home, travel);
                ApplyStance(ground + up * lift, homeRotation, -.055f * lift);
                SetContactShadow(shadowHome + ground - home, lift);
                yield return null;
            }
            SetContactShadow(shadowHome, 0);
            for (float elapsed = 0; elapsed < style.returnSettle; elapsed += Time.unscaledDeltaTime)
            {
                float p = elapsed / style.returnSettle;
                ApplyStance(home, homeRotation, Mathf.Sin(Mathf.PI * p) * (1 - p) * .11f);
                yield return null;
            }
            ResetMotion();
        }

        public IEnumerator ReturnGrounded(SkillPresentation style)
        {
            if (painted != null) { yield return ReturnPainted(style); yield break; }
            while (pushRecoveryElapsed < style.recovery)
            {
                RecoverGrounded(style, pushRecoveryElapsed + Time.unscaledDeltaTime);
                yield return null;
            }
            ResetMotion();
        }

        public void RecoverGrounded(SkillPresentation style, float elapsed)
        {
            if (painted != null)
            {
                painted.Pose("blue-return", elapsed / Mathf.Max(.01f, style.recovery));
                return;
            }
            pushRecoveryElapsed = elapsed;
            float p = style.recovery > 0 ? Mathf.Clamp01(elapsed / style.recovery) : 1;
            float recover = Mathf.SmoothStep(0, 1, p);
            float spring = Mathf.Sin(Mathf.PI * p) * .055f;
            ApplyStance(Vector3.Lerp(pushEnd, home, recover), Quaternion.Slerp(pushEndRotation, homeRotation, recover),
                -.045f * (1 - recover) + spring, style.groundedPushStretch * (1 - recover));
            SetContactShadow(shadowHome + paperPosition - home, 0);
            rainbowPhase?.Charge(pushEndCharge * (1 - recover));
        }

        IEnumerator PaintedHop(Vector3 target, SkillPresentation style, float duration)
        {
            moving = true;
            Vector3 foot = Anchor(groundAnchor).position;
            Vector3 horizontal = Vector3.ProjectOnPlane(target - foot, Vector3.up);
            Vector3 step = horizontal.normalized * Mathf.Max(0, horizontal.magnitude - style.hopStopDistance);
            Vector3 landing = paperPosition + transform.InverseTransformVector(step + Vector3.up * (target.y - foot.y));
            yield return MovePaintedHop(landing, style.hopHeight, duration, "hop");
            landingPending = true;
        }

        IEnumerator MovePaintedHop(Vector3 destination, float height, float duration, string strip)
        {
            Vector3 start = paperPosition;
            Vector3 up = transform.InverseTransformVector(Vector3.up) * height;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float p = elapsed / duration;
                float lift = Mathf.Sin(Mathf.PI * p);
                Vector3 ground = Vector3.Lerp(start, destination, Mathf.SmoothStep(0, 1, p));
                visualRoot.localPosition = ground + up * lift;
                SetContactShadow(shadowHome + ground - home, lift);
                painted.Pose(strip, p);
                yield return null;
            }
            paperPosition = destination;
            visualRoot.localPosition = destination;
            SetContactShadow(shadowHome + destination - home, 0);
            painted.Pose(strip, 1);
        }

        public IEnumerator ReturnPainted(SkillPresentation style)
        {
            yield return painted.Play(style.frameRecovery ?? "", style.recovery);
            ResetMotion();
        }

        IEnumerator HunterHit(SkillPresentation style, float duration, Vector3 source)
        {
            bool wasMoving = moving;
            moving = true;
            float away = -PaperFacing(source);
            Vector3 start = visualRoot.localPosition;
            Vector3 shadowStart = contactShadow != null ? contactShadow.transform.localPosition : shadowHome;
            RestoreTint();
            sprites = visualRoot.GetComponentsInChildren<SpriteRenderer>();
            priorColors = System.Array.ConvertAll(sprites, renderer => renderer.color);
            float heldElevation = paperBow.Elevation;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float p = elapsed / duration;
                float body = paperHitPose.Evaluate(p);
                float follow = paperHitPose.Evaluate(Mathf.InverseLerp(.10f, 1, p));
                Vector3 slide = Vector3.right * (away * paperHitSlide * body);
                visualRoot.localPosition = start + slide;
                SetContactShadow(shadowStart + slide, 0);
                PoseHunterDetails(away * body * paperHitLean, away * follow * flameIdleBend, follow * .05f);
                paperBow.HitPose(away * follow * paperHitLean);
                float pale = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0, .5f, p)) * paperHitTintWeight;
                for (int i = 0; i < sprites.Length; i++) sprites[i].color = Color.Lerp(priorColors[i], style.hitTint, pale);
                yield return null;
            }
            RestoreTint();
            visualRoot.localPosition = start;
            SetContactShadow(shadowStart, 0);
            PoseHunterDetails(0, 0, 0);
            paperBow.Lower(heldElevation, 0);
            moving = wasMoving;
            if (!moving) idleSince = Time.unscaledTime;
        }
    }
}
