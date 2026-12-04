using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Qiling
{
    public partial class BattleDemo
    {
        const float RapidLaunchInterval = .12f;

        static bool IsRapidVolley(BattleVisualEvent e, SkillPresentation motion) =>
            e.skill == "连射" && motion.paperVolley == PaperVolley.Rapid;

        sealed class PaperShot
        {
            public BattleVisualEvent launch, impact;
            public Vector3 target;
            public bool launched, arrived;
            public Vector3 origin;
            public float travel;
            public bool Pursuit => launch.segment?.Contains("追击") == true;
        }

        sealed class RapidCastPlayback
        {
            public readonly Dictionary<int, PaperShot> shots = new();
            public readonly Queue<PaperShot> ready = new();
            public string actor;
            public bool animationDone;
        }

        RapidCastPlayback StartRapidCast(BattleVisualEvent cast, UnitPresentation actor, SkillPresentation motion)
        {
            var playback = new RapidCastPlayback { actor = cast.actor };
            int depth = 0;
            for (int i = cast.eventIndex + 1; i < battle.VisualEvents.Count; i++)
            {
                var e = battle.VisualEvents[i];
                if (e.node == VisualNode.CastEnd)
                {
                    if (depth == 0) break;
                    depth--;
                }
                if (e.node == VisualNode.CastStart) depth++;
                if (depth != 0 || e.node != VisualNode.Launch || e.actor != cast.actor || e.skill != cast.skill) continue;
                playback.shots.Add(i, new PaperShot { launch = e, impact = FindLaunchImpact(e) });
            }
            cosmeticRoutines.Add(StartCoroutine(AnimateRapidCast(playback, actor.neutralIdle, motion)));
            cosmeticRoutines.Add(StartCoroutine(DispatchRapidArrows(playback, motion)));
            return playback;
        }

        IEnumerator AnimateRapidCast(RapidCastPlayback playback, NeutralLightSpiritIdle archer, SkillPresentation motion)
        {
            foreach (var group in playback.shots.Values.OrderBy(shot => shot.launch.eventIndex).GroupBy(shot => shot.launch.chainSlot))
            {
                archer.BeginAttack();
                yield return archer.ReleaseArrow();
                Vector3 from = archer.ArrowOrigin;
                float travel = 0;
                foreach (var shot in group)
                {
                    var target = Rig(shot.launch.target);
                    shot.origin = from;
                    shot.target = target != null ? target.Anchor(target.hitAnchor).position : from;
                    travel = Mathf.Max(travel, TravelDuration(motion, from, shot.target));
                }
                foreach (var shot in group)
                {
                    shot.travel = travel;
                    playback.ready.Enqueue(shot);
                }
                // Advancing the actor depends solely on the end of the authored recovery.
                yield return archer.FinishAction();
            }
            playback.animationDone = true;
        }

        IEnumerator DispatchRapidArrows(RapidCastPlayback playback, SkillPresentation motion)
        {
            float nextLaunch = 0;
            while (!playback.animationDone || playback.ready.Count > 0)
            {
                if (playback.ready.Count == 0 || Time.unscaledTime < nextLaunch)
                {
                    yield return null;
                    continue;
                }
                var shot = playback.ready.Dequeue();
                nextLaunch = Time.unscaledTime + RapidLaunchInterval;
                cosmeticRoutines.Add(StartCoroutine(FlyRapidArrow(shot, motion)));
            }
        }

        IEnumerator FlyRapidArrow(PaperShot shot, SkillPresentation motion)
        {
            shot.launched = true;
            yield return Flight(shot.launch, motion, shot.origin, shot.target, shot.travel,
                release: false, skim: shot.impact?.dodged == true);
            shot.arrived = true;
        }

        BattleVisualEvent FindLaunchImpact(BattleVisualEvent launch)
        {
            for (int i = launch.eventIndex + 1; i < battle.VisualEvents.Count; i++)
            {
                var e = battle.VisualEvents[i];
                if (e.node == VisualNode.Launch || e.node == VisualNode.CastStart || e.node == VisualNode.CastEnd || e.node == VisualNode.ActionEnd) return null;
                if (e.node == VisualNode.Impact && e.actor == launch.actor && e.target == launch.target && e.skill == launch.skill
                    && e.segment == launch.segment && e.playbackGroup == launch.playbackGroup) return e;
            }
            return null;
        }

        List<PaperShot> CollectPaperShots(BattleVisualEvent first, RapidCastPlayback scheduled = null)
        {
            var shots = new List<PaperShot>();
            bool rapid = IsRapidVolley(first, Motion(first));
            PaperShot pending = null;
            for (int i = presentationCursor; i < battle.VisualEvents.Count; i++)
            {
                var e = battle.VisualEvents[i];
                if (e.node == VisualNode.CastStart || e.node == VisualNode.CastEnd || e.node == VisualNode.ActionEnd) break;
                if (e.node == VisualNode.Launch)
                {
                    if (pending != null || e.actor != first.actor || e.flightFrom != first.actor || e.skill != first.skill) break;
                    if (rapid && e.chainSlot != first.chainSlot) break;
                    pending = scheduled != null && scheduled.shots.TryGetValue(e.eventIndex, out var shot)
                        ? shot : new PaperShot { launch = e };
                }
                if (e.node != VisualNode.Impact || pending == null || e.actor != first.actor || e.skill != first.skill
                    || e.target != pending.launch.target || e.playbackGroup != pending.launch.playbackGroup || e.segment != pending.launch.segment) continue;
                pending.impact = e;
                shots.Add(pending);
                pending = null;
            }
            return shots;
        }

        IEnumerator PlayPaperVolley(BattleVisualEvent first, List<PaperShot> shots, bool independentlyScheduled = false)
        {
            var motion = Motion(first);
            var archer = Rig(first.actor);
            var spriteArcher = IsLightSpiritShot(first, archer) ? archer.neutralIdle : null;
            var from = spriteArcher != null ? spriteArcher.ArrowOrigin : archer != null ? archer.ProjectileOrigin : Vector3.zero;
            var byEvent = new Dictionary<int, PaperShot>();
            float flightTime = 0;
            foreach (var shot in shots)
            {
                if (!independentlyScheduled)
                {
                    var target = Rig(shot.impact.target);
                    shot.target = target != null ? target.Anchor(target.hitAnchor).position : from;
                    flightTime = Mathf.Max(flightTime, TravelDuration(motion, from, shot.target));
                }
                byEvent.Add(shot.launch.eventIndex, shot);
                byEvent.Add(shot.impact.eventIndex, shot);
            }
            bool fan = motion.paperVolley == PaperVolley.Fan;
            bool rapid = IsRapidVolley(first, motion);
            int nativeCount = shots.Count(shot => !shot.Pursuit);
            float interval = Mathf.Max(motion.minimumVolleyInterval,
                Mathf.Min(motion.volleyInterval, motion.volleyWindow / Mathf.Max(1, shots.Count - 1)));
            var handles = new List<Coroutine>();
            int batch = ++playbackBatch;
            for (int i = 0; !independentlyScheduled && i < shots.Count; i++)
            {
                var shot = shots[i];
                float delay = rapid && i > 0 ? RapidLaunchInterval
                    : fan ? Mathf.Max(0, i - nativeCount + 1) * interval : i * interval;
                float spread = fan && nativeCount > 1 && !shot.Pursuit
                    ? Mathf.Lerp(-motion.fanSpread, motion.fanSpread, 1f - i / (float)(nativeCount - 1))
                    : 0;
                bool sameRelease = fan && i > 0 && !shot.Pursuit;
                var preceding = i == 0 ? null : sameRelease ? shots[0] : shots[i - 1];
                handles.Add(StartCoroutine(PlayPaperShot(shot, motion, from, delay, flightTime, spread, i == 0, !fan || i == 0,
                    spriteArcher, preceding, sameRelease, rapid)));
            }
            cosmeticRoutines.AddRange(handles);
            if (fan && spriteArcher == null)
                ShowFanEffect(motion, from, shots[0].target);

            int end = shots[shots.Count - 1].impact.eventIndex + 1;
            while (end < battle.VisualEvents.Count)
            {
                var next = battle.VisualEvents[end].node;
                if (next == VisualNode.Launch || next == VisualNode.CastStart || next == VisualNode.CastEnd || next == VisualNode.ActionEnd) break;
                end++;
            }
            var reactions = new HashSet<UnitPresentation>();
            var deaths = new List<(UnitPresentation rig, SkillPresentation style)>();
            var defeated = new HashSet<string>();
            for (int i = presentationCursor; i < end; i++)
                if (battle.VisualEvents[i].node == VisualNode.Death) defeated.Add(battle.VisualEvents[i].target);

            // The flights overlap. Snapshots are still committed one at a time in engine order.
            while (presentationCursor < end)
            {
                var e = battle.VisualEvents[presentationCursor];
                var target = Rig(e.target);
                var style = Motion(e);
                byEvent.TryGetValue(e.eventIndex, out var shot);
                if (e.node == VisualNode.Launch && shot != null && (spriteArcher != null || rapid))
                    while (!shot.launched) yield return null;
                if (e.node == VisualNode.Impact && shot != null)
                    while (!shot.arrived) yield return null;
                Vector3 destination = shot?.target ?? (target != null ? target.Anchor(target.hitAnchor).position : from);
                var origin = shot != null && shot.launched ? shot.origin : from;
                playbackTarget = e.target;
                FadeCleansedIcons(e);
                RecordVisual(e, origin, destination, batch);
                if (e.node == VisualNode.Impact)
                {
                    impactPositions[e.target] = destination;
                    Floating(e, destination);
                    ShowImpactCue(e, style, destination);
                    if (target != null && target.HasLightSpiritActions)
                    {
                        Refresh();
                        yield return PlayImpactReaction(e, target, style, origin, 1, false);
                    }
                    else if ((HasBodyHit(e) || target?.painted != null && (e.dodged || e.blocked))
                        && target != null && !defeated.Contains(e.target) && reactions.Add(target))
                    {
                        var reaction = target.motion ?? style;
                        target.Play(reaction.hitState);
                        var response = HasBodyHit(e) ? target.Hit(reaction, Duration(reaction.hitDuration), from)
                            : target.painted.Play(e.dodged ? "dodge" : "block", resumeIdle: true);
                        var handle = StartCoroutine(Cosmetic(response, () => reactions.Remove(target)));
                        handles.Add(handle);
                        cosmeticRoutines.Add(handle);
                    }
                }
                if (e.node == VisualNode.Heal || e.node == VisualNode.Shield)
                {
                    bool heal = e.node == VisualNode.Heal;
                    Floating(e, destination);
                    Effect(heal ? style.healEffect : style.shieldEffect, destination, style);
                    Sound(heal ? style.healSound : style.shieldSound, style.volume);
                }
                if (e.node == VisualNode.Death && target != null)
                {
                    var death = target.motion ?? style;
                    if (target.HasLightSpiritActions)
                    {
                        Effect(death.deathEffect, target.Anchor(target.groundAnchor).position, death);
                        yield return target.Die(Duration(death.deathDuration), death.moveCurve, death.deathScale);
                    }
                    else deaths.Add((target, death));
                }
                Refresh();
            }
            while (reactions.Count > 0) yield return null;
            foreach (var handle in handles) cosmeticRoutines.Remove(handle);
            var exits = new List<IEnumerator>();
            foreach (var (target, style) in deaths)
            {
                Effect(style.deathEffect, target.Anchor(target.groundAnchor).position, style);
                target.Play(style.deathState);
                target.PlayClip(style.deathClip, style.deathDuration);
                exits.Add(target.Die(Duration(style.deathDuration), style.moveCurve, style.deathScale));
            }
            if (exits.Count > 0) yield return Together(exits);
        }

        IEnumerator PlayPaperShot(PaperShot shot, SkillPresentation motion, Vector3 from, float delay, float travel,
            float spread, bool release, bool sound, NeutralLightSpiritIdle spriteArcher, PaperShot preceding, bool sameRelease, bool rapid)
        {
            if (rapid && preceding != null)
            {
                while (!preceding.launched) yield return null;
                yield return Delay(delay);
                from = preceding.origin;
            }
            else
            {
                // Avoid yielding an extra frame for the lead shot or each member of an instantaneous fan.
                if (delay > 0) yield return Delay(delay);
                if (spriteArcher != null)
                {
                    if (preceding != null)
                        while (!preceding.launched) yield return null;
                    if (sameRelease) from = preceding.origin;
                    else
                    {
                        yield return spriteArcher.ReleaseArrow();
                        from = spriteArcher.ArrowOrigin;
                        if (motion.paperVolley == PaperVolley.Fan && release) ShowFanEffect(motion, from, shot.target);
                    }
                }
            }
            shot.origin = from;
            shot.launched = true;
            yield return Flight(shot.launch, motion, from, shot.target, travel, release: release, playSound: sound, spread: spread,
                skim: shot.impact.dodged);
            shot.arrived = true;
        }

        void ShowFanEffect(SkillPresentation motion, Vector3 from, Vector3 target)
        {
            var flare = Effect(motion.fanEffect, from, motion);
            if (flare == null || Camera.main == null) return;
            var camera = Camera.main.transform;
            Vector3 axis = camera.InverseTransformDirection(target - from);
            flare.transform.rotation = camera.rotation * Quaternion.Euler(0, 0, Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg);
        }

        SkillPresentation DaylightMotion(string id) => Storybook?.skillMotions?.Find(entry => entry.id == id)?.motion;

        void ShowImpactCue(BattleVisualEvent e, SkillPresentation motion, Vector3 point)
        {
            if (UsesDaylight && e.segment == "中毒即时层数跳伤")
            {
                var poison = DaylightMotion("毒箭矢");
                if (poison?.poisonTickEffect != null)
                {
                    Effect(poison.poisonTickEffect, point, poison);
                    Sound(poison.poisonTickSound, poison.volume);
                    return;
                }
            }
            if (UsesDaylight && e.shield > 0)
            {
                var ward = DaylightMotion("疾风护盾");
                if (ward?.absorbEffect != null)
                {
                    Effect(ward.absorbEffect, point, ward);
                    Sound(ward.absorbSound, ward.volume);
                    if (e.damage == 0) return;
                }
            }
            var defense = UsesDaylight && e.dodged ? DaylightMotion("灵巧闪避") ?? motion : motion;
            Effect(e.dodged ? defense.dodgeEffect : e.blocked ? motion.blockEffect : motion.impactEffect, point, motion,
                e.dodged || e.blocked ? null : motion.impactTint);
            Sound(e.dodged ? defense.dodgeSound : e.blocked ? motion.blockSound : motion.impactSound, motion.volume);
        }

        void FadeCleansedIcons(BattleVisualEvent e)
        {
            if (!UsesDaylight || e.node != VisualNode.StateChanged || e.skill != "风之驱散" || e.segment != nameof(EffectKind.Cleanse)) return;
            int index = battle.Units.FindIndex(unit => unit.id == e.target);
            if (index < 0 || index >= unitViews.Count) return;
            var current = DisplayUnit(battle.Units[index]);
            var after = e.units?.Find(unit => unit.id == e.target);
            var row = unitViews[index].statusIcons;
            if (after?.states == null || row == null) return;
            int offset = current.shield > 0 ? 1 : 0;
            for (int i = 0; i < current.states.Count && i + offset < row.childCount; i++)
            {
                var state = current.states[i];
                if (after.states.Any(item => item.key == state.key && item.kind == state.kind && item.source == state.source)) continue;
                var icon = row.GetChild(i + offset).gameObject;
                if (!icon.activeInHierarchy) continue;
                var ghost = Instantiate(icon, uiPage.transform, true);
                ghost.name = "Cleansed Status";
                foreach (var graphic in ghost.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
                transientViews.Add(ghost);
                const float lifetime = .34f;
                lastTemporaryExpiry = Mathf.Max(lastTemporaryExpiry, Time.unscaledTime + lifetime);
                StartCoroutine(DriftCleansedIcon(ghost, lifetime));
            }
        }

        IEnumerator DriftCleansedIcon(GameObject ghost, float duration)
        {
            var rect = (RectTransform)ghost.transform;
            var opacity = ghost.GetOrAdd<CanvasGroup>();
            var start = rect.anchoredPosition;
            for (float elapsed = 0; elapsed < duration && ghost != null; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / duration;
                rect.anchoredPosition = start + new Vector2(54, 34) * t;
                opacity.alpha = 1 - t;
                yield return null;
            }
            if (ghost != null)
            {
                transientViews.Remove(ghost);
                Destroy(ghost);
            }
        }
    }
}
