using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
namespace Qiling
{
    /// <summary>Place anchors in Prefab Mode. Motion belongs to visualRoot, anchors follow it.</summary>
    public sealed partial class UnitPresentation : MonoBehaviour
    {
        public Transform visualRoot, healthAnchor, statusAnchor, launchAnchor, hitAnchor, groundAnchor;
        public Animator animator;
        public SkillPresentation motion;
        public SpriteRenderer spriteRenderer;
        public SpriteRenderer contactShadow;
        public SpriteRenderer headRenderer;
        public Transform focusAnchor;
        public RainbowPaperPhase rainbowPhase;
        public PaperSpritePlayer painted;
        public MasterBowRig masterRig;
        public NeutralLightSpiritIdle neutralIdle;
        [SerializeField] bool trackPaperContact;
        [SerializeField, Range(0, 1)] float airborneShadowFade = .55f;
        [SerializeField, Range(0, 30)] float paperAimLimit = 30;
        public Sprite sprite;
        [SerializeField] bool bindSpriteTexture = false;
        [Tooltip("Optional full-draw pose. Resets when the first projectile leaves this unit.")]
        public Sprite drawSprite;
        public PaperBowRig paperBow;
        [Range(0, 1)] public float drawPoseAt = .5f;
        public Material materialOverride;
        public RuntimeAnimatorController animatorController;
        [Tooltip("Only applies to visualRoot, never battle stats.")]
        public Vector3 visualScale = Vector3.one;
        public float idleAmplitude=.025f, idlePeriod=2.5f, animatorTransition=.05f, clipSpeed=1;
        public float idleTilt;
        public float paperIdlePhase;
        public AnimationCurve deathOpacity;
        Vector3 home, homeScale; Quaternion homeRotation;
        Color homeSpriteColor;
        Sprite homeSprite;
        Vector3 shadowHome;
        Color shadowColor;
        Vector3 releasePosition;
        Quaternion releaseRotation;
        public bool NeedsPaperDraw => masterRig != null ? !masterRig.AttackPose
            : painted != null ? !painted.HasAim && painted.book.Find("draw") != null : paperBow != null && !paperBow.IsDrawn;
        public bool BowFullyDrawn => masterRig != null ? masterRig.IsDrawn : painted != null ? painted.IsDrawn : paperBow != null && paperBow.IsDrawn;
        public bool HasLightSpiritActions => neutralIdle != null && neutralIdle.HasActions;
        public bool HasSlimeActions => painted != null && painted.authoredSlime;
        public Vector3 ProjectileOrigin => masterRig != null && masterRig.AttackPose ? masterRig.LaunchPoint
            : painted != null ? painted.LaunchPoint(Anchor(launchAnchor))
            : paperBow != null && paperBow.IsDrawn ? paperBow.ArrowTip : Anchor(launchAnchor).position;
        static readonly int MainTexture = Shader.PropertyToID("_MainTex");
        MaterialPropertyBlock spriteProperties;
        Renderer[] flashing; MaterialPropertyBlock[] priorBlocks; SpriteRenderer[] sprites; Color[] priorColors;
        SpriteRenderer[] retiringSprites;
        Color[] retiringColors;
        bool moving;
        PlayableGraph graph;
        void Update()
        {
            if (neutralIdle != null || masterRig != null || painted != null || moving || visualRoot == null || idlePeriod <= 0) return;
            if (trackPaperContact)
            {
                UpdatePaperIdle();
                return;
            }
            float phase = Time.unscaledTime * Mathf.PI * 2 / idlePeriod + paperIdlePhase;
            float sway = Mathf.Sin(phase);
            visualRoot.localPosition = home + Vector3.up * (sway * idleAmplitude);
            if (idleTilt != 0) visualRoot.localRotation = homeRotation * Quaternion.Euler(0, 0, sway * idleTilt);
        }
        public void PlayClip(AnimationClip clip,float duration)
        {
            if(HasLightSpiritActions || masterRig!=null || painted!=null || clip==null || !gameObject.activeInHierarchy) return;
            if(graph.IsValid()) graph.Destroy();
            if(animator==null) animator=visualRoot.gameObject.GetOrAdd<Animator>();
            graph=PlayableGraph.Create("Qiling Cosmetic Clip"); graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
            var playable=AnimationClipPlayable.Create(graph,clip); playable.SetSpeed(clipSpeed); var output=AnimationPlayableOutput.Create(graph,"Visual",animator); output.SetSourcePlayable(playable); graph.Play();
            StartCoroutine(StopClip(graph,Mathf.Clamp(duration,.01f,5)));
        }
        IEnumerator StopClip(PlayableGraph active,float duration) { yield return new WaitForSecondsRealtime(duration); if(active.IsValid()) active.Destroy(); }
        void RestoreTint()
        {
            if(flashing!=null) for(int i=0;i<flashing.Length;i++) if(flashing[i]!=null) flashing[i].SetPropertyBlock(priorBlocks[i]);
            if(sprites!=null) for(int i=0;i<sprites.Length;i++) if(sprites[i]!=null) sprites[i].color=priorColors[i];
            flashing=null; sprites=null;
        }
        public void CancelMotion() { StopAllCoroutines(); if(graph.IsValid()) graph.Destroy(); ResetMotion(); }
        public void ResetMotion()
        {
            ReleaseDraw(); RestoreTint();
            paperBow?.Draw(0);
            ResetPaperDetails();
            rainbowPhase?.Charge(0);
            rainbowPhase?.Sweep(-1);
            RestoreDeathOpacity();
            if (spriteRenderer != null && deathOpacity != null) spriteRenderer.color = homeSpriteColor;
            if (visualRoot == null) return;
            moving = false;
            visualRoot.localPosition = home; visualRoot.localScale = homeScale; visualRoot.localRotation = homeRotation;
            paperPosition = home;
            if (contactShadow != null) { contactShadow.transform.localPosition = shadowHome; contactShadow.color = shadowColor; }
            if (gameObject.activeInHierarchy)
            {
                painted?.Idle();
                masterRig?.Idle();
                neutralIdle?.Show();
            }
        }
        public void ReleaseDraw()
        {
            masterRig?.Release();
            if (paperBow != null && paperBow.IsDrawn)
            {
                releasePosition = visualRoot.localPosition;
                releaseRotation = visualRoot.localRotation;
            }
            paperBow?.Release();
            if (drawSprite != null && spriteRenderer != null && spriteRenderer.sprite != homeSprite) SetPose(homeSprite);
        }
        public void ShowPaperRelease(float elapsed)
        {
            if (paperBow == null) return;
            float spring = Mathf.Sin(Mathf.Clamp01(elapsed/.16f)*Mathf.PI) * (1-Mathf.Clamp01(elapsed/.16f));
            if (paperBow.StagedPoses) { paperBow.Kick(spring); return; }
            visualRoot.localPosition = releasePosition + Vector3.left*(.25f*spring);
            visualRoot.localRotation = releaseRotation * Quaternion.Euler(0,0,4*spring);
        }
        void SetPose(Sprite pose)
        {
            spriteRenderer.sprite = pose;
            if (!bindSpriteTexture || pose == null) return;
            spriteProperties ??= new MaterialPropertyBlock();
            spriteRenderer.GetPropertyBlock(spriteProperties);
            spriteProperties.SetTexture(MainTexture, pose.texture);
            spriteRenderer.SetPropertyBlock(spriteProperties);
        }
        public IEnumerator Windup(Vector3 target,SkillPresentation motion,float duration,bool drawBow = false)
        {
            neutralIdle?.Hide();
            if (masterRig != null)
            {
                moving = true;
                for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
                {
                    if (drawBow) masterRig.DrawPose(elapsed / duration);
                    yield return null;
                }
                if (drawBow) masterRig.FullDraw();
                yield break;
            }
            if (painted != null)
            {
                moving = true;
                yield return painted.Play(motion.frameWindup ?? "", duration, aim: drawBow && !painted.rainbow);
                yield break;
            }
            if (trackPaperContact && (drawBow && paperBow != null || motion.hopHeight > 0 || motion.groundedPushTime > 0))
            {
                yield return WindupPaper(target, motion, duration, drawBow && paperBow != null);
                yield break;
            }
            moving=true; Vector3 start=visualRoot.localPosition; Vector3 delta=transform.InverseTransformVector((target-visualRoot.position).normalized*motion.lungeDistance);
            if (drawBow) paperBow?.SetIdleTilt(0);
            bool hasDrawPose = drawBow && drawSprite != null && spriteRenderer != null;
            float angle = motion.attackSwing;
            if ((hasDrawPose || drawBow && paperBow != null) && launchAnchor != null)
            {
                Vector3 aim = visualRoot.InverseTransformDirection(target - launchAnchor.position);
                angle += Mathf.Clamp(Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg, -12, 12);
                if (paperBow != null) angle = Mathf.Clamp(angle, -paperAimLimit, paperAimLimit);
            }
            Quaternion from=visualRoot.localRotation,to=homeRotation*Quaternion.Euler(0,0,angle); float time=0;
            while(time<duration)
            {
                float t=time/Mathf.Max(.001f,duration); float k=motion.moveCurve!=null?motion.moveCurve.Evaluate(t):t;
                if (hasDrawPose && t >= drawPoseAt && spriteRenderer.sprite != drawSprite) SetPose(drawSprite);
                if (drawBow) paperBow?.Draw(k);
                rainbowPhase?.Charge(k * motion.phaseCharge);
                ApplyWindup(Vector3.LerpUnclamped(start,home+delta,k), Quaternion.SlerpUnclamped(from,to,k), motion, k);
                time+=Time.unscaledDeltaTime; yield return null;
            }
            if (hasDrawPose && spriteRenderer.sprite != drawSprite) SetPose(drawSprite);
            if (drawBow) paperBow?.Draw(1);
            rainbowPhase?.Charge(motion.phaseCharge);
            ApplyWindup(home+delta, to, motion, 1);
        }
        void ApplyWindup(Vector3 position, Quaternion rotation, SkillPresentation motion, float progress)
        {
            if (motion.windupSquash > 0 || trackPaperContact) ApplyStance(position, rotation, motion.windupSquash*progress);
            else
            {
                visualRoot.localPosition = position;
                visualRoot.localRotation = rotation;
            }
            if (trackPaperContact) SetContactShadow(shadowHome + position - home, 0);
        }
        void SetContactShadow(Vector3 position, float lift)
        {
            if (contactShadow == null) return;
            contactShadow.transform.localPosition = position;
            var color = shadowColor;
            color.a *= 1 - airborneShadowFade * Mathf.Clamp01(lift);
            contactShadow.color = color;
        }
        void ApplyStance(Vector3 position, Quaternion rotation, float squash, float stretch = 0)
        {
            paperPosition = position;
            var scale = Vector3.Scale(homeScale, new Vector3(1 + .48f*squash + stretch, 1-squash, 1));
            var foot = groundAnchor != null && groundAnchor.parent == visualRoot ? groundAnchor.localPosition : Vector3.zero;
            visualRoot.localScale = scale;
            visualRoot.localRotation = rotation;
            visualRoot.localPosition = position + homeRotation * Vector3.Scale(foot, homeScale) - rotation * Vector3.Scale(foot, scale);
        }
        public IEnumerator Hop(Vector3 targetFeet, SkillPresentation motion, float duration)
        {
            if (painted != null)
            {
                yield return PaintedHop(targetFeet, motion, duration);
                yield break;
            }
            if (trackPaperContact)
            {
                yield return HopPaper(targetFeet, motion, duration);
                yield break;
            }
            moving = true;
            var start = visualRoot.localPosition;
            if (groundAnchor != null && groundAnchor.parent == visualRoot)
                start += visualRoot.localRotation * Vector3.Scale(groundAnchor.localPosition, visualRoot.localScale)
                    - homeRotation * Vector3.Scale(groundAnchor.localPosition, homeScale);
            var foot = Anchor(groundAnchor).position;
            var offset = targetFeet - foot;
            var approach = offset.normalized * Mathf.Max(0, offset.magnitude - motion.hopStopDistance);
            // Convert through the spawned unit so the stage and its camera can be repositioned in the scene.
            var end = start + transform.InverseTransformVector(approach);
            var arc = transform.InverseTransformVector(Vector3.up * motion.hopHeight);
            float elapsed = 0;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                float travel = Mathf.Pow(t, 1.25f);
                float lift = Mathf.Sin(Mathf.PI * Mathf.Pow(t, .68f));
                float spring = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .19f, t));
                float squash = Mathf.Lerp(motion.windupSquash, -.145f, spring)
                    + .145f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, .91f, t));
                var position = Vector3.Lerp(start, end, travel) + arc * lift;
                float tilt = Mathf.Lerp(motion.attackSwing, motion.segmentSwing, spring)
                    * Mathf.Sin(Mathf.PI * Mathf.Lerp(.12f, 1, t));
                var rotation = homeRotation * Quaternion.Euler(0, 0, tilt);
                float dive = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.45f, 1, t));
                ApplyStance(position, rotation, squash, motion.hopDiveStretch * dive);
                rainbowPhase?.Sweep(t);
                var shadowPosition = shadowHome + (trackPaperContact ? Vector3.Lerp(start, end, travel) - home : (end-start)*travel);
                SetContactShadow(shadowPosition, lift);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            ApplyStance(end, homeRotation, motion.landingSquash);
            rainbowPhase?.Sweep(-1);
            SetContactShadow(shadowHome + end - (trackPaperContact ? home : start), 0);
        }
        public IEnumerator PaperStomp(SkillPresentation motion)
        {
            var start = visualRoot.localPosition;
            var rest = home + Vector3.ProjectOnPlane(start - home, Vector3.up);
            var rotation = visualRoot.localRotation;
            float rise = Mathf.Max(.01f, motion.stompLiftTime);
            float drop = Mathf.Max(.01f, motion.stompDropTime);
            float apex = rise + motion.stompHoldTime;
            float duration = apex + drop;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float fall = Mathf.InverseLerp(apex, duration, elapsed);
                float height = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / rise)) * (1 - fall * fall);
                float squash = Mathf.Lerp(motion.windupSquash, -.13f, Mathf.Clamp01(elapsed / rise * 2));
                ApplyStance(rest + Vector3.up * (motion.stompHeight * height), rotation, squash, motion.hopDiveStretch * fall);
                SetContactShadow(shadowHome + rest - home, height);
                rainbowPhase?.Charge(motion.phaseCharge);
                yield return null;
            }
            ApplyStance(rest, rotation, motion.landingSquash);
            SetContactShadow(shadowHome + rest - home, 0);
            rainbowPhase?.Charge(0);
        }
        public IEnumerator Strike(Vector3 target,SkillPresentation motion,float duration)
        {
            Vector3 start=visualRoot.localPosition; Quaternion rotation=visualRoot.localRotation;
            Vector3 delta=transform.InverseTransformVector((target-visualRoot.position).normalized*motion.segmentMotionDistance); float time=0;
            while(time<duration) { float pulse=Mathf.Sin(Mathf.PI*time/Mathf.Max(.001f,duration)); visualRoot.localPosition=start+delta*pulse; visualRoot.localRotation=rotation*Quaternion.Euler(0,0,motion.segmentSwing*pulse); time+=Time.unscaledDeltaTime; yield return null; }
            visualRoot.localPosition=start; visualRoot.localRotation=rotation;
        }
        public IEnumerator OffsetToward(Vector3 target,float distance,float duration,AnimationCurve curve)
        {
            moving=true; Vector3 start=visualRoot.localPosition;
            Vector3 direction=(target-visualRoot.position).normalized; Vector3 delta=transform.InverseTransformVector(direction*distance);
            float t=0; while(t<duration) { visualRoot.localPosition=Vector3.LerpUnclamped(start,home+delta,(curve!=null?curve.Evaluate(t/Mathf.Max(.001f,duration)):Mathf.Clamp01(t/Mathf.Max(.001f,duration)))); t+=Time.unscaledDeltaTime; yield return null; }
            visualRoot.localPosition=home+delta;
        }
        public IEnumerator Return(float duration,AnimationCurve curve,float hopHeight = 0)
        {
            if(visualRoot==null) yield break; Vector3 start=visualRoot.localPosition, startScale=visualRoot.localScale; Quaternion rotation=visualRoot.localRotation; float t=0;
            Vector3 shadowStart = contactShadow != null ? contactShadow.transform.localPosition : Vector3.zero;
            float charge = rainbowPhase != null ? rainbowPhase.ChargeLevel : 0;
            float returnArc = (start-home).sqrMagnitude > .25f ? hopHeight : 0;
            float elevation = paperBow != null ? paperBow.Elevation : 0;
            bool lowerMaster = masterRig != null && masterRig.AttackPose;
            while (t < duration)
            {
                float progress = Mathf.Clamp01(t/duration);
                rainbowPhase?.Charge((1 - progress) * charge);
                float step = curve != null ? curve.Evaluate(progress) : progress;
                if (lowerMaster) masterRig.Recover(progress);
                if (paperBow != null && paperBow.StagedPoses)
                {
                    paperBow.Lower(elevation, step);
                    PoseHunterDetails(0, 0, 0);
                }
                visualRoot.localRotation = Quaternion.Slerp(rotation,homeRotation,progress);
                visualRoot.localPosition = Vector3.LerpUnclamped(start,home,step) + Vector3.up*(4*progress*(1-progress)*returnArc);
                if (paperBow != null || contactShadow != null) visualRoot.localScale = Vector3.Lerp(startScale,homeScale,progress);
                SetContactShadow(Vector3.Lerp(shadowStart, shadowHome, step),
                    trackPaperContact && returnArc > 0 ? 4 * progress * (1 - progress) * .35f : 0);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            ResetMotion();
        }
        public IEnumerator Hit(SkillPresentation motion,float duration,Vector3? source = null)
        {
            bool resume = neutralIdle != null && neutralIdle.Visible;
            neutralIdle?.Hide();
            yield return HitAction(motion, duration, source);
            if (resume && gameObject.activeInHierarchy) neutralIdle.Show();
        }

        IEnumerator HitAction(SkillPresentation motion,float duration,Vector3? source)
        {
            if (masterRig != null)
            {
                float direction = source.HasValue && source.Value.x < transform.position.x ? -1 : 1;
                for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
                {
                    float t = elapsed / duration;
                    masterRig.Hit(direction * Mathf.Sin(Mathf.PI * Mathf.Pow(t, .68f)) * (1 - .36f*t));
                    yield return null;
                }
                masterRig.Idle();
                yield break;
            }
            if (painted != null)
            {
                string key = source.HasValue && source.Value.x > transform.position.x ? "hit-right" : "hit-left";
                yield return painted.Play(key, duration, resumeIdle: !moving);
                yield break;
            }
            if (trackPaperContact && paperBow != null && source.HasValue)
            {
                yield return HunterHit(motion, duration, source.Value);
                yield break;
            }
            if (motion.landingSquash > 0)
            {
                yield return Feedback(motion.hitTint,duration,motion.hitDistance,motion.hitShakeFrequency,motion.hitCurve,motion.landingSquash);
                yield break;
            }
            Vector3 scale=visualRoot.localScale; visualRoot.localScale=scale*motion.hitScale;
            yield return Feedback(motion.hitTint,duration,motion.hitDistance,motion.hitShakeFrequency,motion.hitCurve);
            visualRoot.localScale=scale;
        }
        public IEnumerator Feedback(Color tint,float duration,float distance,float frequency,AnimationCurve curve,float squash = 0)
        {
            if (painted != null || masterRig != null)
            {
                for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime) yield return null;
                yield break;
            }
            bool wasMoving = moving;
            moving=true; Vector3 start=visualRoot.localPosition; RestoreTint();
            var initialScale = visualRoot.localScale;
            var initialRotation = visualRoot.localRotation;
            var foot = groundAnchor != null && groundAnchor.parent == visualRoot ? groundAnchor.localPosition : Vector3.zero;
            flashing=GetComponentsInChildren<Renderer>().Where(renderer => renderer is not SpriteRenderer).ToArray();
            priorBlocks=new MaterialPropertyBlock[flashing.Length];
            for(int i=0;i<flashing.Length;i++)
            {
                priorBlocks[i]=new MaterialPropertyBlock(); flashing[i].GetPropertyBlock(priorBlocks[i]);
                var block=new MaterialPropertyBlock(); flashing[i].GetPropertyBlock(block); block.SetColor("_BaseColor",tint); block.SetColor("_Color",tint); flashing[i].SetPropertyBlock(block);
            }
            sprites=GetComponentsInChildren<SpriteRenderer>().Where(s=>s!=contactShadow).ToArray(); priorColors=sprites.Select(s=>s.color).ToArray(); foreach(var sprite in sprites) sprite.color=tint;
            float time=0;
            while (time < duration)
            {
                float t = time/duration;
                float envelope = curve != null ? curve.Evaluate(t) : 1-t;
                float shake = Mathf.Sin(time*frequency*Mathf.PI*2)*envelope;
                Vector3 offset = Vector3.right*(shake*distance);
                if (squash > 0)
                {
                    var scale = Vector3.Scale(initialScale,new Vector3(1+squash*envelope*.45f,1-squash*envelope,1));
                    offset += initialRotation * Vector3.Scale(foot,initialScale-scale);
                    visualRoot.localScale = scale;
                    visualRoot.localRotation = initialRotation*Quaternion.Euler(0,0,shake*4);
                }
                visualRoot.localPosition = start+offset;
                time += Time.unscaledDeltaTime;
                yield return null;
            }
            RestoreTint();
            visualRoot.localPosition = start;
            if (squash > 0) { visualRoot.localScale = initialScale; visualRoot.localRotation = initialRotation; }
            moving = wasMoving;
        }
        public IEnumerator Die(float duration,AnimationCurve curve,Vector3 scale)
        {
            if (HasLightSpiritActions)
            {
                yield return neutralIdle.PlayAction("defeat");
                yield break;
            }
            neutralIdle?.Hide();
            if (painted != null)
            {
                if (HasSlimeActions)
                {
                    painted.BeginSlimeDefeat();
                    yield return painted.FinishSlimeAction();
                }
                else yield return painted.Play("death");
                gameObject.SetActive(false);
                yield break;
            }
            moving=true; float t=0; Vector3 start=visualRoot.localScale;
            if (deathOpacity != null)
            {
                retiringSprites = GetComponentsInChildren<SpriteRenderer>(true);
                retiringColors = retiringSprites.Select(renderer => renderer.color).ToArray();
            }
            while (t < duration)
            {
                float progress = t / duration;
                visualRoot.localScale = Vector3.LerpUnclamped(start, Vector3.Scale(homeScale, scale), curve != null ? curve.Evaluate(progress) : progress);
                if (retiringSprites != null)
                {
                    float alpha = Mathf.Clamp01(deathOpacity.Evaluate(progress));
                    for (int i = 0; i < retiringSprites.Length; i++)
                    {
                        var color = retiringColors[i];
                        color.a *= alpha;
                        retiringSprites[i].color = color;
                    }
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            gameObject.SetActive(false);
        }
        void RestoreDeathOpacity()
        {
            if (retiringSprites == null) return;
            for (int i = 0; i < retiringSprites.Length; i++)
                if (retiringSprites[i] != null) retiringSprites[i].color = retiringColors[i];
            retiringSprites = null;
            retiringColors = null;
        }
        void OnDisable() { if(graph.IsValid()) graph.Destroy(); RestoreTint(); }
        void OnDestroy() { if(graph.IsValid()) graph.Destroy(); }
        public void Initialize()
        {
            if (visualRoot == null) visualRoot = transform;
            if (materialOverride != null) foreach(var r in GetComponentsInChildren<Renderer>()) r.sharedMaterial = materialOverride;
            if (spriteRenderer != null)
            {
                homeSprite = sprite != null ? sprite : spriteRenderer.sprite;
                SetPose(homeSprite);
                homeSpriteColor = spriteRenderer.color;
            }
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (contactShadow != null) { shadowHome = contactShadow.transform.localPosition; shadowColor = contactShadow.color; }
            if (animator != null && animatorController != null) animator.runtimeAnimatorController = animatorController;
            visualRoot.localScale = Vector3.Scale(visualRoot.localScale,visualScale);
            home=visualRoot.localPosition; homeScale=visualRoot.localScale; homeRotation=visualRoot.localRotation;
            InitializePaperDetails();
            painted?.Idle();
            masterRig?.Idle();
            neutralIdle?.Show();
            Play(motion != null ? motion.idleState : "Idle");
        }
        public Transform Anchor(Transform anchor) => anchor != null ? anchor : visualRoot != null ? visualRoot : transform;
        public void Play(string state)
        {
            if (HasLightSpiritActions || masterRig != null || painted != null || !gameObject.activeInHierarchy || animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(state)) return;
            int hash = Animator.StringToHash(state); if(animator.HasState(0, hash)) animator.CrossFade(hash,Mathf.Max(0,animatorTransition));
        }
    }
}
