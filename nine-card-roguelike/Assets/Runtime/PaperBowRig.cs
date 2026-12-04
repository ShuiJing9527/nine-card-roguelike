using UnityEngine;

namespace Qiling
{
    public sealed class PaperBowRig : MonoBehaviour
    {
        [SerializeField] Transform upperString = null, lowerString = null;
        [SerializeField] SpriteRenderer nockedArrow = null;
        [SerializeField] Transform upperArm = null, forearm = null;
        [Header("Optional articulated grip")]
        [SerializeField] Transform gripArm = null;
        [SerializeField] Vector2 gripShoulder, armShoulderSocket, armGripSocket, bowGripSocket;
        [SerializeField, Range(0, 1)] float idleTiltWeight = 1;
        [SerializeField, Range(.35f, 1.5f)] float gripArmThickness = 1;
        [SerializeField] Vector2 shoulder = new Vector2(-.205f, -.06f);
        [SerializeField] Vector2 forearmPinch = new Vector2(-.112f, .041f);
        [SerializeField] Vector2 forearmElbow = new Vector2(-.335f, -.067f);
        [SerializeField] Vector2 relaxedHand = new Vector2(-.11f, -.15f);
        [SerializeField] float arrowShaftLength = .55f;
        [SerializeField] Vector2 upperTip = new Vector2(-.16f, .73f), lowerTip = new Vector2(-.16f, -.75f);
        [SerializeField] Vector2 pulledKnot = new Vector2(-.58f, .1f);
        [SerializeField, Min(.001f)] float thickness = .014f;
        [SerializeField, Min(.01f)] float releaseDuration = .12f;
        [Header("Staged paper bow poses")]
        [SerializeField] bool stagedPoses;
        [SerializeField] Vector2 loweredBowOffset = new Vector2(-.02f, -.07f);
        [SerializeField] float loweredBowAngle = -29;
        [SerializeField, Range(.18f, .7f)] float raiseEnd = .41f;
        [SerializeField] Vector2 raisedLooseHand = new Vector2(-.065f, -.40f);
        [SerializeField] float relaxedHandAngle = -38;
        [SerializeField] float bowRecoilAngle = 8;
        float pull, releasedPull, releaseAt = -1;
        float elevation, kick, hitLean, aim;
        Vector3 aimedPosition;
        Quaternion atRest;
        public bool StagedPoses => stagedPoses;
        public float Elevation => elevation;
        public bool IsDrawn => releaseAt < 0 && pull >= .98f;
        public Vector3 ArrowTip => nockedArrow != null ? nockedArrow.transform.position : transform.position;
        public void SetIdleTilt(float degrees)
        {
            transform.localRotation = atRest * Quaternion.Euler(0, 0, degrees * idleTiltWeight);
            PoseGrip();
        }
        public void Draw(float amount)
        {
            if (stagedPoses) { PresentDraw(amount, 0); return; }
            releaseAt = -1;
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .24f, amount));
            float stretch = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.24f, .86f, amount));
            SetPull(stretch);
            PoseGrip();
            Vector2 hand = transform.parent.InverseTransformPoint(transform.TransformPoint(Knot(stretch)));
            PoseHand(Vector2.Lerp(relaxedHand, hand, reach), Mathf.Lerp(-22, 4, reach));
            if (nockedArrow != null) nockedArrow.enabled = reach > .96f;
        }

        public void Release()
        {
            if (pull > 0 && releaseAt < 0)
            {
                releasedPull = pull;
                releaseAt = Time.unscaledTime;
            }
            if (nockedArrow != null) nockedArrow.enabled = false;
        }

        void Awake()
        {
            atRest = transform.localRotation;
            aimedPosition = transform.localPosition;
            Draw(0);
        }

        void Update()
        {
            if (releaseAt < 0) return;
            float t = (Time.unscaledTime - releaseAt) / Mathf.Max(.01f, releaseDuration);
            if (t >= 1)
            {
                if (stagedPoses) Lower(elevation, 0);
                else Draw(0);
                return;
            }
            float snap = releasedPull * Mathf.Exp(-5 * t) * Mathf.Cos(3 * Mathf.PI * t) * (1 - t);
            SetPull(snap);
            Vector2 hand = transform.parent.InverseTransformPoint(transform.TransformPoint(pulledKnot));
            hand += new Vector2(-.13f, .025f) * Mathf.Sin(Mathf.PI * t);
            PoseHand(Vector2.Lerp(hand, stagedPoses ? raisedLooseHand : relaxedHand, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.3f, 1, t))),
                Mathf.Lerp(4, stagedPoses ? relaxedHandAngle : -22, t));
        }

        public void PresentDraw(float amount, float startElevation, float aimAngle = 0)
        {
            releaseAt = -1;
            kick = hitLean = 0;
            aim = aimAngle;
            float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, raiseEnd, amount));
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(raiseEnd * .55f, raiseEnd, amount));
            float draw = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(raiseEnd, .92f, amount));
            elevation = Mathf.Lerp(startElevation, 1, lift);
            PositionBow();
            SetPull(draw);
            Vector2 grip = transform.parent.InverseTransformPoint(transform.TransformPoint(Knot(draw)));
            PoseHand(Vector2.Lerp(Vector2.Lerp(relaxedHand, raisedLooseHand, startElevation), grip, reach),
                Mathf.Lerp(relaxedHandAngle, 4, reach));
            if (nockedArrow != null) nockedArrow.enabled = reach >= .99f;
        }

        public void Lower(float from, float progress)
        {
            releaseAt = -1;
            kick = hitLean = 0;
            elevation = Mathf.Lerp(from, 0, progress);
            PositionBow();
            SetPull(0);
            PoseHand(Vector2.Lerp(relaxedHand, raisedLooseHand, elevation), relaxedHandAngle);
            if (nockedArrow != null) nockedArrow.enabled = false;
        }

        public void HitPose(float lean)
        {
            hitLean = lean;
            PositionBow();
            PoseHand(Vector2.Lerp(relaxedHand, raisedLooseHand, elevation) + Vector2.right * (lean * .009f),
                relaxedHandAngle - lean * .5f);
        }

        public void Kick(float amount)
        {
            kick = amount;
            PositionBow();
        }

        void PositionBow()
        {
            transform.localPosition = aimedPosition + (Vector3)loweredBowOffset * (1 - elevation)
                + Vector3.right * (hitLean * .011f - kick * .14f);
            transform.localRotation = atRest * Quaternion.Euler(0, 0, Mathf.Lerp(loweredBowAngle, 0, elevation)
                + aim * elevation + kick * bowRecoilAngle - hitLean * .55f);
            PoseGrip();
        }

        Vector2 Knot(float amount)
        {
            var midpoint = Vector2.Lerp(lowerTip, upperTip, Mathf.InverseLerp(lowerTip.y, upperTip.y, pulledKnot.y));
            return Vector2.LerpUnclamped(midpoint, pulledKnot, amount);
        }

        void PoseGrip()
        {
            if (gripArm == null) return;
            Vector2 grip = transform.parent.InverseTransformPoint(transform.TransformPoint(bowGripSocket));
            Vector2 artworkSpan = armGripSocket - armShoulderSocket;
            Vector2 liveShoulder = gripShoulder + Vector2.right * (hitLean * .013f);
            Vector2 span = grip - liveShoulder;
            if (Mathf.Abs(artworkSpan.x) < .001f) return;
            float scaleY = span.magnitude / artworkSpan.magnitude * gripArmThickness;
            float artworkHeight = Mathf.Clamp(artworkSpan.y * scaleY, -span.magnitude * .99f, span.magnitude * .99f);
            float scaleX = Mathf.Sqrt(Mathf.Max(0, span.sqrMagnitude - artworkHeight * artworkHeight)) / Mathf.Abs(artworkSpan.x);
            Vector2 scale = new Vector2(scaleX, Mathf.Abs(artworkSpan.y) > .001f ? artworkHeight / artworkSpan.y : scaleY);
            var rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.Scale(artworkSpan, scale), span));
            gripArm.localScale = new Vector3(scale.x, scale.y, 1);
            gripArm.localRotation = rotation;
            gripArm.localPosition = (Vector3)liveShoulder - rotation * (Vector3)Vector2.Scale(armShoulderSocket, scale) + Vector3.back * .04f;
        }

        void SetPull(float amount)
        {
            pull = amount;
            var knot = Knot(amount);
            PlaceString(upperString, upperTip, knot);
            PlaceString(lowerString, knot, lowerTip);
            if (nockedArrow != null)
                nockedArrow.transform.localPosition = new Vector3(knot.x + arrowShaftLength, knot.y, -.028f);
        }

        void PoseHand(Vector2 hand, float degrees)
        {
            if (forearm == null || upperArm == null) return;
            var rotation = Quaternion.Euler(0, 0, degrees);
            forearm.localRotation = rotation;
            forearm.localPosition = (Vector3)hand - rotation * (Vector3)forearmPinch + Vector3.back * .04f;
            Vector2 elbow = forearm.localPosition + rotation * (Vector3)forearmElbow;
            Vector2 liveShoulder = shoulder + Vector2.right * (hitLean * .013f);
            Vector2 span = elbow - liveShoulder;
            upperArm.localPosition = (Vector3)((elbow + liveShoulder) * .5f) + Vector3.back * .035f;
            upperArm.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(span.y, span.x) * Mathf.Rad2Deg);
            upperArm.localScale = new Vector3((span.magnitude + .13f) / .33854f, .94f, 1);
        }

        void PlaceString(Transform segment, Vector2 a, Vector2 b)
        {
            if (segment == null) return;
            Vector2 offset = b - a;
            segment.localPosition = (Vector3)((a + b) * .5f) + new Vector3(0, 0, -.01f);
            segment.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
            segment.localScale = new Vector3(offset.magnitude, thickness, 1);
        }
    }
}
