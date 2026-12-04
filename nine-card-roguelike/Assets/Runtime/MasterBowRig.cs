using System;
using UnityEngine;

namespace Qiling
{
    /// <summary>Fixed grip with two rigid, planar arm chains. Coordinates are relative to the upper body.</summary>
    public sealed class MasterBowRig : MonoBehaviour
    {
        [Serializable]
        public sealed class Arm
        {
            public Transform upper, fore, wrist;
            public int bend = -1;
            internal float first, second;
            internal Vector2 upperAxis, foreAxis;

            internal void Remember()
            {
                upperAxis = fore.localPosition;
                foreAxis = wrist.localPosition;
                first = upperAxis.magnitude;
                second = foreAxis.magnitude;
            }

            internal void Rest()
            {
                upper.localRotation = Quaternion.identity;
                fore.localRotation = Quaternion.identity;
            }

            internal Vector2 Fit(Vector2 point)
            {
                Vector2 shoulder = upper.localPosition;
                Vector2 delta = point - shoulder;
                return shoulder + (delta.sqrMagnitude > .000001f ? delta.normalized : Vector2.right)
                    * Mathf.Clamp(delta.magnitude, Mathf.Abs(first - second) + .001f, first + second - .001f);
            }

            internal void Solve(Vector2 point)
            {
                Vector2 shoulder = upper.localPosition;
                Vector2 delta = Fit(point) - shoulder;
                float distance = delta.magnitude;
                Vector2 axis = delta / distance;
                float along = (first * first + distance * distance - second * second) / (2 * distance);
                float side = Mathf.Sqrt(Mathf.Max(0, first * first - along * along)) * bend;
                Vector2 elbow = axis * along + new Vector2(-axis.y, axis.x) * side;
                float firstAngle = Vector2.SignedAngle(upperAxis, elbow);
                float secondAngle = Vector2.SignedAngle(foreAxis, delta - elbow);
                upper.localRotation = Quaternion.Euler(0, 0, firstAngle);
                fore.localRotation = Quaternion.Euler(0, 0, secondAngle - firstAngle);
            }
        }

        public Transform body, bow, bowWrist, upperTip, lowerTip, stringHand, pinch;
        public Transform upperString, lowerString;
        public SpriteRenderer nockedArrow;
        public Arm grip = new Arm(), draw = new Arm();
        public Vector2 masterKnot, idleBow, idleHand, drawHand;
        public float idleBowAngle = -15, drawBowAngle = -3, idleHandAngle = -45;
        public float stringWidth = .022f, arrowLength = 1.46f;

        Vector3 masterBow, masterHand;
        Vector2 point, launch;
        float phase = -1;
        bool loaded;
        public bool IsDrawn { get; private set; }
        public bool AttackPose { get; private set; }
        public Vector3 LaunchPoint => body.TransformPoint(launch);
        public Vector3 StringPoint => body.TransformPoint(point);

        void Awake()
        {
            Remember();
            Idle();
        }

        void Remember()
        {
            if (loaded) return;
            loaded = true;
            masterBow = bow.localPosition;
            masterHand = stringHand.localPosition;
            grip.Remember();
            draw.Remember();
        }

        public void Master()
        {
            Remember();
            phase = -1;
            IsDrawn = false;
            AttackPose = false;
            body.localRotation = Quaternion.identity;
            bow.localPosition = masterBow;
            bow.localRotation = Quaternion.identity;
            grip.Rest();
            draw.Rest();
            stringHand.localPosition = masterHand;
            stringHand.localRotation = Quaternion.identity;
            SetString(masterKnot, false);
        }

        public void Idle() => DrawPose(0);
        public void FullDraw() => DrawPose(1);

        public void DrawPose(float amount)
        {
            Remember();
            phase = -1;
            AttackPose = amount > 0;
            body.localRotation = Quaternion.identity;
            float raise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .56f, amount));
            float drawAmount = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.34f, .88f, amount));
            PositionBow(Vector2.Lerp(idleBow, masterBow, raise), Mathf.Lerp(idleBowAngle, drawBowAngle, raise));
            PlaceHand(Vector2.Lerp(idleHand, drawHand, drawAmount), Mathf.Lerp(idleHandAngle, 2, drawAmount));
            Vector2 pinchPoint = Local(pinch);
            SetString(Vector2.Lerp(StraightPoint(), pinchPoint, drawAmount), drawAmount > .28f);
            IsDrawn = amount >= .87f;
            if (IsDrawn) launch = point + Vector2.right * arrowLength;
        }

        public void Release()
        {
            if (!IsDrawn) return;
            IsDrawn = false;
            phase = 0;
            SetString(point, false);
        }

        void Update()
        {
            if (phase < 0) return;
            phase += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(phase / .16f);
            PositionBow((Vector2)masterBow + Vector2.left * Mathf.Sin(t * Mathf.PI) * .04f,
                drawBowAngle + Mathf.Sin(t * Mathf.PI) * 4);
            PlaceHand(drawHand + Vector2.left * Mathf.Sin(t * Mathf.PI * .7f) * .079f, 4);
            float rebound = Mathf.Exp(-t * 5) * Mathf.Cos(t * Mathf.PI * 2.7f) * (1 - t);
            SetString(Vector2.LerpUnclamped(StraightPoint(), Local(pinch), rebound), false);
            if (t >= 1) phase = -1;
        }

        public void Recover(float amount)
        {
            phase = -1;
            IsDrawn = false;
            float t = Mathf.SmoothStep(0, 1, amount);
            PositionBow(Vector2.Lerp(masterBow, idleBow, t), Mathf.Lerp(drawBowAngle, idleBowAngle, t));
            PlaceHand(Vector2.Lerp(drawHand + Vector2.left * .06f, idleHand, t), Mathf.Lerp(4, idleHandAngle, t));
            SetString(StraightPoint(), false);
        }

        public void Hit(float signedAmount)
        {
            Idle();
            body.localRotation = Quaternion.Euler(0, 0, signedAmount * 13);
        }

        Vector2 Local(Transform anchor) => body.InverseTransformPoint(anchor.position);

        void PositionBow(Vector2 position, float angle)
        {
            bow.localPosition = (Vector3)position + new Vector3(0, 0, masterBow.z);
            bow.localRotation = Quaternion.Euler(0, 0, angle);
            Vector2 wanted = Local(bowWrist);
            Vector2 reachable = grip.Fit(wanted);
            bow.localPosition += (Vector3)(reachable - wanted);
            grip.Solve(Local(bowWrist));
        }

        void PlaceHand(Vector2 wrist, float angle)
        {
            draw.Solve(wrist);
            Vector3 position = body.InverseTransformPoint(draw.wrist.position);
            stringHand.localPosition = new Vector3(position.x, position.y, masterHand.z);
            stringHand.localRotation = Quaternion.Euler(0, 0, angle);
        }

        Vector2 StraightPoint() => Vector2.Lerp(Local(upperTip), Local(lowerTip), .60f);

        void SetString(Vector2 knot, bool nocked)
        {
            point = knot;
            PutSegment(upperString, Local(upperTip), knot);
            PutSegment(lowerString, knot, Local(lowerTip));
            if (nockedArrow != null)
            {
                nockedArrow.enabled = nocked;
                nockedArrow.transform.localPosition = (Vector3)(knot + Vector2.right * arrowLength);
            }
        }

        void PutSegment(Transform segment, Vector2 a, Vector2 b)
        {
            Vector2 span = b - a;
            segment.localPosition = (a + b) * .5f;
            segment.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.right, span));
            segment.localScale = new Vector3(span.magnitude, stringWidth / (16f / 192), 1);
        }
    }
}
