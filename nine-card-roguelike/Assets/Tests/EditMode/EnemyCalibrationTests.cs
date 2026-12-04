using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Pick=Qiling.Tests.GrowthEncounterTests;
namespace Qiling.Tests
{
    // Test driver only: never changes combat formulas, player panels, skills or the source catalog.
    public class EnemyCalibrationTests
    {
        [Serializable]public class Variant {public string id;public EncounterCandidate[] stages;public int[] budgets,levels;}
        [Serializable]public class Plan {public Variant[] variants;public int[] seeds;public bool probes=true;}
        [Serializable]class Bundle {public int version=2,encounter;public bool candidate=true;public string catalogJson,trainingJson;public DebugLoadout profile;}
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static string Root{get{var p=new DirectoryInfo(Application.dataPath);while(p!=null&&!File.Exists(Path.Combine(p.FullName,"Tools","RulesSnapshot.json")))p=p.Parent;return p?.FullName??throw new DirectoryNotFoundException("无法定位规则工程");}}
        static string Csv(params object[] xs)=>string.Join(",",xs.Select(x=>"\""+Convert.ToString(x,Inv).Replace("\"","\"\"")+"\""));
        static string Hash(string s){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s))).Replace("-","");}
        static string Kind(ActionPlan p)
        {
            if(p.skill.pattern==Pattern.Counter||p.skill.pattern==Pattern.Watch||p.skill.pattern==Pattern.Charge&&!p.releasing)return "准备";
            if(p.nativeCoefficient>0)return "攻击";
            if(p.skill.resourceHeal.At(p.chain)>0||p.skill.effects.Any(f=>f.kind==EffectKind.Heal))return "治疗";
            if(ChainGrowthTests.Buffs.Contains(p.skill.id))return "准备";
            if(p.skill.effects.Any(f=>f.negative))return "状态";
            if(p.skill.effects.Any(f=>f.kind==EffectKind.Cleanse)&&!p.skill.effects.Any(f=>f.kind==EffectKind.Shield||f.kind==EffectKind.Block||f.kind==EffectKind.Evade||f.kind==EffectKind.DirectReduction||f.kind==EffectKind.MeleeReduction))return "解控";
            return "防守";
        }
        static Pick.Choice Defense(BattleEngine e,Dictionary<string,List<string[]>> bank,double incoming,bool ranged,bool melee)
        {
            Pick.Choice best=null;
            foreach(string id in bank.Keys)
            {
                var s=Pick.Skill(e,id);
                if(s.coefficient.At(5)>0||IsProtected(e,s,ranged,melee)||!s.effects.Any(f=>f.kind==EffectKind.Shield||f.kind==EffectKind.Evade||f.kind==EffectKind.Block||f.kind==EffectKind.MeleeReduction||f.kind==EffectKind.DirectReduction||f.kind==EffectKind.SpecialReduction))continue;
                var candidate=Pick.Choose(e,bank,x=>x.id==s.id);if(candidate==null)continue;var p=candidate.plan;double score=0;
                foreach(var f in s.effects)
                {
                    double v=f.value.At(5)*(BattleMath.Amplifiable(f,s)?1+p.amplify:1)*(BattleMath.IsFixed(f)?1+p.fixedUp:1);
                    if(f.kind==EffectKind.Shield)score+=(e.Player.Stat(f.attribute)*v+p.bonus)*(1+e.Player.Sum(EffectKind.ShieldBoost)*.1);
                    else if(f.kind==EffectKind.Block)score+=Math.Min(v,2)*incoming*.5;
                    else if(f.kind==EffectKind.Evade)score+=Math.Max(0,Math.Min(v,e.Data.rules.evadeCap)-e.Player.Sum(EffectKind.Evade))*incoming;
                    else if(f.kind==EffectKind.DirectReduction||f.kind==EffectKind.SpecialReduction||f.kind==EffectKind.MeleeReduction)score+=Math.Min(v,e.Data.rules.sustainedReductionCap)*incoming;
                    // Cleansing an absent debuff is not protection. Do not let its N*100 UI score select 破缚 over shield+block.
                }
                candidate.score=score;if(best==null||score>best.score)best=candidate;
            }
            return best;
        }
        static bool IsProtected(BattleEngine e,SkillDef s,bool ranged,bool melee)
        {
            if(s.effects.Any(f=>f.kind==EffectKind.Block&&f.rangedOnly&&!ranged))return true;
            if(s.effects.Any(f=>f.kind==EffectKind.Evade)&&e.Player.Sum(EffectKind.Evade)>=.45)return true;
            if(s.effects.Any(f=>f.kind==EffectKind.Block)&&e.Player.states.Any(x=>x.kind==EffectKind.Block&&x.value>0&&(!x.rangedOnly||ranged)))return true;
            if(s.effects.Any(f=>f.kind==EffectKind.MeleeReduction)&&!melee)return true;
            return false;
        }
        static Pick.Choice Decide(BattleEngine e,Dictionary<string,List<string[]>> bank,int policy,string probe)
        {
            bool special=probe.StartsWith("special",StringComparison.Ordinal);
            if(policy==0&&!special)return Pick.Decide(e,bank,0);
            double incoming=0;bool ranged=false,melee=false,heavy=false;double next=100/Math.Max(.01,e.Player.Stat(Attribute.Speed));
            foreach(var enemy in e.Units.Where(u=>u.Alive&&!u.player))
            {
                var monster=e.Data.monsters.Single(m=>m.id==enemy.monsterId);var skill=e.Data.Skill(monster.phases[enemy.phase].skill);
                if(skill.coefficient.At(0)<=0||(100-enemy.progress)/Math.Max(.01,enemy.Stat(Attribute.Speed))>next+1e-8)continue;
                var p=e.Plan(enemy,Array.Empty<string>(),skill);var block=e.Player.states.FirstOrDefault(s=>s.kind==EffectKind.Block&&(!s.rangedOnly||skill.reach==Reach.Ranged));
                int unblocked=Math.Max(0,p.nativeSegments-(int)(block?.value??0));
                incoming+=BattleMath.Quote(e.Data.rules,enemy,e.Player,p,p.nativeCoefficient,0,0,false).damage*unblocked;
                heavy|=p.nativeCoefficient>=1.8;ranged|=skill.reach==Reach.Ranged;melee|=skill.reach==Reach.Melee;
            }
            Pick.Choice choice=null;
            if(policy>=2)
            {
                double net=Math.Max(0,incoming-e.Player.shield),missing=e.Player.panel.hp-e.Player.hp;
                if(missing>e.Player.panel.hp*.25&&(e.Player.hp<e.Player.panel.hp*.45||net>=e.Player.hp*.75))
                    choice=Pick.Choose(e,bank,s=>s.effects.Any(f=>f.kind==EffectKind.Heal)||s.resourceHeal.At(5)>0);
                if(choice==null&&incoming>0&&(heavy||net>e.Player.panel.hp*.2)&&e.Player.shield<incoming*.9)
                    choice=Defense(e,bank,incoming,ranged,melee);
            }
            string buff=Pick.MainBuff(e.Loadout.weaponId);
            if(choice==null&&policy>0&&!Pick.Buff(e,buff))choice=Pick.Choose(e,bank,s=>s.id==buff);
            if(choice==null&&policy==3)choice=Pick.Choose(e,bank,s=>s.effects.Any(f=>f.negative&&!f.pending&&(f.kind==EffectKind.Poison||f.kind==EffectKind.Burn||f.kind==EffectKind.SpeedDown)&&e.LegalTargets(e.Player,s).Any(t=>t.State(f.kind)==null)));
            return choice??Pick.Choose(e,bank,s=>s.coefficient.At(5)>0&&s.pattern!=Pattern.Counter&&s.pattern!=Pattern.Charge&&s.pattern!=Pattern.Watch&&(!special||s.damageType==DamageType.Special));
        }
        static DebugLoadout Profile(BattleCatalog source,TrainingConfig growth,int wi,int level,int budget,string probe)
        {
            DebugLoadout p;
            if(budget==0){p=DebugLoadout.Initial(source,source.weapons[wi].id);p.enhancements=growth.Steps(p.weaponId,level);}
            else
            {
                string id=$"w{wi}_g{level}_b{budget}_ext";
                p=JsonUtility.FromJson<Bundle>(growth.testBuilds.Single(x=>x.name==id).text).profile.Copy();
            }
            if(probe.StartsWith("penetration",StringComparison.Ordinal)||probe.StartsWith("special_penetration",StringComparison.Ordinal))
                foreach(var card in p.cards){var s=source.Skill(p.Skill(source,card.cardId));if(s.match==MatchType.Offense)card.traits[probe.EndsWith("_first",StringComparison.Ordinal)?0:card.traits.Count>1?1:0]=probe.StartsWith("special_penetration",StringComparison.Ordinal)||s.damageType==DamageType.Special?"破魔":"穿甲";}
            Assert.IsNull(p.Validate(source));return p;
        }
        sealed class Result
        {
            public string variant,weapon,probe,result,hash;public int level,budget,encounter,policy,seed,actions,attack,prep,defense,heal,status,utility,bossAttack,minionAttack,hpLost,healed,absorbed,damage,physical,special,dot;
            public double time;public int[] boss=new int[3];
            public string Row()=>Csv(variant,weapon,level,budget,encounter,policy,probe,seed,result,time,attack,prep,defense,heal,status,utility,actions,bossAttack,minionAttack,hpLost,healed,absorbed,damage,physical,special,dot,boss[0],boss[1],boss[2],hash);
        }
        static Result Run(BattleCatalog data,DebugLoadout profile,int wi,int encounter,int policy,int seed,string probe,string variant,StreamWriter trace)
        {
            var e=new BattleEngine(data,seed,profile);e.Start(wi,encounter);var bank=Pick.Bank(e);var hash=Hash(JsonUtility.ToJson(profile));
            var r=new Result{variant=variant,weapon=profile.weaponId,level=profile.enhancements.Count,budget=profile.budget==PreparationPanel.Budgets[0]?0:Array.IndexOf(PreparationPanel.Budgets,profile.budget),encounter=encounter,policy=policy,seed=seed,probe=probe,hash=hash};
            int loops=0;
            while(!e.Finished&&e.NaturalTime<300-1e-8)
            {
                Assert.Less(++loops,3000);if(e.Active==null)e.Advance(300-e.NaturalTime);if(e.Active==null||e.NaturalTime>=300-1e-8)continue;
                if(e.Active.player)
                {
                    var pick=Decide(e,bank,policy,probe);Assert.NotNull(pick);string kind=Kind(pick.plan);r.actions++;
                    switch(kind){case "攻击":r.attack++;break;case "准备":r.prep++;break;case "防守":r.defense++;break;case "治疗":r.heal++;break;case "状态":r.status++;break;default:r.utility++;break;}
                    Assert.IsNull(e.Confirm(pick.cards,pick.target));
                    bool boss=e.Damage.Any(d=>d.direct&&d.source=="player"&&e.Units.Any(u=>u.id==d.target&&u.monsterId=="彩虹史莱姆"));
                    bool minion=e.Damage.Any(d=>d.direct&&d.source=="player"&&e.Units.Any(u=>u.id==d.target&&u.monsterId=="普通史莱姆"));
                    if(kind=="攻击"){if(boss)r.bossAttack++;if(minion)r.minionAttack++;}
                    trace.WriteLine(Csv(variant,r.weapon,r.level,r.budget,encounter,policy,probe,seed,e.NaturalTime,pick.plan.skill.id,kind,pick.target,boss,minion,string.Join(">",pick.cards),e.Player.hp,e.Player.shield));
                }
                else{if(e.Active.monsterId=="彩虹史莱姆")r.boss[e.Active.phase]++;e.EnemyAction();}
                foreach(var d in e.Damage)
                    if(d.target=="player"){r.hpLost+=d.hpLost;r.absorbed+=d.absorbed;}
                    else{r.damage+=d.hpLost;if(d.direct){if(d.damageType==DamageType.Special)r.special+=d.hpLost;else r.physical+=d.hpLost;}else r.dot+=d.hpLost;}
                r.healed+=e.VisualEvents.Where(v=>v.node==VisualNode.Heal&&v.target=="player").Sum(v=>Math.Max(0,v.amount));
                e.Damage.Clear();e.VisualEvents.Clear();e.Log.Clear();
            }
            r.time=e.NaturalTime;r.result=e.Finished?(e.Won?"胜":"负"):"超时";
            Assert.AreEqual(r.actions,r.attack+r.prep+r.defense+r.heal+r.status+r.utility);Assert.AreEqual(hash,Hash(JsonUtility.ToJson(e.Loadout)));return r;
        }
        [Test,Timeout(1800000)]public void CompareIndependentEnemyCandidatesWithFrozenLegalBuilds()
        {
            string input=Environment.GetEnvironmentVariable("QILING_CALIBRATION_PLAN")??Path.Combine(Root,"Validation","EnemyCalibration","recommended-plan.json");
            string output=Environment.GetEnvironmentVariable("QILING_CALIBRATION_OUTPUT")??Path.Combine(Root,"Validation","EnemyCalibration","Runs",DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,6));Directory.CreateDirectory(output);Directory.CreateDirectory(Path.Combine(output,"configs"));
            var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(input));var source=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");var growth=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");
            string sourceBefore=JsonUtility.ToJson(source),growthBefore=JsonUtility.ToJson(growth);int count=0;
            using(var csv=new StreamWriter(Path.Combine(output,"runs.csv"),false,new System.Text.UTF8Encoding(true)))
            using(var trace=new StreamWriter(Path.Combine(output,"actions.csv"),false,new System.Text.UTF8Encoding(true)))
            {
                csv.WriteLine("variant,weapon,stage,budget,encounter,policy,probe,seed,result,time,attack,prepare,defend,heal,status,utility,total,boss_attack,minion_attack,hp_lost,healed,shield_absorbed,hp_damage,physical_hp,special_hp,dot_hp,boss_basic,boss_prepare,boss_heavy,loadout_hash");
                trace.WriteLine("variant,weapon,stage,budget,encounter,policy,probe,seed,time,skill,kind,target,boss_touched,minion_touched,cards,hp,shield");
                foreach(var variant in plan.variants)
                {
                    var cfg=UnityEngine.Object.Instantiate(growth);cfg.candidates=variant.stages.ToList();
                    foreach(int level in new[]{0,5,10,15})
                    {
                        if(variant.levels!=null&&variant.levels.Length>0&&!variant.levels.Contains(level))continue;
                        if(level==0&&variant.id!="before"&&variant.id!="recommended")continue;
                        var data=cfg.Candidate(source,level);
                        foreach(int wi in Enumerable.Range(0,5))foreach(int budget in level==0?new[]{0}:new[]{0,1,2,3,4})
                        {
                            if(variant.budgets!=null&&variant.budgets.Length>0&&!variant.budgets.Contains(budget))continue;
                            if(budget>=3&&variant.id!="before"&&variant.id!="recommended"&&!variant.id.StartsWith("final"))continue;
                            var profile=Profile(source,growth,wi,level,budget,"standard");
                            File.WriteAllText(Path.Combine(output,"configs",$"{variant.id}_w{wi}_g{level}_b{budget}.json"),JsonUtility.ToJson(new Bundle{profile=profile,catalogJson=JsonUtility.ToJson(data),trainingJson=JsonUtility.ToJson(cfg)},true));
                            foreach(int encounter in new[]{0,1})foreach(int policy in new[]{0,1,2,3})foreach(int seed in plan.seeds)
                            {csv.WriteLine(Run(data,profile,wi,encounter,policy,seed,"standard",variant.id,trace).Row());count++;}
                            if(plan.probes&&level>0&&budget==2&&(variant.id=="before"||variant.id=="recommended"))
                            {
                                foreach(string probe in wi==2?new[]{"penetration","penetration_first","special","special_penetration","special_penetration_first","special_zero_defense"}:new[]{"penetration","penetration_first"})
                                {
                                    var alt=Profile(source,growth,wi,level,budget,probe);var probeData=data;
                                    if(probe=="special_zero_defense"){probeData=UnityEngine.Object.Instantiate(data);var m=probeData.monsters.Single(x=>x.id=="彩虹史莱姆");foreach(var phase in m.phases)phase.specialDefense=0;}
                                    File.WriteAllText(Path.Combine(output,"configs",$"{variant.id}_w{wi}_g{level}_b{budget}_{probe}.json"),JsonUtility.ToJson(new Bundle{profile=alt,catalogJson=JsonUtility.ToJson(probeData),trainingJson=JsonUtility.ToJson(cfg)},true));
                                    foreach(int seed in plan.seeds){csv.WriteLine(Run(probeData,alt,wi,1,2,seed,probe,variant.id,trace).Row());count++;}
                                    if(probeData!=data)UnityEngine.Object.DestroyImmediate(probeData);
                                }
                            }
                        }
                        UnityEngine.Object.DestroyImmediate(data);TestContext.Progress.WriteLine(variant.id+" level "+level+" trials="+count);
                    }
                    UnityEngine.Object.DestroyImmediate(cfg);
                }
            }
            Assert.AreEqual(sourceBefore,JsonUtility.ToJson(source));Assert.AreEqual(growthBefore,JsonUtility.ToJson(growth));Assert.Greater(count,100);TestContext.WriteLine("Trials="+count+" Output="+output);
        }
        [Test]public void ActionClassificationNeverCountsNonDamagingPreparationAsAnAttack()
        {
            foreach(var pair in new[]{("钢铁意志","准备"),("灵巧闪避","防守"),("治愈术","治疗"),("威压","状态"),("蓄力斩","准备"),("警戒射击","准备"),("反震架势","准备"),("火焰箭矢","攻击"),("破缚","防守")})
            {var s=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset").Skill(pair.Item1);Assert.AreEqual(pair.Item2,Kind(new ActionPlan{skill=s,chain=5,nativeCoefficient=s.coefficient.At(5)}));}
        }
        [Test]public void DefenseDriverDoesNotValueCleansingWhenThereIsNoDebuff()
        {
            var data=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");var e=new BattleEngine(data,11,DebugLoadout.Initial(data,"大剑"));e.Start(1,0);e.Player.progress=100;e.Advance(0);
            var bank=Pick.Bank(e);var choice=Defense(e,bank,60,true,true);Assert.AreEqual("架剑防御",choice.plan.skill.id);Assert.AreEqual("防守",Kind(choice.plan));Assert.IsFalse(e.Player.states.Any(s=>s.negative));
        }
    }
}
