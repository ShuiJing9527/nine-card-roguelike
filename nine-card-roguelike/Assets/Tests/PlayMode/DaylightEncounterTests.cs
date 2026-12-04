using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Qiling.Tests
{
    public class DaylightEncounterTests
    {
        BattleDemo demo;

        [UnitySetUp]
        public IEnumerator StartEncounter()
        {
            DebugFiles.RootOverride = Path.GetFullPath("../Validation/DebugTestFiles/" + Guid.NewGuid().ToString("N"));
            yield return LoadEncounter();
        }

        IEnumerator LoadEncounter()
        {
            SceneManager.LoadScene("BattleDemo");
            yield return null;
            yield return null;
            demo = Object.FindFirstObjectByType<BattleDemo>();
            Assert.IsTrue(demo.viewConfig.ActiveStorybook.daylight);
            Object.FindFirstObjectByType<InputField>().text = "12345";
            DemoFlowTests.Find("开始战斗").onClick.Invoke();
            demo.clockScale = 0;
            demo.enemyActionDelay = .01f;
        }

        [UnityTearDown]
        public IEnumerator ResetStorage()
        {
            DebugFiles.RootOverride = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator BookOpensThenWindAndFireLoopWithPortraitOnlyRailAndFiveSlots()
        {
            var book = Object.FindFirstObjectByType<PopupBookStage>();
            Assert.NotNull(book);
            Assert.IsTrue(book.IsOpening);
            var page = book.transform.Find("Left half · hinge on gutter");
            var folded = page.localRotation;
            Assert.IsNull(GameObject.Find("Slot 0"));
            yield return DemoFlowTests.WaitForBook();
            Assert.Greater(Quaternion.Angle(folded, page.localRotation), 75);
            Assert.AreEqual(3, demo.Battle.Units.Count);
            Assert.AreEqual(100, demo.Battle.Player.hp);
            Assert.AreEqual(60, demo.Battle.Units[1].hp);
            Assert.AreEqual(440, demo.Battle.Units[2].hp);

            var loops = book.GetComponentsInChildren<PaperSpriteLoop>();
            var leaves = loops.Where(loop => loop.strip != "SacredFire").ToArray();
            Assert.GreaterOrEqual(leaves.Length, 15);
            var leafFrames = leaves.Select(wind => wind.artwork.sprite).ToArray();
            var pivots = leaves.Select(wind => wind.transform.localPosition).ToArray();
            var fixedTrunk = book.transform.Find("Fixed West Oak/Oak trunk stays fixed");
            var trunkAngle = fixedTrunk.localRotation;
            var flame = loops.Single(loop => loop.strip == "SacredFire");
            var fireFrame = flame.artwork.sprite;
            var fireScale = flame.transform.localScale;
            yield return new WaitForSecondsRealtime(.83f);
            Assert.Greater(leaves.Where((wind, i) => leafFrames[i] != wind.artwork.sprite).Count(), 10);
            CollectionAssert.AreEqual(pivots, leaves.Select(wind => wind.transform.localPosition));
            Assert.AreEqual(trunkAngle, fixedTrunk.localRotation);
            Assert.AreNotEqual(fireFrame, flame.artwork.sprite);
            Assert.AreEqual(fireScale, flame.transform.localScale);

            demo.clockScale = 1000;
            for (int i = 0; i < 120 && demo.Battle.Active != demo.Battle.Player; i++) yield return null;
            demo.clockScale = 0;
            Assert.AreSame(demo.Battle.Player, demo.Battle.Active);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.AreEqual(5, Enumerable.Range(0, 5).Count(i => GameObject.Find("Slot " + i) != null));
            Assert.AreEqual(0, demo.authoredBattle.transform.Cast<Transform>().Count(t => t.name == "Progress Tick" && t.gameObject.activeSelf));
            var railAvatars = demo.authoredBattle.transform.Cast<Transform>().Where(t => t.name.StartsWith("Action Avatar ")).ToArray();
            Assert.AreEqual(3, railAvatars.Count(t => t.gameObject.activeSelf));
            Assert.IsTrue(railAvatars.All(t => !t.GetComponentsInChildren<Text>().Any(label => label.enabled)));
            var faces = demo.authoredBattle.transform.Find("Hand Faces");
            Assert.AreEqual(9, faces.childCount);
            Assert.AreEqual(9, faces.GetComponentsInChildren<Image>()
                .Where(image => image.name == "Replaceable Skill Icon").Select(image => image.sprite).Distinct().Count());
            Capture("Orderlands-FirstEncounter");
        }

        [UnityTest]
        public IEnumerator SingleAndMultipleShotsUseRealDamageAndWardAndFocusHaveDistinctEffects()
        {
            yield return DemoFlowTests.WaitForBook();
            var theme = demo.viewConfig.ActiveStorybook;
            var hunter = Hunter();
            ForceTurn(demo.Battle.Player);
            yield return null;
            Select("2. 破风箭");
            yield return null;
            Assert.AreEqual("idle", hunter.neutralIdle.CurrentAction);
            Confirm();
            bool drew = false;
            bool launched = false;
            yield return Watch(() =>
            {
                drew |= hunter.neutralIdle.artwork.sprite.name == "Attack_02";
                if (launched || GameObject.Find(theme.skillMotions.Find(entry => entry.id == "破风箭").motion.projectile.name + "(Clone)") == null) return;
                Assert.AreEqual("Attack_03", hunter.neutralIdle.artwork.sprite.name);
                launched = true;
                Capture("LightSpirit-Release");
            });
            Assert.IsTrue(drew && launched);
            Assert.AreEqual(1, demo.PresentationTrace.Count(node => node.skill == "破风箭" && node.damageIndex >= 0 && node.node == VisualNode.Impact));

            ForceTurn(demo.Battle.Player);
            yield return null;
            Select("1. 连射", "2. 破风箭", "3. 多重扫射", "4. 疾风护盾", "6. 风之驱散");
            yield return null;
            demo.authoredBattle.transform.Find("Unit 2").GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            Confirm();
            bool captured = false;
            string previousSprite = null;
            int releases = 0;
            yield return Watch(() =>
            {
                string sprite = hunter.neutralIdle.artwork.sprite.name;
                if (sprite == "Attack_03" && sprite != previousSprite) releases++;
                previousSprite = sprite;
                if (captured || GameObject.Find(hunter.motion.projectile.name + "(Clone)") == null) return;
                captured = true;
                Capture("Orderlands-RapidVolley");
            });
            var hits = demo.PresentationTrace.Where(node => node.skill == "连射" && node.damageIndex >= 0 && node.node == VisualNode.Impact).ToArray();
            Assert.Greater(hits.Length, 1);
            Assert.AreEqual(5, releases, "Each executed slot has its own release.");
            Assert.AreEqual(hits.Length, hits.Select(hit => hit.frame).Distinct().Count());
            foreach (var hit in hits)
            {
                Assert.AreEqual(demo.Battle.Damage[hit.damageIndex].hpLost, hit.damage);
                if (hit.damage > 0) Assert.IsTrue(demo.FloatingTextTrace.Any(number => number.damageIndex == hit.damageIndex));
            }
            Assert.IsNull(GameObject.Find("Slot 0"));

            foreach (var enemy in demo.Battle.Units.Where(unit => !unit.player)) enemy.hp = 999;
            ForceTurn(demo.Battle.Player);
            yield return null;
            Select("3. 多重扫射");
            yield return null;
            Confirm();
            previousSprite = null;
            releases = 0;
            yield return Watch(() =>
            {
                string sprite = hunter.neutralIdle.artwork.sprite.name;
                if (sprite == "Attack_03" && sprite != previousSprite) releases++;
                previousSprite = sprite;
            });
            var fan = demo.PresentationTrace.Where(node => node.skill == "多重扫射" && node.node == VisualNode.Launch).ToArray();
            Assert.AreEqual(2, fan.Length);
            Assert.AreEqual(1, releases);
            Assert.AreEqual(fan[0].from, fan[1].from);

            foreach (var check in new[] { (card: "4. 疾风护盾", id: "疾风护盾", fx: "WardFx"), (card: "9. 鹰眼校准", id: "鹰眼校准", fx: "FocusFx") })
            {
                ForceTurn(demo.Battle.Player);
                yield return null;
                Select(check.card);
                yield return null;
                Confirm();
                bool displayed = false;
                yield return Watch(() => displayed |= GameObject.Find(check.fx + "(Clone)") != null);
                Assert.IsNotNull(theme.skillMotions.Find(entry => entry.id == check.id).motion);
                Assert.IsTrue(displayed, check.id);
            }
        }

        [UnityTest]
        public IEnumerator RapidVolleyUsesActualLaunchesAndIndependentWakes()
        {
            var defaults = DebugLoadout.Initial(demo.catalog, "猎弓");
            var native = defaults.Copy();
            Assert.IsNull(native.SetTrait(demo.catalog, "猎弓_1", 0, "延续"));
            yield return StartRapidEncounter(native);
            yield return CheckRapidVolley(false, 1, "1. 连射");

            yield return StartRapidEncounter(defaults);
            yield return CheckRapidVolley(true, 3, "1. 连射", "2. 破风箭", "3. 多重扫射");
        }

        [UnityTest]
        public IEnumerator RapidVolleyWaitsForEachContributingChainSlot()
        {
            var profile = DebugLoadout.Initial(demo.catalog, "猎弓");
            Assert.IsNull(profile.SetTrait(demo.catalog, "猎弓_1", 0, "延续"));
            Assert.IsNull(profile.SetTrait(demo.catalog, "猎弓_2", 0, "追击"));
            Assert.IsNull(profile.SetTrait(demo.catalog, "猎弓_3", 0, "追击"));
            yield return StartRapidEncounter(profile);
            demo.Battle.Units[1].hp = 0;
            yield return CheckRapidVolley(true, 3, "1. 连射", "2. 破风箭", "3. 多重扫射");
        }

        [UnityTest]
        public IEnumerator RapidVolleyPlaysFullAnimationForThreeAndFiveSlots()
        {
            var profile = DebugLoadout.Initial(demo.catalog, "猎弓");
            Assert.IsNull(profile.SetTrait(demo.catalog, "猎弓_1", 0, "延续"));
            yield return StartRapidEncounter(profile);
            demo.Battle.Units[1].hp = 0;
            yield return CheckRapidVolley(false, 3, "1. 连射", "2. 破风箭", "3. 多重扫射");

            yield return StartRapidEncounter(profile);
            demo.Battle.Units[1].hp = 0;
            yield return CheckRapidVolley(false, 5, "1. 连射", "2. 破风箭", "3. 多重扫射", "4. 疾风护盾", "5. 灵巧闪避");
        }

        [UnityTest]
        public IEnumerator RapidVolleyStartsNextDrawWhilePriorArrowsAreInFlight()
        {
            var profile = DebugLoadout.Initial(demo.catalog, "猎弓");
            Assert.IsNull(profile.SetTrait(demo.catalog, "猎弓_1", 1, "追击"));
            Assert.IsNull(profile.SetTrait(demo.catalog, "猎弓_1", 2, "追击"));
            yield return StartRapidEncounter(profile);
            demo.Battle.Units[1].hp = 0;
            yield return CheckRapidVolley(true, 5, true, "1. 连射", "2. 破风箭", "3. 多重扫射", "4. 疾风护盾", "5. 灵巧闪避");
        }

        IEnumerator StartRapidEncounter(DebugLoadout profile)
        {
            var session = new DebugSession();
            session.Save(profile);
            Directory.CreateDirectory(DebugFiles.Root);
            File.WriteAllText(Path.Combine(DebugFiles.Root, "profiles.json"), JsonUtility.ToJson(session));
            yield return LoadEncounter();
            yield return DemoFlowTests.WaitForBook();
        }

        IEnumerator CheckRapidVolley(bool withPursuit, int expectedGroups, params string[] cards) =>
            CheckRapidVolley(withPursuit, expectedGroups, false, cards);

        IEnumerator CheckRapidVolley(bool withPursuit, int expectedGroups, bool requireOverlap, params string[] cards)
        {
            var hunter = Hunter().neutralIdle;
            ForceTurn(demo.Battle.Player);
            yield return null;
            Select(cards);
            yield return null;
            var plan = demo.Battle.Plan(demo.Battle.Player, demo.CurrentSequence);
            int start = demo.Battle.VisualEvents.Count;
            Confirm();

            var spawned = new System.Collections.Generic.HashSet<int>();
            var launchOrder = new System.Collections.Generic.List<int>();
            var trails = new System.Collections.Generic.HashSet<int>();
            var echoes = new System.Collections.Generic.HashSet<int>();
            var stopped = new System.Collections.Generic.HashSet<int>();
            bool simultaneousFlight = false;
            bool nextDrawOverlapped = false;
            string previous = null;
            var attackPhases = new System.Collections.Generic.List<string>();
            var drawTimes = new System.Collections.Generic.List<float>();
            int lastLaunchFrame = -1;
            yield return Watch(() =>
            {
                string sprite = hunter.artwork.sprite.name;
                if (sprite != previous && (sprite == "Attack_00" || sprite == "Attack_03" || sprite == "Attack_07"))
                    attackPhases.Add(sprite);
                bool startingDraw = sprite == "Attack_00" && sprite != previous;
                if (startingDraw) drawTimes.Add(Time.unscaledTime);
                previous = sprite;
                int flying = 0;
                foreach (var wake in Object.FindObjectsByType<RapidArrowWake>(FindObjectsSortMode.None))
                {
                    int id = wake.GetInstanceID();
                    if (spawned.Add(id))
                    {
                        Assert.Greater(Time.frameCount, lastLaunchFrame, "Each arrow has a distinct launch frame.");
                        lastLaunchFrame = Time.frameCount;
                        launchOrder.Add(wake.LaunchEventIndex);
                    }
                    var arrow = wake.transform.Find("Replaceable arrow").GetComponent<SpriteRenderer>();
                    var trail = wake.GetComponentInChildren<TrailRenderer>();
                    var echo = wake.transform.Find("Arrow afterimage").GetComponent<SpriteRenderer>();
                    if (arrow.enabled)
                    {
                        flying++;
                        if (startingDraw && demo.Battle.VisualEvents[wake.LaunchEventIndex].chainSlot < drawTimes.Count)
                            nextDrawOverlapped = true;
                    }
                    else
                    {
                        Assert.IsFalse(trail.emitting);
                        stopped.Add(id);
                    }
                    if (trail.positionCount >= 2) trails.Add(id);
                    if (echo.enabled)
                    {
                        Assert.Less(echo.color.a, .25f);
                        echoes.Add(id);
                    }
                }
                simultaneousFlight |= flying >= 2;
            });

            var events = demo.Battle.VisualEvents.Skip(start).Where(node => node.skill == "连射").ToArray();
            var launches = events.Where(node => node.node == VisualNode.Launch).ToArray();
            var impacts = events.Where(node => node.node == VisualNode.Impact && node.damageIndex >= 0).ToArray();
            int pursuits = launches.Count(node => node.segment.Contains("追击"));
            Assert.AreEqual(withPursuit, pursuits > 0);
            Assert.AreEqual(plan.nativeSegments, launches.Length - pursuits, "Every native segment fired in this fixture.");
            Assert.AreEqual(launches.Length, impacts.Length);
            Assert.AreEqual(launches.Length, spawned.Count);
            CollectionAssert.AreEqual(launches.Select(node => node.eventIndex), launchOrder);
            CollectionAssert.AreEqual(Enumerable.Range(0, expectedGroups)
                .SelectMany(_ => new[] { "Attack_00", "Attack_03", "Attack_07" }), attackPhases);
            Assert.AreEqual("idle", hunter.CurrentAction);
            if (requireOverlap) Assert.IsTrue(nextDrawOverlapped, "The next draw must start with an earlier slot's arrow still flying.");
            for (int i = 1; i < drawTimes.Count; i++)
                Assert.That(drawTimes[i] - drawTimes[i - 1], Is.InRange(.94f, 1.15f), "Only the authored attack duration separates draws.");
            Assert.IsTrue(simultaneousFlight);
            CollectionAssert.AreEquivalent(spawned, trails);
            CollectionAssert.AreEquivalent(spawned, echoes);
            CollectionAssert.AreEquivalent(spawned, stopped);
            var visualLaunches = demo.PresentationTrace.Where(node =>
                node.skill == "连射" && node.node == VisualNode.Launch && node.eventIndex >= start).ToArray();
            CollectionAssert.AreEqual(launches.Select(node => node.eventIndex), visualLaunches.Select(node => node.eventIndex));
            Assert.IsTrue(visualLaunches.All(node => Vector3.Distance(node.from, visualLaunches[0].from) < .001f));
            var slots = launches.GroupBy(node => node.chainSlot).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(1, expectedGroups), slots.Select(group => group.Key));
            if (expectedGroups > 1)
            {
                foreach (var slot in slots)
                    Assert.AreEqual(slot.Key + 1 + plan.pursuits.Where(group => group.slot == slot.Key).Sum(group => group.count),
                        slot.Count(), $"Actual shots in slot {slot.Key}.");
                for (int i = 1; i < launches.Length; i++)
                {
                    if (launches[i].chainSlot == launches[i - 1].chainSlot) continue;
                    Assert.AreNotEqual(visualLaunches[i - 1].batch, visualLaunches[i].batch);
                }
            }
            Assert.IsNull(Object.FindFirstObjectByType<RapidArrowWake>());
            Debug.Log($"Rapid volley ({cards.Length} cards): slots {string.Join(" → ", slots.Select(slot => slot.Count()))}, {spawned.Count} projectiles.");
        }

        [UnityTest]
        public IEnumerator LightSpiritPlaysRealPoisonShieldDefenseAndLethalResults()
        {
            yield return DemoFlowTests.WaitForBook();
            var hunter = Hunter().neutralIdle;
            var player = demo.Battle.Player;
            var enemy = demo.Battle.Units[1];
            Assert.AreEqual("idle", hunter.CurrentAction);
            foreach (var strip in hunter.actions.strips)
            foreach (var frame in strip.frames)
            {
                Assert.AreEqual(148, frame.sprite.pixelsPerUnit);
                Assert.That(Vector2.Distance(new Vector2(310, 61), frame.sprite.pivot), Is.LessThan(.01f));
            }

            ForceTurn(player);
            yield return null;
            Select("7. 毒箭矢");
            yield return null;
            Confirm();
            var castActions = new System.Collections.Generic.HashSet<string>();
            yield return Watch(() => castActions.Add(hunter.CurrentAction));
            Assert.Contains("attack", castActions.ToArray());
            Assert.IsFalse(castActions.Contains("buff"));
            Assert.NotNull(enemy.State(EffectKind.Poison));

            ForceTurn(player);
            yield return null;
            Select("4. 疾风护盾");
            yield return null;
            Confirm();
            yield return SeeAction(hunter, "buff");
            int shield = player.shield;
            Assert.Greater(shield, 0);

            // The ward grants shield points. Add an independent, real block charge for this incoming hit.
            player.states.Add(new BattleState { kind = EffectKind.Block, key = "test block", value = 1 });
            ForceTurn(enemy);
            yield return null;
            yield return SeeAction(hunter, "guard");
            Assert.IsTrue(LastIncoming(player).blocked);
            Assert.AreEqual(shield, player.shield);

            ForceTurn(enemy);
            yield return null;
            yield return Watch(() =>
            {
                Assert.AreNotEqual("guard", hunter.CurrentAction);
                Assert.AreNotEqual("hit", hunter.CurrentAction);
            });
            Assert.Greater(LastIncoming(player).shieldSpent, 0);
            Assert.AreEqual(0, LastIncoming(player).hpLost);

            ForceTurn(player);
            yield return null;
            Select("5. 灵巧闪避");
            yield return null;
            Confirm();
            yield return SeeAction(hunter, "buff");
            var evade = player.State(EffectKind.Evade);
            Assert.NotNull(evade);
            // Position the seeded stream at a successful roll for the card's actual evade rate.
            var probe = new BattleRandom(demo.Battle.Rng.Seed);
            for (long i = 0; i < demo.Battle.Rng.Draws; i++) probe.Next();
            while (probe.Next() >= evade.value) demo.Battle.Rng.Next();
            ForceTurn(enemy);
            yield return null;
            yield return SeeAction(hunter, "dodge");
            Assert.IsTrue(LastIncoming(player).dodged);

            player.states.Remove(evade);
            player.shield = 1;
            ForceTurn(enemy);
            yield return null;
            yield return SeeAction(hunter, "hit", "guard");
            Assert.Greater(LastIncoming(player).hpLost, 0);
            Assert.Greater(LastIncoming(player).shieldSpent, 0);

            player.hp = 1;
            ForceTurn(enemy);
            yield return null;
            yield return SeeAction(hunter, "defeat", "hit");
            Assert.IsTrue(demo.Battle.Finished);
            var final = hunter.actions.Find("defeat").frames.Last().sprite;
            Assert.AreSame(final, hunter.artwork.sprite);
            hunter.Show();
            yield return hunter.PlayAction("hit");
            yield return hunter.PlayAction("dodge");
            Assert.IsTrue(hunter.gameObject.activeInHierarchy);
            Assert.AreSame(final, hunter.artwork.sprite);
            Capture("LightSpirit-Defeat");
        }

        static UnitPresentation Hunter() => Object.FindObjectsByType<UnitPresentation>(FindObjectsSortMode.None)
            .Single(rig => rig.HasLightSpiritActions);

        DamageRecord LastIncoming(Combatant player) => demo.Battle.Damage.Last(hit => hit.target == player.id && hit.direct);

        [UnityTest]
        public IEnumerator DisablingLightSpiritActionsPreservesSeededDamageAndStatus()
        {
            yield return DemoFlowTests.WaitForBook();
            string[] results = new string[2];
            for (int i = 0; i < results.Length; i++)
            {
                if (i == 1)
                {
                    demo.Retry(false);
                    yield return null;
                    Hunter().neutralIdle.actions = null;
                }
                ForceTurn(demo.Battle.Player);
                yield return null;
                Select("7. 毒箭矢");
                yield return null;
                Confirm();
                yield return Watch(null);
                var enemy = demo.Battle.Units[1];
                Assert.NotNull(enemy.State(EffectKind.Poison));
                var damage = demo.Battle.Damage.Select(hit => $"{hit.target}/{hit.hpLost}/{hit.shieldSpent}/{hit.critical}");
                results[i] = $"{enemy.hp}/{enemy.State(EffectKind.Poison).value}/{demo.Battle.Rng.Draws}: " + string.Join(",", damage);
            }
            Assert.AreEqual(results[0], results[1]);
        }

        IEnumerator SeeAction(NeutralLightSpiritIdle hunter, string expected, string forbidden = null)
        {
            bool seen = false;
            var pivot = hunter.artwork.transform.position;
            float deadline = Time.realtimeSinceStartup + 27;
            while (!demo.PresentationBusy && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Watch(() =>
            {
                Assert.AreEqual(pivot, hunter.artwork.transform.position);
                if (forbidden != null) Assert.AreNotEqual(forbidden, hunter.CurrentAction);
                if (!seen && hunter.CurrentAction == expected)
                {
                    seen = true;
                    Capture("LightSpirit-" + expected);
                }
            });
            Assert.IsTrue(seen, expected);
        }

        [UnityTest]
        public IEnumerator SlimeLiveActionsAndRainbowPhasesResolveThenVictoryDefeatAndRetryRestoreStage()
        {
            yield return DemoFlowTests.WaitForBook();
            var book = Object.FindFirstObjectByType<PopupBookStage>();
            Capture("Slime-Prefabs");
            yield return null;
            yield return VerifySlime(1, "普通史莱姆", "NormalSlimeActions", "normal");
            yield return VerifySlime(2, "彩虹史莱姆", "RainbowSlimeActions", "boss");
            Assert.IsTrue(demo.Battle.Won);
            yield return new WaitForSecondsRealtime(.18f);
            Assert.IsTrue(demo.authoredBattle.GetComponentsInChildren<Text>().Any(label => label.text == "胜利 · 全部敌人倒下"));
            demo.Retry(false);
            yield return null;
            Assert.AreEqual(3, demo.Battle.Units.Count);
            Assert.IsFalse(demo.Battle.Finished);
            Assert.AreEqual(440, demo.Battle.Units[2].hp);
            Assert.AreNotSame(book, Object.FindFirstObjectByType<PopupBookStage>());
            var prism = demo.Battle.Units[2];
            var phases = demo.catalog.monsters.Find(monster => monster.id == prism.monsterId).phases;
            foreach (string skill in new[] { "虹光凝聚", "虹光喷射" })
            {
                prism.phase = phases.FindIndex(phase => phase.skill == skill);
                Assert.GreaterOrEqual(prism.phase, 0, skill);
                int beginning = demo.PresentationTrace.Count;
                ForceTurn(prism);
                yield return null;
                yield return Watch(null);
                Assert.IsTrue(demo.PresentationTrace.Skip(beginning).Any(node => node.actor == prism.id && node.skill == skill), skill);
            }
            demo.Battle.Player.hp = 1;
            ForceTurn(demo.Battle.Units[1]);
            yield return null;
            yield return Watch(null);
            Assert.IsTrue(demo.Battle.Finished);
            Assert.IsFalse(demo.Battle.Won);
            yield return new WaitForSecondsRealtime(.18f);
            Assert.IsTrue(demo.authoredBattle.GetComponentsInChildren<Text>().Any(label => label.text == "失败 · 器灵倒下"));
            demo.Retry(false);
            yield return null;
            Assert.AreEqual(100, demo.Battle.Player.hp);
            Assert.IsFalse(demo.Battle.Finished);
        }

        IEnumerator VerifySlime(int index, string monster, string spriteBook, string clip)
        {
            var unit = demo.Battle.Units[index];
            Assert.AreEqual(monster, unit.monsterId);
            var rig = Object.FindObjectsByType<UnitPresentation>(FindObjectsSortMode.None)
                .Single(candidate => candidate.name.StartsWith(monster));
            Assert.IsTrue(rig.HasSlimeActions);
            var art = rig.painted;
            Assert.AreEqual(spriteBook, art.book.name);
            Assert.AreSame(demo.viewConfig.ActiveStorybook.UnitPrefab(monster).GetComponent<UnitPresentation>().painted.book, art.book);
            Assert.AreEqual("idle", art.CurrentStrip);
            foreach (var strip in art.book.strips)
            foreach (var frame in strip.frames)
            {
                Assert.That(Vector2.Distance(new Vector2(340, 85), frame.sprite.pivot), Is.LessThan(.01f));
                Assert.AreEqual(148, frame.sprite.pixelsPerUnit);
            }
            var ground = rig.groundAnchor.position;
            var scale = rig.visualRoot.localScale;
            var idle = art.artwork.sprite;
            bool idleAdvanced = false;
            var recorder = new SlimeRecording(clip);
            void Inspect()
            {
                Assert.AreEqual(ground, rig.groundAnchor.position);
                Assert.AreEqual(scale, rig.visualRoot.localScale);
                recorder.Frame();
            }
            float idleStart = Time.unscaledTime;
            while (Time.unscaledTime - idleStart < .55f || !idleAdvanced)
            {
                idleAdvanced |= idle != art.artwork.sprite;
                Assert.Less(Time.unscaledTime - idleStart, 3, monster);
                Inspect();
                yield return null;
            }
            Assert.IsTrue(idleAdvanced, monster);

            int eventStart = demo.PresentationTrace.Count;
            bool tookOff = false, landed = false, impactAligned = false;
            ForceTurn(unit);
            yield return null;
            yield return Watch(() =>
            {
                tookOff |= art.CurrentStrip == "attack" && art.artwork.sprite.name == "attack_02";
                if (!landed && GameObject.Find(rig.motion.landingEffect.name + "(Clone)") != null)
                {
                    Assert.AreEqual("attack_04", art.artwork.sprite.name);
                    landed = true;
                }
                if (!impactAligned && demo.PresentationTrace.Skip(eventStart).Any(node => node.node == VisualNode.Impact && node.actor == unit.id))
                {
                    Assert.AreEqual("attack_04", art.artwork.sprite.name);
                    impactAligned = true;
                }
                Inspect();
            });
            Assert.IsTrue(tookOff && landed && impactAligned, monster);
            var jump = demo.PresentationTrace.Skip(eventStart).Where(node => node.actor == unit.id && node.skill == "弹跳撞击").ToArray();
            Assert.AreEqual(1, jump.Count(node => node.node == VisualNode.Launch));
            Assert.AreEqual(1, jump.Count(node => node.node == VisualNode.Impact && node.damageIndex >= 0));
            Assert.AreEqual("idle", art.CurrentStrip);

            ForceTurn(demo.Battle.Player);
            yield return null;
            Select("1. 连射");
            yield return null;
            Confirm();
            int hitStarts = 0;
            string previous = art.CurrentStrip;
            eventStart = demo.PresentationTrace.Count;
            yield return Watch(() =>
            {
                if (art.CurrentStrip == "hit" && previous != "hit") hitStarts++;
                previous = art.CurrentStrip;
                Inspect();
            });
            Assert.Greater(demo.PresentationTrace.Skip(eventStart).Count(node => node.node == VisualNode.Impact && node.target == unit.id && node.damage > 0), 1);
            Assert.AreEqual(1, hitStarts, monster);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.AreEqual("idle", art.CurrentStrip);

            // Reach the actual lethal-hit and removal paths without a long damage grind.
            unit.hp = 1;
            ForceTurn(demo.Battle.Player);
            yield return null;
            Select("2. 破风箭");
            yield return null;
            Confirm();
            bool defeated = false, heldLastFrame = false;
            yield return Watch(() =>
            {
                Assert.AreNotEqual("hit", art.CurrentStrip);
                if (art.CurrentStrip == "defeat")
                {
                    defeated = true;
                    art.Idle();
                    Assert.AreEqual("defeat", art.CurrentStrip);
                    heldLastFrame |= rig.gameObject.activeInHierarchy && art.artwork.sprite.name == "defeat_04";
                }
                Inspect();
            });
            Assert.IsTrue(defeated && heldLastFrame, monster);
            Assert.IsFalse(rig.gameObject.activeInHierarchy);
            Assert.AreEqual("defeat_04", art.artwork.sprite.name);
            Inspect();
            recorder.Save();
        }

        sealed class SlimeRecording
        {
            readonly string directory;
            readonly System.Collections.Generic.List<double> times = new();

            public SlimeRecording(string name)
            {
                string root = Environment.GetEnvironmentVariable("QILING_SLIME_RECORD");
                if (!string.IsNullOrEmpty(root)) directory = Path.Combine(root, name);
            }

            public void Frame()
            {
                if (directory == null) return;
                double now = Time.realtimeSinceStartupAsDouble;
                if (times.Count > 0 && now - times.Last() < 1.0 / 24) return;
                DemoFlowTests.Capture($"frame-{times.Count:D4}", 960, 540, outputDirectory: directory);
                times.Add(now);
            }

            public void Save()
            {
                if (directory == null) return;
                using var output = File.CreateText(Path.Combine(directory, "frames.ffconcat"));
                output.WriteLine("ffconcat version 1.0");
                for (int i = 0; i < times.Count; i++)
                {
                    output.WriteLine($"file frame-{i:D4}.png");
                    double duration = i + 1 < times.Count ? times[i + 1] - times[i] : .35;
                    output.WriteLine(FormattableString.Invariant($"duration {duration:F5}"));
                }
                output.WriteLine($"file frame-{times.Count - 1:D4}.png");
            }
        }

        void ForceTurn(Combatant actor)
        {
            demo.Battle.Waiting.Clear();
            demo.Battle.ActiveId = null;
            foreach (var unit in demo.Battle.Units) unit.progress = 0;
            actor.progress = 100;
            demo.Battle.Advance(0);
            Assert.AreSame(actor, demo.Battle.Active);
        }

        static void Select(params string[] cards)
        {
            DemoFlowTests.Find("清空").onClick.Invoke();
            foreach (var card in cards) DemoFlowTests.Find(card).onClick.Invoke();
        }

        static void Confirm()
        {
            var confirm = DemoFlowTests.Find("确认出招");
            Assert.IsTrue(confirm.interactable);
            confirm.onClick.Invoke();
        }

        IEnumerator Watch(Action inspect)
        {
            float deadline = Time.realtimeSinceStartup + 27;
            while (demo.PresentationBusy && Time.realtimeSinceStartup < deadline)
            {
                inspect?.Invoke();
                yield return null;
            }
            Assert.IsFalse(demo.PresentationBusy, "Presentation did not settle");
        }

        static void Capture(string name)
        {
            string output = Environment.GetEnvironmentVariable("QILING_DAYLIGHT_CAPTURE");
            if (string.IsNullOrEmpty(output)) return;
            DemoFlowTests.Capture(name, outputDirectory: output);
            Assert.IsTrue(File.Exists(Path.Combine(output, name + ".png")), "Graphics-enabled PlayMode screenshot was requested");
        }
    }
}
