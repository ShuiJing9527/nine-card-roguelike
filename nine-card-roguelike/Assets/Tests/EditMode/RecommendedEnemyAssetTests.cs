using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace Qiling.Tests
{
    public class RecommendedEnemyAssetTests
    {
        [Serializable]class Variant{public string id;public EncounterCandidate[] stages;}
        [Serializable]class Plan{public Variant[] variants;}
        [Serializable]class Build{public DebugLoadout profile;public string catalogJson;}
        [Serializable]class Frozen{public string id;public DebugLoadout profile;}
        [Serializable]class FrozenFile{public Frozen[] items;}
        static string Root{get{var p=new DirectoryInfo(Application.dataPath);while(p!=null&&!File.Exists(Path.Combine(p.FullName,"Tools","RulesSnapshot.json")))p=p.Parent;return p.FullName;}}
        static EncounterCandidate[] Recommended()=>JsonUtility.FromJson<Plan>(File.ReadAllText(Path.Combine(Root,"Validation","EnemyCalibration","recommended-plan.json"))).variants.Single(v=>v.id=="recommended").stages;
        [Test]public void LowBudgetAssetIsExplicitAndKeepsTheSameInitialEnemyAndGrowth()
        {
            var low=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig_LowBudget.asset");var regular=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");Assert.NotNull(low);StringAssert.Contains("低预算",low.assumptions);StringAssert.Contains("15词条",regular.assumptions);
            var expected=JsonUtility.FromJson<Plan>(File.ReadAllText(Path.Combine(Root,"Validation","EnemyCalibration","recommended-plan.json"))).variants.Single(v=>v.id=="low_budget");
            foreach(var cfg in expected.stages)foreach(var field in typeof(EncounterCandidate).GetFields().Where(f=>f.FieldType==typeof(int)||f.FieldType==typeof(double)))Assert.AreEqual(field.GetValue(cfg),field.GetValue(low.candidates.Single(c=>c.level==cfg.level)));
            Assert.AreEqual(JsonUtility.ToJson(regular.candidates.Single(c=>c.level==0)),JsonUtility.ToJson(low.candidates.Single(c=>c.level==0)));Assert.AreEqual(65,low.testBuilds.Length);
            foreach(var g in regular.growth)Assert.AreEqual(JsonUtility.ToJson(g),JsonUtility.ToJson(low.growth.Single(x=>x.weapon==g.weapon)));
        }
        [Test]public void SavedRecommendedCandidatesAndDefaultsMatchTheValidatedPlan()
        {
            var asset=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");var defaults=TrainingConfig.Defaults(AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset"));
            try{foreach(var expected in Recommended())
                foreach(var field in typeof(EncounterCandidate).GetFields().Where(f=>f.FieldType==typeof(int)||f.FieldType==typeof(double)))
                {Assert.AreEqual(field.GetValue(expected),field.GetValue(asset.candidates.Single(c=>c.level==expected.level)),expected.level+" asset "+field.Name);Assert.AreEqual(field.GetValue(expected),field.GetValue(defaults.candidates.Single(c=>c.level==expected.level)),expected.level+" defaults "+field.Name);}}
            finally{UnityEngine.Object.DestroyImmediate(defaults);}
        }
        [Test]public void InitialEncounterAndPursuitRemainOriginal()
        {
            var data=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");var cfg=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");var zero=cfg.Candidate(data,0);
            try
            {
                Assert.AreEqual(60,data.monsters.Single(m=>m.id=="普通史莱姆").panel.hp);Assert.AreEqual(440,data.monsters.Single(m=>m.id=="彩虹史莱姆").panel.hp);Assert.AreEqual(.5,data.Trait("追击").rate);
                foreach(var monster in data.monsters)
                {var actual=zero.monsters.Single(m=>m.id==monster.id);Assert.AreEqual(JsonUtility.ToJson(monster.panel),JsonUtility.ToJson(actual.panel));for(int i=0;i<monster.phases.Count;i++){Assert.AreEqual(monster.phases[i].defense,actual.phases[i].defense);Assert.AreEqual(monster.phases[i].specialDefense,actual.phases[i].specialDefense);Assert.AreEqual(data.Skill(monster.phases[i].skill).coefficient.At(0),zero.Skill(actual.phases[i].skill).coefficient.At(0));}}
            }
            finally{UnityEngine.Object.DestroyImmediate(zero);}
        }
        [Test]public void AllSixtyFivePlayableSnapshotsKeepTheirFrozenBuildsAndUseCurrentEnemies()
        {
            var source=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");var cfg=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");Assert.AreEqual(65,cfg.testBuilds.Length);
            var frozen=JsonUtility.FromJson<FrozenFile>(File.ReadAllText(Path.Combine(Root,"Validation","EnemyCalibration","before-build-profiles.json")));
            foreach(var text in cfg.testBuilds)
            {
                var current=JsonUtility.FromJson<Build>(text.text);var old=frozen.items.Single(x=>x.id==text.name);
                Assert.AreEqual(JsonUtility.ToJson(old.profile),JsonUtility.ToJson(current.profile),text.name+" changed the player's build");Assert.IsNull(current.profile.Validate(source));
                var expected=cfg.Candidate(source,current.profile.enhancements.Count);var saved=ScriptableObject.CreateInstance<BattleCatalog>();JsonUtility.FromJsonOverwrite(current.catalogJson,saved);
                try{foreach(var m in expected.monsters){var actual=saved.monsters.Single(x=>x.id==m.id);Assert.AreEqual(JsonUtility.ToJson(m.panel),JsonUtility.ToJson(actual.panel),text.name);for(int i=0;i<m.phases.Count;i++){Assert.AreEqual(m.phases[i].defense,actual.phases[i].defense);Assert.AreEqual(m.phases[i].specialDefense,actual.phases[i].specialDefense);Assert.AreEqual(expected.Skill(m.phases[i].skill).coefficient.At(0),saved.Skill(actual.phases[i].skill).coefficient.At(0));}}}
                finally{UnityEngine.Object.DestroyImmediate(expected);UnityEngine.Object.DestroyImmediate(saved);}
            }
        }
    }
}
