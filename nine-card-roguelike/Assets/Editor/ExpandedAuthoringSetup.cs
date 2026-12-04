using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Qiling.Editor
{
    public static partial class ExpandedAuthoringSetup
    {
        public static void ImportCore()=>Import(false);
        public static void ImportAll()=>Import(true);
        static void Import(bool all)
        {
            var asset=AssetDatabase.LoadAssetAtPath<BattleCatalog>(DemoSetup.CatalogPath);var snapshot=ScriptableObject.CreateInstance<BattleCatalog>();
            JsonUtility.FromJsonOverwrite(File.ReadAllText("Assets/Data/InitialRules.json"),snapshot);
            foreach(var skill in snapshot.skills)
            {
                var existing=asset.skills.Find(s=>s.id==skill.id);
                if(existing!=null)
                {
                    // Explicit rule-import command. Shared pre-existing skills keep the confirmed live values.
                    if(skill.extension&&!new[]{"调息","战意","护身之风","疾风步","坚岩加护","盾墙号令"}.Contains(skill.id))
                    {var motion=existing.presentation;var icon=existing.icon;JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(skill),existing);existing.presentation=motion;existing.icon=icon;}
                    existing.weapons=skill.weapons;existing.match=skill.match;existing.extension=skill.extension;continue;
                }
                bool basic=skill.pattern<=Pattern.Sweep && skill.effects.All(e=>e.kind<=EffectKind.Advance || e.kind==EffectKind.NextReduction || e.kind==EffectKind.DirectReduction || e.kind==EffectKind.SpecialReduction || e.kind==EffectKind.SpeedDown || e.kind==EffectKind.SpecialAttackDown || e.kind==EffectKind.ArmorBreak || e.kind==EffectKind.ImmunityCharges);
                if(all||basic)asset.skills.Add(skill);
            }
            foreach(var t in asset.traits)t.rarity=snapshot.Trait(t.id).rarity;
            asset.pending=snapshot.pending;EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();Object.DestroyImmediate(snapshot);
            var training=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");
            if(training==null){training=TrainingConfig.Defaults(asset);AssetDatabase.CreateAsset(training,"Assets/Data/TrainingConfig.asset");}
            AssetDatabase.SaveAssets();Debug.Log("Expansion batch imported: "+asset.skills.Count);
        }
    }
}
