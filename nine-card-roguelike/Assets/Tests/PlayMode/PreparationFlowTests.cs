using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace Qiling.Tests
{
    public class PreparationFlowTests
    {
        BattleDemo demo;
        [UnitySetUp]public IEnumerator Setup(){DebugFiles.RootOverride=Path.GetFullPath("../Validation/PreparationTestFiles/"+Guid.NewGuid().ToString("N"));SceneManager.LoadScene("BattleDemo");yield return null;yield return null;demo=Object.FindFirstObjectByType<BattleDemo>();}
        [UnityTearDown]public IEnumerator Cleanup(){DebugFiles.RootOverride=null;yield return null;}
        static void Pick(Dropdown d,string skill){int i=d.options.FindIndex(o=>o.text.StartsWith(skill+"〔",StringComparison.Ordinal));Assert.GreaterOrEqual(i,0,skill+" must be in normal UI");d.value=i;}
        [UnityTest]public IEnumerator AllWeaponPoolsCanSwapApplyAndPersistNineActualEntities()
        {
            string[] samples={"火焰箭矢","磐石斩","奥术连弹","奔袭突刺","震荡盾击"};
            for(int wi=0;wi<5;wi++)
            {
                demo.SelectPreparationWeapon(wi);demo.OpenPreparation();yield return null;var p=Object.FindFirstObjectByType<PreparationPanel>();Assert.NotNull(p);Assert.AreEqual(9,p.card.options.Count);
                var ids=demo.PreparationProfile.cards.Select(c=>c.cardId).ToArray();p.card.value=0;Pick(p.skill,samples[wi]);yield return null;
                p.apply.onClick.Invoke();yield return null;CollectionAssert.AreEqual(ids,demo.PreparationProfile.cards.Select(c=>c.cardId));Assert.AreEqual(samples[wi],demo.PreparationProfile.Skill(demo.catalog,ids[0]));
            }
            demo.SelectPreparationWeapon(0);demo.OpenPreparation();yield return null;var view=Object.FindFirstObjectByType<PreparationPanel>();Assert.IsTrue(view.deckText.text.Contains("火焰箭矢"));view.cancel.onClick.Invoke();yield return null;
        }
        [UnityTest]public IEnumerator GrowthBudgetSaveLoadAndCombatLockUseTheNormalScene()
        {
            DemoFlowTests.Find("整备 / 换卡 / 成长").onClick.Invoke();yield return null;var p=Object.FindFirstObjectByType<PreparationPanel>();
            p.card.value=0;Pick(p.skill,"火焰箭矢");p.stage.value=2;p.budget.value=3;p.candidates.isOn=true;p.buildName.text="验证成长构筑";p.save.onClick.Invoke();yield return null;
            string path=Path.Combine(DebugFiles.Root,"Builds","验证成长构筑.json");Assert.IsTrue(File.Exists(path));var file=JsonUtility.FromJson<PreparationBuildFile>(File.ReadAllText(path));Assert.AreEqual(10,file.profile.enhancements.Count);Assert.IsTrue(file.profile.cards.All(c=>c.traits.Count==3));Assert.IsEmpty(file.profile.relics);Assert.IsNotEmpty(file.catalogJson);
            p.reset.onClick.Invoke();yield return null;Assert.IsTrue(p.card.options[0].text.Contains("连射"));p.load.onClick.Invoke();yield return null;Assert.IsTrue(p.card.options[0].text.Contains("火焰箭矢"));Assert.AreEqual(2,p.stage.value);
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1024,768)})DemoFlowTests.Capture("preparation_"+size.x+"x"+size.y,size.x,size.y,canvas=>
            {var root=canvas.GetComponent<RectTransform>();foreach(var control in p.GetComponentsInChildren<Selectable>().Where(s=>s.gameObject.activeInHierarchy)){var corners=new Vector3[4];control.GetComponent<RectTransform>().GetWorldCorners(corners);foreach(var corner in corners){var local=root.InverseTransformPoint(corner);Assert.IsTrue(root.rect.Contains(new Vector2(local.x,local.y)),control.name+" out of canvas");}}});
            p.apply.onClick.Invoke();yield return null;DemoFlowTests.Find("开始战斗").onClick.Invoke();yield return DemoFlowTests.WaitForBook();demo.clockScale=0;
            Assert.IsFalse(demo.CanPrepare);Assert.AreEqual(10,demo.Battle.Loadout.enhancements.Count);Assert.AreEqual("火焰箭矢",demo.Battle.Card(demo.Battle.Loadout.cards[0].cardId).skill);Assert.AreEqual(demo.trainingConfig.candidates.Single(c=>c.level==10).bossHp,demo.Battle.Units[2].panel.hp);
            var panel=demo.catalog.weapons[0].panel.Copy();foreach(var s in file.profile.enhancements)s.Apply(panel);Assert.AreEqual(panel.attack,demo.Battle.Player.panel.attack);Assert.AreEqual(panel.hp,demo.Battle.Player.panel.hp);
            Assert.IsFalse(demo.StorePreparation(file.profile));demo.OpenPreparation();Assert.IsNull(Object.FindFirstObjectByType<PreparationPanel>());demo.SendMessage("OpenTraitEditor");Assert.IsFalse(GameObject.Find("Trait Test Overlay"));StringAssert.Contains("锁定",demo.Battle.ApplyLoadout(file.profile));
            string export=demo.ExportTestBundle();var bundle=JsonUtility.FromJson<DebugTestBundle>(File.ReadAllText(export));StringAssert.Contains(demo.trainingConfig.candidates.Single(c=>c.level==10).bossHp.ToString(),bundle.catalogJson);Assert.AreEqual(10,bundle.applied.enhancements.Count);
            demo.Retry(false);yield return null;Assert.AreEqual(demo.trainingConfig.candidates.Single(c=>c.level==10).bossHp,demo.Battle.Units[2].hp);Assert.AreEqual(10,demo.Battle.Loadout.enhancements.Count);Assert.AreEqual(0,demo.Battle.Player.shield);Assert.IsEmpty(demo.Battle.Player.states);
        }
        [UnityTest]public IEnumerator BundledVerifiedBuildsLoadFromNormalDropdownAndRemainLegal()
        {
            Assert.AreEqual(65,demo.trainingConfig.testBuilds.Length);
            for(int weapon=0;weapon<5;weapon++)
            {
                demo.SelectPreparationWeapon(weapon);demo.OpenPreparation();yield return null;var p=Object.FindFirstObjectByType<PreparationPanel>();string id=$"w{weapon}_g15_b2_ext";
                int option=p.builds.options.FindIndex(o=>o.text=="阶段测试 "+id);Assert.GreaterOrEqual(option,0);p.builds.value=option;p.load.onClick.Invoke();yield return null;p.apply.onClick.Invoke();yield return null;
                var profile=demo.PreparationProfile;Assert.AreEqual(15,profile.enhancements.Count);Assert.AreEqual(9,profile.cards.Count);Assert.IsNull(profile.Validate(demo.catalog));Assert.IsTrue(demo.CandidateEncounter);
            }
        }
        [UnityTest]public IEnumerator ReplacedMainSkillUsesItsConfiguredIconInsteadOfOldEntityArt()
        {
            var entity=demo.catalog.cards.Single(c=>c.id==demo.catalog.weapons[0].cards[0]);var skill=demo.catalog.Skill("火焰箭矢");var oldArt=entity.art;var oldIcon=skill.icon;
            var tex=new Texture2D(2,2);var entityArt=Sprite.Create(tex,new Rect(0,0,2,2),Vector2.zero);var skillArt=Sprite.Create(tex,new Rect(0,0,1,1),Vector2.zero);
            try
            {
                entity.art=entityArt;skill.icon=skillArt;var profile=demo.PreparationProfile;Assert.IsNull(profile.SetSkill(demo.catalog,entity.id,skill.id));Assert.IsTrue(demo.StorePreparation(profile));
                DemoFlowTests.Find("开始战斗").onClick.Invoke();yield return DemoFlowTests.WaitForBook();demo.clockScale=0;
                var icon=demo.authoredBattle.transform.Find("Hand Faces/Card Face 0/Replaceable Skill Icon").GetComponent<Image>();Assert.AreSame(skillArt,icon.sprite);
                demo.Retry(false);yield return null;Assert.AreSame(skillArt,icon.sprite);
            }
            finally{entity.art=oldArt;skill.icon=oldIcon;Object.Destroy(entityArt);Object.Destroy(skillArt);Object.Destroy(tex);}
        }
        [UnityTest]public IEnumerator LowBudgetAssetDrivesTheRealPreparationAndRetryWithoutChangingOriginalEnemies()
        {
#if UNITY_EDITOR
            var low=UnityEditor.AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig_LowBudget.asset");Assert.NotNull(low);demo.trainingConfig=low;
            DemoFlowTests.Find("整备 / 换卡 / 成长").onClick.Invoke();yield return null;var view=Object.FindFirstObjectByType<PreparationPanel>();view.stage.value=3;view.budget.value=0;view.encounter.value=1;view.candidates.isOn=true;yield return null;
            StringAssert.Contains("低预算",view.growthText.text);StringAssert.Contains("HP700",view.growthText.text);view.apply.onClick.Invoke();yield return null;DemoFlowTests.Find("开始战斗").onClick.Invoke();yield return DemoFlowTests.WaitForBook();demo.clockScale=0;
            Assert.AreEqual(700,demo.Battle.Units[1].hp);Assert.AreEqual(15,demo.Battle.Loadout.enhancements.Count);Assert.IsTrue(demo.Battle.Loadout.cards.All(c=>c.traits.Count==1));Assert.AreEqual(440,demo.catalog.monsters.Single(m=>m.id=="彩虹史莱姆").panel.hp);
            demo.Retry(false);yield return null;Assert.AreEqual(700,demo.Battle.Units[1].hp);Assert.AreEqual(0,demo.Battle.Player.shield);Assert.IsEmpty(demo.Battle.Player.states);
#else
            yield return null;
#endif
        }
    }
}
