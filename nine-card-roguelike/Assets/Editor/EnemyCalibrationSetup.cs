using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace Qiling.Editor
{
    public static class EnemyCalibrationSetup
    {
        [Serializable]class Variant{public string id;public EncounterCandidate[] stages;}
        [Serializable]class Plan{public Variant[] variants;}
        [Serializable]class Build
        {
            public int version=2,encounter,level,budget;public bool candidate;public string catalogJson,trainingJson,id,assumptions,deck;
            public DebugLoadout profile;public Panel panel;public List<SkillDef> skills;public List<TraitDef> traits;public List<MonsterDef> monsters;public List<EncounterDef> encounters;
        }
        static string Root{get{var p=new DirectoryInfo(Application.dataPath);while(p!=null&&!File.Exists(Path.Combine(p.FullName,"Tools","RulesSnapshot.json")))p=p.Parent;return p?.FullName??throw new DirectoryNotFoundException("无法定位规则工程");}}
        [MenuItem("器灵战斗/应用已验证成长敌人候选（不改初始与武器）")]
        public static void ApplyRecommended()
        {
            string input=Environment.GetEnvironmentVariable("QILING_CALIBRATION_PLAN")??Path.Combine(Root,"Validation","EnemyCalibration","recommended-plan.json");
            var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(input));var recommended=plan.variants.Single(v=>v.id=="recommended");
            var data=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");var config=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");
            string untouched=JsonUtility.ToJson(data),growth=JsonUtility.ToJson(new GrowthOnly{items=config.growth});
            var zero=recommended.stages.Single(s=>s.level==0);if(JsonUtility.ToJson(zero)!=JsonUtility.ToJson(config.candidates.Single(s=>s.level==0)))throw new InvalidDataException("拒绝覆盖初始阶段；推荐0必须与当前候选0逐字段一致。");
            const string regularNote="【常规候选档：15词条预算假设，获取节奏未定；不随词条选择自动切换敌人。】";
            const string lowNote="【低预算候选档：原生或少词条9条假设，获取节奏未定；不随词条选择自动切换敌人。】";
            config.candidates=recommended.stages.ToList();if(!config.assumptions.Contains(regularNote))config.assumptions+="\n"+regularNote;EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();
            var lowVariant=plan.variants.FirstOrDefault(v=>v.id=="low_budget");
            if(lowVariant!=null)
            {
                const string lowPath="Assets/Data/TrainingConfig_LowBudget.asset";var low=AssetDatabase.LoadAssetAtPath<TrainingConfig>(lowPath);
                if(low==null){low=UnityEngine.Object.Instantiate(config);low.name="TrainingConfig_LowBudget";AssetDatabase.CreateAsset(low,lowPath);}
                else{low.growth=config.growth;low.testBuilds=config.testBuilds;low.assumptions=config.assumptions;low.baselinePreserved=config.baselinePreserved;low.growthVersion=config.growthVersion;}
                low.assumptions=config.assumptions.Replace(regularNote,lowNote);low.candidates=lowVariant.stages.ToList();EditorUtility.SetDirty(low);AssetDatabase.SaveAssets();
            }
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach(string path in Directory.GetFiles("Assets/Data/TestBuilds","*.json"))
                {
                    var build=JsonUtility.FromJson<Build>(File.ReadAllText(path));string profile=JsonUtility.ToJson(build.profile);var candidate=config.Candidate(data,build.profile.enhancements.Count);
                    try
                    {
                        build.catalogJson=JsonUtility.ToJson(candidate);build.trainingJson=JsonUtility.ToJson(config);build.assumptions=config.assumptions;build.monsters=candidate.monsters;build.encounters=candidate.encounters;
                        if(build.skills!=null)build.skills=build.profile.cards.Select(c=>data.Skill(build.profile.Skill(data,c.cardId))).ToList();
                        File.WriteAllText(path,JsonUtility.ToJson(build,true));if(profile!=JsonUtility.ToJson(build.profile))throw new InvalidDataException("构筑被改动");
                    }
                    finally{UnityEngine.Object.DestroyImmediate(candidate);}
                }
            }
            finally{AssetDatabase.StopAssetEditing();}
            if(untouched!=JsonUtility.ToJson(data)||growth!=JsonUtility.ToJson(new GrowthOnly{items=config.growth}))throw new InvalidDataException("敌人以外的数据被改动");
            AssetDatabase.Refresh();AssetDatabase.SaveAssets();Debug.Log("独立成长候选及65套整备快照已同步；武器、技能、初始遭遇、成长点及构筑未改。");
        }
        [Serializable]class GrowthOnly{public List<WeaponGrowth> items;}
    }
}
