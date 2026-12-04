using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace Qiling.Tests
{
    public class PresentationFlowTests
    {
        BattleDemo demo;
        [UnitySetUp] public IEnumerator Setup()
        {
            DebugFiles.RootOverride=Path.GetFullPath("../Validation/DebugTestFiles/"+System.Guid.NewGuid().ToString("N"));
            SceneManager.LoadScene("BattleDemo"); yield return null; yield return null; demo=Object.FindFirstObjectByType<BattleDemo>();
        }
        [UnityTearDown] public IEnumerator Cleanup() { DebugFiles.RootOverride=null; yield return null; }
        [UnityTest] public IEnumerator SceneEditsSurviveBindingAndRetryAndSingleBossHidesUnusedViews()
        {
            var face=demo.authoredBattle.transform.Find("Hand Faces").GetChild(0).GetComponent<RectTransform>();
            var label=face.GetComponentsInChildren<Text>(true).First(t=>t.transform.parent==face); face.anchoredPosition+=new Vector2(19,0); var position=face.anchoredPosition; label.fontSize=29;
            var confirm=demo.authoredBattle.GetComponentsInChildren<Button>(true).First(b=>b.name=="确认出招").GetComponent<RectTransform>(); confirm.anchoredPosition+=new Vector2(-12,0); var confirmPosition=confirm.anchoredPosition;
            DemoFlowTests.Find("单Boss").onClick.Invoke(); DemoFlowTests.Find("开始战斗").onClick.Invoke(); yield return DemoFlowTests.WaitForBook();
            Assert.AreEqual(0,demo.authoredBattle.transform.Find("Hand Hit Regions").GetComponentsInChildren<Text>(true).Length);
            Assert.AreEqual(2,demo.Battle.Units.Count); Assert.AreEqual(position,face.anchoredPosition); Assert.AreEqual(29,label.fontSize); Assert.AreEqual(confirmPosition,confirm.anchoredPosition);
            Assert.IsFalse(demo.authoredBattle.transform.Find("Unit Info 2").gameObject.activeSelf);
            demo.Retry(false); yield return null; Assert.AreEqual(position,face.anchoredPosition); Assert.AreEqual(29,label.fontSize);
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest] public IEnumerator ConfiguredProjectileAndImpactPrefabActuallyPlayAndFinish()
        {
            DemoFlowTests.Find("开始战斗").onClick.Invoke(); yield return DemoFlowTests.WaitForBook(); demo.clockScale=0;
            var rigs = Object.FindObjectsByType<UnitPresentation>(FindObjectsSortMode.None);
            var hunter = rigs.Single(rig => rig.masterRig != null || rig.paperBow != null || rig.drawSprite != null || rig.painted?.book.Find("draw") != null);
            var motion = hunter.motion;
            var spriteProperties = new MaterialPropertyBlock();
            int mainTexture = Shader.PropertyToID("_MainTex");
            foreach (var rig in rigs)
            {
                var renderer = rig.spriteRenderer;
                Assert.IsNotNull(renderer);
                if (rig.masterRig != null)
                {
                    Assert.AreSame(rig.masterRig.body.GetComponentInChildren<SpriteRenderer>(), renderer);
                    continue;
                }
                if (rig.painted != null)
                {
                    Assert.AreSame(renderer, rig.painted.artwork);
                    Assert.IsTrue(rig.painted.book.Find(rig.painted.rainbow ? "0-idle" : "idle")
                        .frames.Any(frame => frame.sprite == renderer.sprite));
                    continue;
                }
                Assert.AreEqual(rig.sprite.texture, renderer.sharedMaterial.GetTexture(mainTexture));
                renderer.GetPropertyBlock(spriteProperties);
                Assert.AreEqual(rig.sprite.texture, spriteProperties.GetTexture(mainTexture));
            }
            var art = demo.viewConfig.ActiveStorybook;
            var backdrop = art.enabled
                ? art.backdrop ?? demo.viewConfig.firstEncounterBackdrop
                : demo.viewConfig.firstEncounterBackdrop;
            Assert.IsNotNull(GameObject.Find(backdrop.name + "(Clone)"));
            Assert.IsNull(GameObject.Find("Slot 0"));
            demo.Battle.Waiting.Clear(); demo.Battle.ActiveId=null; foreach(var u in demo.Battle.Units) u.progress=0; demo.Battle.Player.progress=100; demo.Battle.Advance(0);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.IsNotNull(GameObject.Find("Slot 0"));
            DemoFlowTests.Find("1. 连射").onClick.Invoke(); DemoFlowTests.Find("确认出招").onClick.Invoke();
            long draws=demo.Battle.Rng.Draws; int damage=demo.Battle.TotalCalculatedDamage; bool draw=false,projectile=false,impact=false;
            yield return null;
            Assert.IsNull(GameObject.Find("Slot 0"));
            for(int i=0;i<600 && (demo.PresentationBusy || demo.PresentationTrace.Count<demo.Battle.VisualEvents.Count);i++)
            {
                if (hunter.masterRig != null || hunter.painted != null)
                {
                    draw |= hunter.BowFullyDrawn;
                }
                else if (hunter.paperBow != null)
                {
                    draw |= hunter.paperBow.IsDrawn;
                }
                else if (hunter.drawSprite != null && hunter.spriteRenderer.sprite == hunter.drawSprite)
                {
                    hunter.spriteRenderer.GetPropertyBlock(spriteProperties);
                    Assert.AreEqual(hunter.drawSprite.texture, spriteProperties.GetTexture(mainTexture));
                    draw = true;
                }
                projectile |= GameObject.Find(motion.projectile.name + "(Clone)") != null;
                impact |= GameObject.Find(motion.impactEffect.name + "(Clone)") != null;
                yield return null;
            }
            Assert.IsTrue(draw, "The archer should show its full-draw pose before launch");
            if (hunter.masterRig != null)
                Assert.IsFalse(hunter.masterRig.AttackPose);
            else if (hunter.painted != null)
                Assert.AreEqual("idle", hunter.painted.CurrentStrip);
            else
            {
                hunter.spriteRenderer.GetPropertyBlock(spriteProperties);
                Assert.AreEqual(hunter.sprite.texture, spriteProperties.GetTexture(mainTexture));
            }
            Assert.IsTrue(projectile,"Configured projectile must be instantiated"); Assert.IsTrue(impact,"Configured impact effect must be instantiated"); Assert.IsFalse(demo.PresentationBusy);
            if (art?.paperCards == true)
            {
                var impacts = demo.PresentationTrace.Where(node => node.node == VisualNode.Impact && node.damageIndex >= 0).ToArray();
                Assert.Greater(impacts.Length, 1);
                Assert.AreEqual(impacts.Length, impacts.Select(node => node.frame).Distinct().Count());
                foreach (var node in impacts) Assert.AreEqual(demo.Battle.Damage[node.damageIndex].hpLost, node.damage);
            }
            Assert.AreEqual(draws,demo.Battle.Rng.Draws); Assert.AreEqual(damage,demo.Battle.TotalCalculatedDamage);
            Assert.AreEqual(demo.Battle.VisualEvents.Count,demo.PresentationTrace.Count); LogAssert.NoUnexpectedReceived();
        }
        [UnityTest] public IEnumerator MissingAnimationsEffectsAndNullCurvesCannotBlockSegmentPlayback()
        {
            var config=Object.Instantiate(demo.viewConfig); var empty=ScriptableObject.CreateInstance<SkillPresentation>();
            empty.windup=empty.travel=empty.hitDuration=empty.recovery=empty.deathDuration=0; empty.segmentInterval=0; empty.projectileSpeed=0; empty.shakeAmplitude=0; empty.moveCurve=empty.projectileCurve=empty.shakeCurve=null;
            config.defaultSkill=empty; demo.viewConfig=config;
            var data=Object.Instantiate(demo.catalog); data.skills=demo.catalog.skills.Select(s=>JsonUtility.FromJson<SkillDef>(JsonUtility.ToJson(s))).ToList(); foreach(var skill in data.skills) skill.presentation=empty; demo.catalog=data;
            var profile=demo.PreparationProfile;profile.Preset(data,data.weapons[0].cards.Take(5).ToArray(),new[]{"追击","锋锐","穿甲"});Assert.IsTrue(demo.StorePreparation(profile));
            DemoFlowTests.Find("开始战斗").onClick.Invoke(); yield return DemoFlowTests.WaitForBook(); demo.clockScale=0;
            demo.Battle.Waiting.Clear(); demo.Battle.ActiveId=null; foreach(var u in demo.Battle.Units) u.progress=0; demo.Battle.Player.progress=100; demo.Battle.Advance(0);
            foreach(var caption in new[]{"1. 连射","2. 破风箭","3. 多重扫射","4. 疾风护盾","5. 灵巧闪避"}) DemoFlowTests.Find(caption).onClick.Invoke();
            demo.Battle.Units[1].hp=1; demo.Battle.Units[2].hp=100000; demo.Battle.Units[2].panel.hp=100000;
            DemoFlowTests.Find("确认出招").onClick.Invoke(); long draws=demo.Battle.Rng.Draws; int damage=demo.Battle.TotalCalculatedDamage;
            yield return null;
            for(int i=0;i<600 && (demo.PresentationBusy || demo.PresentationTrace.Count<demo.Battle.VisualEvents.Count);i++) yield return null;
            Assert.IsFalse(demo.PresentationBusy); Assert.AreEqual(demo.Battle.VisualEvents.Count,demo.PresentationTrace.Count);
            CollectionAssert.AreEqual(demo.Battle.VisualEvents.Select(e=>e.target),demo.PresentationTrace.Select(e=>e.target));
            Assert.IsTrue(demo.PresentationTrace.Any(e=>e.segment!=null && e.segment.StartsWith("追击"))); Assert.AreEqual(draws,demo.Battle.Rng.Draws); Assert.AreEqual(damage,demo.Battle.TotalCalculatedDamage);
            Assert.IsNull(GameObject.Find("普通史莱姆 [Visual Replacement]"));
            Object.Destroy(config); Object.Destroy(data); Object.Destroy(empty); LogAssert.NoUnexpectedReceived();
        }
    }
}
