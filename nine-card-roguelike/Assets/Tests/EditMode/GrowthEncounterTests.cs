using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace Qiling.Tests
{
    // Drives the SAME engine, editable growth asset and legal loadouts used by the preparation UI.
    public class GrowthEncounterTests
    {
        static readonly int[] Seeds={11,29,47,71};
        static readonly string[] Policies={"直接输出","增益准备","意图防守","状态策略"};
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static readonly string RunId=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,6);
        static string Output
        {
            get
            {
                string configured=Environment.GetEnvironmentVariable("QILING_GROWTH_OUTPUT");if(!string.IsNullOrEmpty(configured))return Path.GetFullPath(configured);
                var root=new DirectoryInfo(Application.dataPath);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Tools","RulesSnapshot.json")))root=root.Parent;
                if(root==null)throw new DirectoryNotFoundException("无法定位规则工程根目录");
                return Path.Combine(root.FullName,"Validation","GrowthStages","Runs",RunId);
            }
        }
        static string Csv(params object[] xs)=>string.Join(",",xs.Select(x=>"\""+Convert.ToString(x,Inv).Replace("\"","\"\"")+"\""));
        [Serializable]class ConfigFile
        {
            public int version=2,encounter;public bool candidate=true;public string catalogJson,trainingJson;
            public string id,assumptions,deck;public int level,budget;public DebugLoadout profile;public Panel panel;
            public List<SkillDef> skills;public List<TraitDef> traits;public List<MonsterDef> monsters;public List<EncounterDef> encounters;
        }
        internal sealed class Choice {public string[] cards;public string target;public ActionPlan plan;public double score;}
        internal static string MainBuff(string w)=>w=="猎弓"?"鹰眼校准":w=="大剑"?"狂战之怒":w=="法杖"?"魔力灌注":w=="长矛"?"迅攻架势":"钢铁意志";
        internal static bool Buff(BattleEngine e,string id)=>e.Player.states.Any(s=>s.key.StartsWith(id+":",StringComparison.Ordinal));
        internal static SkillDef Skill(BattleEngine e,string id)=>e.Data.Skill(e.Card(id).skill);
        internal static Dictionary<string,List<string[]>> Bank(BattleEngine e)
        {
            var bank=new Dictionary<string,List<string[]>>();var all=e.Loadout.cards.Select(c=>c.cardId).ToArray();
            foreach(string main in all)
            {
                var rest=all.Where(c=>c!=main).ToArray();var ranks=new List<(string[] cards,double value)>();
                for(int shift=0;shift<8;shift++)foreach(bool reverse in new[]{false,true})
                {
                    var support=Enumerable.Range(0,4).Select(i=>rest[(shift+i)%8]).ToArray();if(reverse)Array.Reverse(support);
                    var cards=new[]{main}.Concat(support).ToArray();var p=e.Plan(e.Player,cards);
                    double value=p.pursuits.Sum(g=>g.count)*.5*(1+p.damageUp)+p.damageUp*5+p.physicalPen+p.specialPen+p.bonus*.03+p.fixedUp*4+p.amplify*4+p.extend;
                    ranks.Add((cards,value));
                }
                bank[main]=ranks.OrderByDescending(x=>x.value).Take(2).Select(x=>x.cards).ToList();
            }return bank;
        }
        internal static Choice Choose(BattleEngine e,Dictionary<string,List<string[]>> bank,Func<SkillDef,bool> filter)
        {
            Choice best=null;
            foreach(var item in bank)
            {
                var skill=Skill(e,item.Key);if(!filter(skill))continue;
                var target=e.LegalTargets(e.Player,skill).OrderBy(u=>u.backRow).ThenBy(u=>u.hp).FirstOrDefault();if(target==null)continue;
                foreach(var cards in item.Value)
                {
                    if(e.Validate(e.Player,cards,target.id)!=null)continue;var p=e.Plan(e.Player,cards);double score=0;
                    if(p.nativeCoefficient>0)
                    {
                        var targets=skill.pattern==Pattern.Sweep?e.LegalTargets(e.Player,skill):new List<Combatant>{target};
                        foreach(var t in targets)
                        {
                            double bonus=p.bonus/Math.Max(1,p.nativeSegments*targets.Count);
                            for(int i=0;i<p.nativeSegments;i++)score+=Expected(e,p,t,skill.pattern==Pattern.Bounce&&i>0?skill.bounceCoefficient:p.nativeCoefficient,bonus,i==0?e.Player.shield*skill.shieldCost*skill.shieldResource:0);
                        }
                        foreach(var group in p.pursuits)score+=group.count*Expected(e,p,target,.5,0,0);
                    }
                    else foreach(var f in skill.effects.Where(f=>!f.negative))
                    {
                        double value=f.value.At(5)*(f.percent?1+p.amplify:1)*(BattleMath.IsFixed(f)?1+p.fixedUp:1);
                        score+=f.kind==EffectKind.Heal||f.kind==EffectKind.Shield?e.Player.Stat(f.attribute)*value+p.bonus:value*100;
                    }
                    if(best==null||score>best.score)best=new Choice{cards=cards,target=target.id,plan=p,score=score};
                }
            }return best;
        }
        static double Expected(BattleEngine e,ActionPlan p,Combatant t,double coeff,double bonus,double resource)=>
            BattleMath.Quote(e.Data.rules,e.Player,t,p,coeff,bonus,resource,false).damage*(1-p.crit)+BattleMath.Quote(e.Data.rules,e.Player,t,p,coeff,bonus,resource,true).damage*p.crit;
        static bool Heavy(BattleEngine e)
        {
            double next=100/Math.Max(.01,e.Player.Stat(Attribute.Speed));
            return e.Units.Where(u=>!u.player&&u.Alive).Any(u=>
            {var m=e.Data.monsters.Single(x=>x.id==u.monsterId);var s=e.Data.Skill(m.phases[u.phase].skill);return s.coefficient.At(0)>=1.8 && (100-u.progress)/Math.Max(.01,u.Stat(Attribute.Speed))<=next;});
        }
        internal static Choice Decide(BattleEngine e,Dictionary<string,List<string[]>> bank,int policy)
        {
            Choice c=null;bool heavy=Heavy(e);string buff=MainBuff(e.Loadout.weaponId);
            if(policy>=2)
            {
                if(e.Player.hp<e.Player.panel.hp*.55)c=Choose(e,bank,s=>s.effects.Any(f=>f.kind==EffectKind.Heal));
                if(c==null && heavy && e.Player.shield<e.Player.panel.hp*.15)c=Choose(e,bank,s=>s.coefficient.At(5)==0&&s.effects.Any(f=>f.kind==EffectKind.Shield||f.kind==EffectKind.Evade||f.kind==EffectKind.Block||f.kind==EffectKind.MeleeReduction||f.kind==EffectKind.DirectReduction));
            }
            if(c==null && policy>0 && !(policy>=2&&heavy) && !Buff(e,buff))c=Choose(e,bank,s=>s.id==buff);
            if(c==null && policy==3)c=Choose(e,bank,s=>s.effects.Any(f=>f.negative&&!f.pending&&(f.kind==EffectKind.Poison||f.kind==EffectKind.Burn||f.kind==EffectKind.SpeedDown)&&e.LegalTargets(e.Player,s).Any(t=>t.State(f.kind)==null)));
            return c??Choose(e,bank,s=>s.coefficient.At(5)>0 && s.pattern!=Pattern.Counter&&s.pattern!=Pattern.Charge&&s.pattern!=Pattern.Watch);
        }
        static void ExtendDeck(BattleCatalog data,DebugLoadout profile)
        {
            var w=data.weapons.Single(w=>w.id==profile.weaponId);string skill=w.id=="猎弓"?"火焰箭矢":w.id=="大剑"?"威压":w.id=="法杖"?"火球术":w.id=="长矛"?"迟滞刺":"迟缓威压";
            int index=w.id=="长矛"?6:w.id=="盾牌"?4:7;Assert.IsNull(profile.SetSkill(data,w.cards[index],skill));
            if(w.id=="长矛")Assert.IsNull(profile.SetSkill(data,w.cards[5],"固守枪围"));
        }
        [Test,Timeout(1800000)]public void AllWeaponsFourStagesAndIndependentBudgetsRunRealEncounters()
        {
            Directory.CreateDirectory(Output);Directory.CreateDirectory(Path.Combine(Output,"configs"));
            var source=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");var growth=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");
            string unchanged=JsonUtility.ToJson(source);int count=0;
            using(var csv=new StreamWriter(Path.Combine(Output,"runs.csv"),false,new System.Text.UTF8Encoding(true)))
            using(var trace=new StreamWriter(Path.Combine(Output,"actions.csv"),false,new System.Text.UTF8Encoding(true)))
            {
                csv.WriteLine("config,weapon,stage,budget,deck,scenario,policy,seed,result,time,attack_actions,total_actions,buff_actions,defense_actions,heal_actions,hp_lost,healed,shield_absorbed,hp_remaining,damage,boss_basic,boss_prepare,boss_heavy,minion_attack_actions,boss_attack_actions");
                trace.WriteLine("config,scenario,policy,seed,time,skill,target,hp_damage,hp,shield");
                foreach(int wi in Enumerable.Range(0,5))foreach(int level in new[]{0,5,10,15})foreach(int budget in level==0?new[]{0}:new[]{1,2,3,4})foreach(bool extension in level==0?new[]{false}:new[]{true})
                {
                    var profile=DebugLoadout.Initial(source,source.weapons[wi].id);profile.enhancements=growth.Steps(profile.weaponId,level);if(extension)ExtendDeck(source,profile);PreparationPanel.ApplyBudget(source,profile,budget);
                    Assert.IsNull(profile.Validate(source));Assert.AreEqual(9,profile.cards.Count);Assert.IsEmpty(profile.relics);if(level==0)Assert.IsTrue(profile.cards.All(c=>c.traits.Count==1));
                    var data=growth.Candidate(source,level);string id=$"w{wi}_g{level}_b{budget}_{(extension?"ext":"pre")}";
                    var panel=source.weapons[wi].panel.Copy();foreach(var step in profile.enhancements)step.Apply(panel);
                    var config=new ConfigFile{id=id,level=level,budget=budget,catalogJson=JsonUtility.ToJson(data),trainingJson=JsonUtility.ToJson(growth),assumptions=growth.assumptions,deck=extension?"扩展状态替换组":"原预组",profile=profile,panel=panel,skills=profile.cards.Select(c=>data.Skill(profile.Skill(data,c.cardId))).ToList(),traits=data.traits,monsters=data.monsters,encounters=data.encounters};
                    File.WriteAllText(Path.Combine(Output,"configs",id+".json"),JsonUtility.ToJson(config,true));
                    var seedEngine=new BattleEngine(data,1,profile);seedEngine.Start(wi,0);var bank=Bank(seedEngine);
                    foreach(int scenario in new[]{0,1,2,3})foreach(int policy in Enumerable.Range(0,4))foreach(int seed in Seeds)
                    {
                        var actual=scenario==2?source:data;var e=new BattleEngine(actual,seed,profile);e.Start(wi,scenario==1||scenario==3?1:0);
                        // Pure equal-time output target: same defenses/phases, huge enemy HP and zero enemy attack attributes.
                        // Never inflate player MaxHP: it would illegally amplify 顽强, shields and recovery.
                        if(scenario==3){e.Units[1].hp=e.Units[1].panel.hp=10000000;e.Units[1].panel.attack=0;e.Units[1].panel.specialAttack=0;}
                        double horizon=scenario==3?180:300;int attacks=0,actions=0,buffs=0,defs=0,heals=0,lost=0,healed=0,absorbed=0,damage=0,minionActions=0,bossActions=0;int[] boss=new int[3];int iterations=0;
                        while(!e.Finished&&e.NaturalTime<horizon-1e-8)
                        {
                            Assert.Less(++iterations,3000,id);if(e.Active==null)e.Advance(horizon-e.NaturalTime);if(e.NaturalTime>=horizon-1e-8)break;if(e.Active==null)continue;
                            if(e.Active.player)
                            {
                                var choice=Decide(e,bank,policy);Assert.NotNull(choice,id+" no legal action");bool attack=choice.plan.nativeCoefficient>0;
                                actions++;if(attack)attacks++;
                                else if(choice.plan.skill.effects.Any(f=>f.kind==EffectKind.Heal))heals++;else if(ChainGrowthTests.Buffs.Contains(choice.plan.skill.id))buffs++;else defs++;
                                int before=e.Damage.Where(d=>d.target!="player").Sum(d=>d.hpLost);Assert.IsNull(e.Confirm(choice.cards,choice.target));
                                if(attack){if(e.Damage.Any(d=>d.direct&&d.source=="player"&&e.Units.Any(u=>u.id==d.target&&u.monsterId=="普通史莱姆")))minionActions++;if(e.Damage.Any(d=>d.direct&&d.source=="player"&&e.Units.Any(u=>u.id==d.target&&u.monsterId=="彩虹史莱姆")))bossActions++;}
                                trace.WriteLine(Csv(id,scenario,Policies[policy],seed,e.NaturalTime,choice.plan.skill.id,choice.target,e.Damage.Where(d=>d.target!="player").Sum(d=>d.hpLost)-before,e.Player.hp,e.Player.shield));
                            }
                            else{var a=e.Active;if(a.monsterId=="彩虹史莱姆")boss[a.phase]++;e.EnemyAction();}
                            foreach(var d in e.Damage)if(d.target=="player"){lost+=d.hpLost;absorbed+=d.absorbed;}else damage+=d.hpLost;
                            healed+=e.VisualEvents.Where(v=>v.target=="player"&&v.node==VisualNode.Heal).Sum(v=>Math.Max(0,v.amount));e.Damage.Clear();e.VisualEvents.Clear();e.Log.Clear();
                        }
                        csv.WriteLine(Csv(id,profile.weaponId,level,budget,config.deck,scenario,Policies[policy],seed,e.Finished?(e.Won?"胜":"负"):"时间上限",e.NaturalTime,attacks,actions,buffs,defs,heals,lost,healed,absorbed,e.Player.hp,damage,boss[0],boss[1],boss[2],minionActions,bossActions));count++;
                    }
                    UnityEngine.Object.DestroyImmediate(data);TestContext.Progress.WriteLine(id+" complete; trials="+count);
                }
            }
            Assert.AreEqual(4160,count);Assert.AreEqual(unchanged,JsonUtility.ToJson(source));TestContext.WriteLine("Growth trials="+count+"; output="+Output);
        }
    }
}
