using UnityEngine;
namespace Qiling
{
    public enum PaperVolley { Standard, Rapid, Fan }
    public enum PaperCastAnchor { Default, Feet, Eyes }

    [CreateAssetMenu(menuName="器灵战斗/技能表现")]
    public sealed class SkillPresentation : ScriptableObject
    {
        [Header("Animator state names (optional; never gate combat)")]
        public string attackState = "Attack", hitState = "Hit", deathState = "Death", idleState = "Idle";
        public AnimationClip attackClip, hitClip, deathClip;
        [Header("Real seconds; bounded by driver, no animation event required")]
        [Min(0)] public float windup = .12f, travel = .1f, hitDuration = .07f, recovery = .12f, deathDuration = .25f, effectLifetime = 1;
        [Header("Per-segment rhythm; one windup per cast")]
        [Min(0)] public float segmentInterval=.08f, projectileSpeed=36, minimumTravel=.06f, maximumTravel=.6f;
        [Header("Grouped segment playback (cosmetic only)")]
        public bool simultaneousSegments = true;
        [Min(1)] public int segmentsPerBatch = 8;
        [Min(0)] public float batchInterval = .08f;
        [Range(.05f, 1)] public float sequentialTimingScale = .4f;
        [Min(0)] public float batchProjectileSpacing = .12f;
        public bool meleeProjectile;
        public bool alignProjectileToScreenPath;
        public AnimationCurve moveCurve = AnimationCurve.EaseInOut(0,0,1,1), projectileCurve = AnimationCurve.Linear(0,0,1,1);
        public float segmentMotionDistance=.06f, segmentSwing=5, attackSwing=9, lungeDistance = .22f, hitDistance = .08f, hitScale = .96f, projectileArc = .3f;
        [Header("Paper cutout motion")]
        [Range(0, .45f)] public float windupSquash, landingSquash;
        [Min(0)] public float hopHeight, hopStopDistance = 1.25f;
        public GameObject landingEffect, deathEffect;
        [Min(.01f)] public float followupDraw = .14f;
        [Header("Paper volley and contact cues")]
        public PaperVolley paperVolley;
        [Range(.025f, .25f)] public float volleyInterval = .08f;
        [Range(.025f, .25f)] public float minimumVolleyInterval = .035f;
        [Min(.1f)] public float volleyWindow = .64f;
        [Min(0)] public float fanSpread = .65f;
        public GameObject fanEffect, absorbEffect, poisonTickEffect;
        public AudioClip absorbSound, poisonTickSound;
        public PaperCastAnchor castAnchor;
        [Header("Paper monster motion")]
        [Min(0)] public float hopDiveStretch, stompHeight, stompLiftTime, stompHoldTime, stompDropTime;
        [Range(0, 1)] public float phaseCharge;
        public GameObject launchEffect;
        [Header("Painted sprite strip keys")]
        public string frameWindup, frameRelease, frameRecovery;
        [Header("Paper pose timing")]
        [Min(0)] public float contactHold, contactSettle, returnHopHeight, returnSettle;
        [Range(0, .45f)] public float contactStretch;
        [Min(0)] public float groundedPushTime, groundedPushDistance;
        [Range(0, .45f)] public float groundedPushStretch;
        public Color projectileTint = Color.white, impactTint = Color.white;
        public Vector3 projectileScale = Vector3.one, effectScale = Vector3.one, projectileRotation, deathScale;
        public float hitShakeFrequency=28;
        public AnimationCurve hitCurve=AnimationCurve.EaseInOut(0,1,1,0);
        public Color healTint=new Color(.3f,1,.5f), shieldTint=new Color(.3f,.75f,1), dodgeTint=new Color(.75f,.85f,1), blockTint=new Color(.6f,.8f,1);
        public GameObject healEffect, shieldEffect, dodgeEffect, blockEffect;
        public AudioClip healSound, shieldSound, dodgeSound, blockSound;
        public Color placeholderProjectile = new Color(1,.75f,.3f), hitTint = new Color(1,.4f,.35f);
        public GameObject castEffect, projectile, impactEffect, endEffect;
        public AudioClip castSound, launchSound, impactSound, endSound;
        public float volume = .6f, shakeAmplitude = .025f, shakeDuration = .08f;
        public AnimationCurve shakeCurve = AnimationCurve.EaseInOut(0,1,1,0);
    }
}
