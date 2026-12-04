using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace Qiling.Tests
{
    // Research harness only. No formulas, assets or player loadouts are edited during a trial.
    public class FixedBuildStrategyTests
    {
        static readonly int[] Seeds={11,29,47,71,101,137,173,211};
        static readonly string[] BuildNames={"全攻穿透","全攻连锁","全攻双锋","全攻暴击","分工长效","分工强度","分工暴击","分工字段适配"};
        static readonly string[] PolicyNames={"直接攻击","开场增益一次","主增益到期补","次增益到期补","多增益组合","意图防守","意图增益防疗","仅重击前准备"};
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static string Output => Environment.GetEnvironmentVariable("QILING_FIXED_BUILD_OUTPUT")??Path.GetFullPath("../Validation/FixedBuildStrategies");
        [Serializable] sealed class DeckFile { public string id,weapon,deck,build,hash; public DebugLoadout loadout; public List<CardDef> cards; }
        [Serializable] sealed class Selection { public string config; public int scenario,policy; }
        [Serializable] sealed class SelectionFile { public Selection[] entries; public int[] seeds; }
        sealed class Context : IDisposable
        {
            public BattleCatalog data; public WeaponDef weapon; public DebugLoadout profile;
            public string id,deck,build,hash,primary,secondary;
            public Dictionary<string,List<string[]>> sequences=new Dictionary<string,List<string[]>>();
            public void Dispose() { UnityEngine.Object.DestroyImmediate(data); }
        }
        sealed class Choice { public string[] cards; public string target; public ActionPlan plan; public double score; }
        sealed class Point { public double t; public int damage; }
        sealed class Row
        {
            public string id,config,weapon,deck,build,scenario,policy,result,hash,kills="";
            public int seed,damage,calculated,outShield,inShield,hpLost,heal,shieldGained,hp,playerActions,enemyActions,buffs,shields,heals,criticals,multiBuffActions,heavyDefenses;
            public double end,horizon,covered,firstBuff=-1,firstCross=-1,sustainedCross=-1,meanAttack,meanDefense,meanSpeed;
            public List<Point> curve=new List<Point>();
            public string Csv() => CsvLine(id,config,weapon,deck,build,scenario,policy,seed,result,end,horizon,damage,calculated,outShield,inShield,hpLost,heal,shieldGained,hp,playerActions,enemyActions,buffs,shields,heals,criticals,covered/Math.Max(.001,end)*100,firstBuff,firstCross,sustainedCross,multiBuffActions,heavyDefenses,meanAttack,meanDefense,meanSpeed,hash,kills);
        }
        static string CsvLine(params object[] fields) => string.Join(",",fields.Select(f=>"\""+Convert.ToString(f,Inv).Replace("\"","\"\"")+"\""));
        static string Hash(string value) { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant(); }
        static bool ActiveBuff(BattleEngine e,string skill) => skill!=null && e.Player.states.Any(s=>s.key.StartsWith(skill+":",StringComparison.Ordinal));
        static bool IsBuff(SkillDef s) => ChainGrowthTests.Buffs.Contains(s.id);
        static bool IsShield(SkillDef s) => s.effects.Any(f=>f.kind==EffectKind.Shield);
        static bool IsHeal(SkillDef s) => s.effects.Any(f=>f.kind==EffectKind.Heal);

        static Context Make(BattleCatalog source,int weaponIndex,int build,bool war)
        {
            var c=new Context {data=UnityEngine.Object.Instantiate(source),deck=war?"战意合法替换组":"原预组",build=BuildNames[build]}; c.weapon=c.data.weapons[weaponIndex];
            if(war)
            {
                int index=c.weapon.id=="法杖"?5:7;
                string id="扩展_"+c.weapon.id+"_战意";
                c.data.cards.Add(new CardDef {id=id,skill="战意",match=MatchType.Status,traits=new List<string>{"破势"}}); c.weapon.cards[index]=id;
            }
            c.profile=DebugLoadout.Initial(c.data,c.weapon.id);
            string pen=c.weapon.id=="法杖"?"破魔":"穿甲";
            foreach(var entry in c.profile.cards)
            {
                var skill=c.data.Skill(c.data.Card(entry.cardId).skill); string[] traits;
                if(build==0) traits=new[]{"追击","锋锐",pen};
                else if(build==1) traits=new[]{"追击","锋锐","连锁反应"};
                else if(build==2) traits=new[]{"追击","锋锐","锋锐"};
                else if(build==3) traits=new[]{"追击","专注","破势"};
                else if(IsBuff(skill))
                {
                    bool layers=skill.effects.Any(f=>f.stacking),fixedAmount=skill.effects.Any(BattleMath.IsFixed),percent=skill.effects.Any(f=>f.percent && !f.negative);
                    if(build==4) traits=new[]{"强化","延续","延续"};
                    else if(build==5) traits=percent?new[]{"强化","增幅","延续"}:new[]{"强化","强化","延续"};
                    else if(build==6) traits=skill.id=="战意"?new[]{"增幅","延续","延续"}:new[]{"强化","延续","连锁反应"};
                    else traits=layers?new[]{"深化","延续","连锁反应"}:fixedAmount && percent?new[]{"强化","增幅","延续"}:percent?new[]{"增幅","增幅","延续"}:new[]{"强化","强化","延续"};
                }
                else if(IsShield(skill)||IsHeal(skill)) traits=new[]{"强化","壁障","顽强"};
                else if(build==7 && skill.coefficient.At(5)==0 && skill.effects.Any(f=>f.HasDuration && !f.negative))
                    traits=skill.effects.Any(f=>f.percent && !f.negative)?new[]{"增幅","延续","连锁反应"}:new[]{"延续","延续","连锁反应"};
                else traits=build==6?new[]{"追击","锋锐","破势"}:new[]{"追击","锋锐",pen};
                entry.traits=traits.ToList();
            }
            Assert.IsNull(c.profile.Validate(c.data)); Assert.AreEqual(9,c.weapon.cards.Distinct().Count());
            c.primary=c.weapon.id=="猎弓"?"鹰眼校准":c.weapon.id=="大剑"?"狂战之怒":c.weapon.id=="法杖"?"魔力灌注":c.weapon.id=="长矛"?"迅攻架势":"钢铁意志";
            c.secondary=c.weapon.id=="大剑"?"磐石之躯":c.weapon.id=="法杖"?"轻羽术":c.weapon.id=="盾牌"?"护盾强化":war?"战意":null;
            c.id=$"w{weaponIndex}_b{build}_{(war?"war":"pre")}"; c.hash=Hash(JsonUtility.ToJson(c.profile));
            if(build==7)
            {
                var check=new BattleEngine(c.data,1,c.profile); check.Start(c.data.weapons.IndexOf(c.weapon),0);
                foreach(var card in c.weapon.cards.Where(id=>IsBuff(c.data.Skill(c.data.Card(id).skill))))
                {
                    var sequence=new[]{card}.Concat(c.weapon.cards.Where(id=>id!=card).Take(4)).ToArray(); var plan=check.Plan(check.Player,sequence);
                    Assert.IsFalse(plan.traitHints.Any(h=>h.StartsWith("1号位·",StringComparison.Ordinal) && h.Contains("无直接伤害或固定量字段")),"Buff-specialized cards must not rely on strengthening a field they do not have");
                }
            }
            BuildBank(c); return c;
        }
        static void BuildBank(Context c)
        {
            var e=new BattleEngine(c.data,1,c.profile); e.Start(c.data.weapons.IndexOf(c.weapon),0);
            foreach(string main in c.weapon.cards)
            {
                var others=c.weapon.cards.Where(id=>id!=main).ToArray(); var all=new List<string[]>();
                for(int a=0;a<5;a++) for(int b=a+1;b<6;b++) for(int d=b+1;d<7;d++) for(int f=d+1;f<8;f++)
                {
                    var picked=new[]{others[a],others[b],others[d],others[f]};
                    all.Add(new[]{main}.Concat(picked).ToArray()); all.Add(new[]{main}.Concat(picked.Reverse()).ToArray());
                }
                var target=e.LegalTargets(e.Player,c.data.Skill(c.data.Card(main).skill)).FirstOrDefault();
                if(target==null) { c.sequences[main]=new List<string[]>{new[]{main}.Concat(others.Take(4)).ToArray()}; continue; }
                var scored=all.Select(cards=>{ var p=e.Plan(e.Player,cards); return new {cards,power=Value(e,p,target),duration=Duration(p)}; }).ToArray();
                c.sequences[main]=new[]{0,.5,1}.Select(k=>scored.OrderByDescending(s=>s.power*Math.Pow(Math.Max(1,s.duration),k)).First().cards).GroupBy(s=>string.Join("/",s)).Select(g=>g.First()).ToList();
            }
        }
        static double Duration(ActionPlan p) => p.skill.effects.Where(f=>f.HasDuration && !f.negative).Select(f=>(double)p.Duration(f.BaseDuration(p.chain))).DefaultIfEmpty(1).Average();
        static double Value(BattleEngine e,ActionPlan p,Combatant target)
        {
            if(p.nativeCoefficient>0)
            {
                if(p.skill.pattern==Pattern.Counter) return 0;
                var targets=p.skill.pattern==Pattern.Sweep?e.LegalTargets(e.Player,p.skill):new List<Combatant>{target};
                double sum=0,allocation=p.bonus/Math.Max(1,p.nativeSegments*targets.Count);
                foreach(var t in targets)
                {
                    for(int i=0;i<p.nativeSegments;i++) sum+=Expected(e,p,t,p.skill.pattern==Pattern.Bounce && i>0?p.skill.bounceCoefficient:p.nativeCoefficient,allocation,i==0?e.Player.shield*p.skill.shieldCost*p.skill.shieldResource:0);
                    if(p.skill.landingCoefficient>0 && e.Data.rules.enableLandingTest) sum+=Expected(e,p,t,p.skill.landingCoefficient,0,0);
                }
                foreach(var group in p.pursuits) sum+=group.count*Expected(e,p,target,group.coefficient,0,0);
                return sum;
            }
            double value=0;
            foreach(var effect in p.skill.effects.Where(f=>!f.negative))
            {
                double v=effect.value.At(p.chain)*(effect.percent?1+p.amplify:1)*(BattleMath.IsFixed(effect)?1+p.fixedUp:1);
                if(effect.kind==EffectKind.Shield || effect.kind==EffectKind.Heal) value+=(e.Player.Stat(effect.attribute)*v+p.bonus)*(effect.kind==EffectKind.Shield?1+e.Player.Sum(EffectKind.ShieldBoost)*.1:1);
                else if(effect.kind==EffectKind.AttackUp) value+=v/Math.Max(1,e.Player.panel.attack)*100;
                else if(effect.kind==EffectKind.SpecialAttackUp) value+=v/Math.Max(1,e.Player.panel.specialAttack)*100;
                else if(effect.kind==EffectKind.DefenseUp) value+=v/Math.Max(1,e.Player.panel.defense)*70;
                else if(effect.kind==EffectKind.SpecialDefenseUp) value+=v/Math.Max(1,e.Player.panel.specialDefense)*70;
                else value+=v*100;
            }
            return value;
        }
        static double Expected(BattleEngine e,ActionPlan p,Combatant t,double coeff,double bonus,double resource) =>
            BattleMath.Quote(e.Data.rules,e.Player,t,p,coeff,bonus,resource,false).damage*(1-p.crit)+BattleMath.Quote(e.Data.rules,e.Player,t,p,coeff,bonus,resource,true).damage*p.crit;
        static Choice Choose(Context c,BattleEngine e,Func<SkillDef,bool> predicate,bool duration=false)
        {
            Choice best=null;
            foreach(var main in c.weapon.cards.Where(id=>predicate(c.data.Skill(c.data.Card(id).skill))))
            {
                var skill=c.data.Skill(c.data.Card(main).skill);
                var target=e.LegalTargets(e.Player,skill).OrderBy(t=>t.backRow).ThenBy(t=>t.hp).FirstOrDefault(); if(target==null) continue;
                foreach(var cards in c.sequences[main])
                {
                    if(e.Validate(e.Player,cards,target.id)!=null) continue;
                    var p=e.Plan(e.Player,cards); double value=Value(e,p,target)*(duration?Math.Sqrt(Duration(p)):1);
                    if(best==null || value>best.score+1e-9) best=new Choice {cards=cards,target=target.id,plan=p,score=value};
                }
            }
            return best;
        }
        static Choice Buff(Context c,BattleEngine e,string id) => ActiveBuff(e,id)||id==null?null:Choose(c,e,s=>s.id==id,true);
        static bool HeavySoon(BattleEngine e,out double incoming)
        {
            incoming=0; bool heavy=false; double playerNext=100/Math.Max(.01,e.Player.Stat(Attribute.Speed));
            foreach(var enemy in e.Units.Where(u=>!u.player && u.Alive))
            {
                var monster=e.Data.monsters.Single(m=>m.id==enemy.monsterId); var skill=e.Data.Skill(monster.phases[enemy.phase].skill);
                double eta=Math.Max(0,100-enemy.progress)/Math.Max(.01,enemy.Stat(Attribute.Speed));
                if(eta>playerNext+.001 || skill.coefficient.At(0)<=0) continue;
                var p=e.Plan(enemy,Array.Empty<string>(),skill);
                incoming+=BattleMath.Quote(e.Data.rules,enemy,e.Player,p,p.nativeCoefficient,0,0,false).damage*p.nativeSegments;
                heavy|=p.nativeCoefficient>=1.8;
            }
            return heavy;
        }
        static Choice Defense(Context c,BattleEngine e,bool heavy,double incoming,bool forceShield=false)
        {
            double missing=e.Player.panel.hp-e.Player.hp;
            if(missing>e.Player.panel.hp*.25)
            {
                var heal=Choose(c,e,IsHeal);
                if(heal!=null && heal.score>Math.Max(8,missing*.25)) return heal;
            }
            if((heavy || forceShield || e.Player.hp<e.Player.panel.hp*.4) && e.Player.shield<Math.Max(e.Player.panel.hp*.25,incoming))
            {
                var shield=Choose(c,e,IsShield); if(shield!=null && shield.score>0) return shield;
                bool ranged=false,melee=false;
                foreach(var enemy in e.Units.Where(u=>!u.player && u.Alive))
                {
                    var monster=c.data.monsters.Single(m=>m.id==enemy.monsterId); var intent=c.data.Skill(monster.phases[enemy.phase].skill);
                    if(intent.coefficient.At(0)>0) { ranged|=intent.reach==Reach.Ranged; melee|=intent.reach==Reach.Melee; }
                }
                // Spears have no shield generator in the prebuilt nine: use their actual ranged parry against ranged heavy intent.
                var ward=Choose(c,e,s=>s.coefficient.At(5)==0 && s.effects.Any(f=>f.kind==EffectKind.Evade || f.kind==EffectKind.Block && (!f.rangedOnly || ranged) || f.kind==EffectKind.MeleeReduction && melee));
                if(ward!=null) return ward;
            }
            return null;
        }
        static Choice Decide(Context c,BattleEngine e,int policy,int priorBuffs)
        {
            double incoming; bool heavy=HeavySoon(e,out incoming); Choice pick=null;
            if(policy==1 && priorBuffs==0 || policy==2) pick=Buff(c,e,c.primary);
            if(policy==3) pick=Buff(c,e,c.secondary);
            if(policy==4)
            {
                foreach(var id in new[]{c.primary,c.secondary,"战意"}.Where(id=>id!=null).Distinct())
                    if((pick=Buff(c,e,id))!=null) break;
            }
            if(policy==5) pick=Defense(c,e,heavy,incoming);
            if(policy==7 && heavy) pick=Buff(c,e,c.weapon.id=="大剑"?"磐石之躯":c.primary);
            if(policy==6)
            {
                pick=Defense(c,e,heavy,incoming);
                if(pick==null && heavy) pick=Buff(c,e,c.weapon.id=="大剑"?"磐石之躯":c.primary);
                if(pick==null && !heavy) pick=Buff(c,e,c.primary);
                if(pick==null && c.secondary!=null && !heavy) pick=Buff(c,e,c.secondary);
            }
            // Shield amplification is evaluated only with an actual shield source.
            if(pick==null && (policy==3 || policy==4 || policy==6) && ActiveBuff(e,"护盾强化")) pick=Defense(c,e,heavy,incoming,true);
            return pick??Choose(c,e,s=>s.coefficient.At(5)>0 && s.pattern!=Pattern.Counter);
        }
        static IEnumerable<int> Policies(Context c)
        {
            yield return 0; yield return 1; yield return 2;
            if(c.secondary!=null) { yield return 3; yield return 4; }
            yield return 5; yield return 6; yield return 7;
        }
        [Test, Timeout(900000)] public void LegalFixedNineCardBuildsCompareStrategiesRealEncountersAndDurableTargets()
        {
            Directory.CreateDirectory(Output); Directory.CreateDirectory(Path.Combine(Output,"configs"));
            bool smoke=Environment.GetEnvironmentVariable("QILING_FIXED_BUILD_SMOKE")=="1";
            string selectionPath=Environment.GetEnvironmentVariable("QILING_FIXED_BUILD_SELECTION");
            var selection=string.IsNullOrEmpty(selectionPath)?null:JsonUtility.FromJson<SelectionFile>(File.ReadAllText(selectionPath));
            var source=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset"); var rows=new List<Row>(); int trials=0;
            using(var traces=new StreamWriter(Path.Combine(Output,"actions.csv"),false,new UTF8Encoding(true)))
            using(var curves=new StreamWriter(Path.Combine(Output,"timelines.csv"),false,new UTF8Encoding(true)))
            {
                traces.WriteLine("trial,time,skill,cards,target,damage_delta,hp,shield,attack,defense,speed,active_buffs,shield_gained,healed,heavy_intent,crit_rate,crit_multiplier");
                curves.WriteLine("trial,time,cumulative_hp_damage");
                for(int weapon=0;weapon<5;weapon++) foreach(int build in smoke?new[]{5}:Enumerable.Range(0,BuildNames.Length)) foreach(bool war in new[]{false,true})
                using(var c=Make(source,weapon,build,war))
                {
                    if(selection!=null && !selection.entries.Any(s=>s.config==c.id)) continue;
                    File.WriteAllText(Path.Combine(Output,"configs",c.id+".json"),JsonUtility.ToJson(new DeckFile {id=c.id,weapon=c.weapon.id,deck=c.deck,build=c.build,hash=c.hash,loadout=c.profile,cards=c.weapon.cards.Select(c.data.Card).ToList()},true));
                    foreach(int scenario in smoke?new[]{0,5}:Enumerable.Range(0,6)) foreach(int seed in smoke?new[]{11}:selection?.seeds??Seeds)
                    {
                        if(selection!=null && !selection.entries.Any(s=>s.config==c.id && s.scenario==scenario)) continue;
                        var paired=new List<Row>();
                        foreach(int policy in Policies(c))
                        {
                            if(selection!=null && !selection.entries.Any(s=>s.config==c.id && s.scenario==scenario && s.policy==policy)) continue;
                            var row=Run(c,scenario,seed,policy,traces,++trials); rows.Add(row); paired.Add(row);
                            foreach(var point in row.curve) curves.WriteLine(CsvLine(row.id,point.t,point.damage));
                        }
                        var direct=paired.Single(r=>r.policy==PolicyNames[0]); foreach(var row in paired.Where(r=>r!=direct)) Payback(direct,row);
                    }
                    TestContext.Progress.WriteLine($"{c.id} finished, {trials} trials");
                }
            }
            File.WriteAllLines(Path.Combine(Output,"runs.csv"),new[]{"trial,config,weapon,deck,build,scenario,policy,seed,result,end_seconds,horizon,hp_damage,calculated,outgoing_shield_absorbed,incoming_shield_absorbed,hp_lost,actual_heal,shield_gained,remaining_hp,player_actions,enemy_actions,buff_casts,shield_casts,heal_casts,criticals,coverage_alive_pct,first_buff_time,first_payback,sustained_payback,multi_buff_actions,heavy_defense_casts,mean_attack,mean_defense,mean_speed,config_sha256,enemy_kill_times"}.Concat(rows.Select(r=>r.Csv())),new UTF8Encoding(true));
            Assert.Greater(rows.Count,smoke?100:selection!=null?500:15000); Assert.IsTrue(rows.All(r=>r.playerActions>0));
            if(selection==null) { Assert.IsTrue(rows.Any(r=>r.heal>0 && r.shieldGained>0)); Assert.IsTrue(rows.Any(r=>r.multiBuffActions>0)); }
            TestContext.WriteLine($"Trials={rows.Count}; fixed configs={rows.Select(r=>r.config).Distinct().Count()}; output={Output}");
        }
        static Row Run(Context c,int scenario,int seed,int policy,StreamWriter trace,int number)
        {
            bool durable=scenario>=4; double horizon=scenario==4?30:durable?180:300; int encounter=durable?1:scenario;
            var e=new BattleEngine(c.data,seed,c.profile); e.Start(c.data.weapons.IndexOf(c.weapon),encounter);
            if(durable) e.Units[1].hp=e.Units[1].panel.hp=1000000;
            var row=new Row {id="r"+number,config=c.id,weapon=c.weapon.id,deck=c.deck,build=c.build,scenario=durable?"耐久Boss"+horizon:c.data.encounters[encounter].title,policy=PolicyNames[policy],seed=seed,horizon=horizon,hash=c.hash};
            row.curve.Add(new Point {t=0,damage=0}); double atkTime=0,defTime=0,speedTime=0; int iterations=0; var dead=new HashSet<string>();
            while(e.NaturalTime<horizon-1e-8 && !e.Finished)
            {
                Assert.Less(++iterations,10000);
                if(e.Active==null)
                {
                    double before=e.NaturalTime; bool covered=e.Player.states.Any(s=>ChainGrowthTests.Buffs.Any(b=>s.key.StartsWith(b+":",StringComparison.Ordinal)));
                    double a=e.Player.Stat(Attribute.Attack),d=e.Player.Stat(Attribute.Defense),v=e.Player.Stat(Attribute.Speed);
                    e.Advance(horizon-before); double dt=e.NaturalTime-before; if(covered) row.covered+=dt; atkTime+=a*dt; defTime+=d*dt; speedTime+=v*dt;
                }
                if(e.NaturalTime>=horizon-1e-8) break; if(e.Active==null) continue;
                bool player=e.Active.player; Choice choice=null; double threat; bool heavy=HeavySoon(e,out threat); int damageBefore=row.damage;
                if(player)
                {
                    choice=Decide(c,e,policy,row.buffs); Assert.NotNull(choice,c.id+" / "+PolicyNames[policy]);
                    Assert.AreEqual(5,choice.cards.Length); Assert.AreEqual(5,choice.cards.Distinct().Count());
                    Assert.IsNull(e.Confirm(choice.cards,choice.target),c.id+" / "+PolicyNames[policy]); row.playerActions++;
                    if(IsBuff(choice.plan.skill)) { row.buffs++; if(row.firstBuff<0) row.firstBuff=e.NaturalTime; }
                    if(IsShield(choice.plan.skill)) row.shields++; if(IsHeal(choice.plan.skill)) row.heals++;
                    if(heavy && (IsShield(choice.plan.skill)||IsHeal(choice.plan.skill)||choice.plan.skill.effects.Any(f=>f.kind==EffectKind.DefenseUp || f.kind==EffectKind.DefensePercent || f.kind==EffectKind.Block || f.kind==EffectKind.Evade || f.kind==EffectKind.MeleeReduction))) row.heavyDefenses++;
                }
                else { e.EnemyAction(); row.enemyActions++; }
                foreach(var record in e.Damage)
                {
                    if(record.target=="player") { row.hpLost+=record.hpLost; row.inShield+=record.absorbed; }
                    else { row.damage+=record.hpLost; row.calculated+=record.calculated; row.outShield+=record.absorbed; if(record.critical) row.criticals++; }
                }
                int shields=e.VisualEvents.Where(v=>v.node==VisualNode.Shield && v.target=="player" && v.amount>0).Sum(v=>v.amount);
                int healed=e.VisualEvents.Where(v=>v.node==VisualNode.Heal && v.target=="player").Sum(v=>v.amount);
                row.shieldGained+=shields; row.heal+=healed;
                foreach(var unit in e.Units.Where(u=>!u.player && !u.Alive)) if(dead.Add(unit.id)) row.kills+=unit.id+"="+e.NaturalTime.ToString("R",Inv)+";";
                row.curve.Add(new Point {t=e.NaturalTime,damage=row.damage});
                if(player)
                {
                    int buffs=ChainGrowthTests.Buffs.Count(b=>ActiveBuff(e,b)); if(buffs>=2) row.multiBuffActions++;
                    trace.WriteLine(CsvLine(row.id,e.NaturalTime,choice.plan.skill.id,string.Join(">",choice.cards),choice.target,row.damage-damageBefore,e.Player.hp,e.Player.shield,e.Player.Stat(Attribute.Attack),e.Player.Stat(Attribute.Defense),e.Player.Stat(Attribute.Speed),string.Join("+",ChainGrowthTests.Buffs.Where(b=>ActiveBuff(e,b))),shields,healed,heavy,choice.plan.crit,choice.plan.critDamage));
                }
                // Only presentation/report queues are discarded, never states, waiting order or RNG.
                e.Damage.Clear(); e.VisualEvents.Clear(); e.Log.Clear();
            }
            row.end=e.NaturalTime; row.hp=e.Player.hp; row.result=e.Finished?(e.Won?"胜":"负"):"未结束";
            row.meanAttack=atkTime/Math.Max(.001,row.end); row.meanDefense=defTime/Math.Max(.001,row.end); row.meanSpeed=speedTime/Math.Max(.001,row.end);
            Assert.AreEqual(c.hash,Hash(JsonUtility.ToJson(e.Loadout)),"A strategy must never reforge during combat"); return row;
        }
        static void Payback(Row direct,Row prep)
        {
            double until=Math.Min(direct.end,prep.end); var times=direct.curve.Concat(prep.curve).Select(p=>p.t).Where(t=>t<=until+1e-8).Distinct().OrderBy(t=>t).ToArray();
            int i=0,j=0; bool behind=false; double candidate=-1;
            foreach(double t in times)
            {
                while(i+1<direct.curve.Count && direct.curve[i+1].t<=t+1e-8) i++;
                while(j+1<prep.curve.Count && prep.curve[j+1].t<=t+1e-8) j++;
                if(prep.curve[j].damage<direct.curve[i].damage) { behind=true; candidate=-1; }
                else if(behind && direct.curve[i].damage>0) { if(prep.firstCross<0) prep.firstCross=t; if(candidate<0) candidate=t; }
            }
            prep.sustainedCross=candidate; prep.curve.Clear(); direct.curve.TrimExcess();
        }
        [Test] public void ConfirmedCounterNameAndIndirectDefenseShieldHealingLinksAreReal()
        {
            var source=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");
            Assert.IsTrue(source.skills.Any(s=>s.id=="招架反击" && s.title=="招架反击")); Assert.IsFalse(source.skills.Any(s=>s.id=="迎击架势"));
            using(var c=Make(source,4,5,false))
            {
                double[] attack=new double[2],shield=new double[2],heal=new double[2],potentialHeal=new double[2];
                for(int mode=0;mode<2;mode++)
                {
                    var e=new BattleEngine(c.data,17,c.profile); e.Start(4,1); e.Player.progress=100; e.Advance(0); e.Units[1].hp=e.Units[1].panel.hp=100000;
                    if(mode==1) { var buff=Buff(c,e,"钢铁意志"); e.Execute(e.Player,buff.plan,"player"); }
                    var hit=Choose(c,e,s=>s.id=="盾击"); hit.plan.crit=0; e.Execute(e.Player,hit.plan,"enemy0"); attack[mode]=e.Damage.Where(d=>d.target=="enemy0").Sum(d=>d.calculated);
                    var guard=Choose(c,e,s=>s.id=="坚盾"); e.Execute(e.Player,guard.plan,"player"); shield[mode]=e.Player.shield;
                    e.Player.hp=1; var recovery=Choose(c,e,s=>s.id=="护盾治疗");
                    var effect=recovery.plan.skill.effects.Single(f=>f.kind==EffectKind.Heal);
                    potentialHeal[mode]=BattleMath.Round(e.Player.Stat(effect.attribute)*effect.value.At(5)*(1+recovery.plan.fixedUp)+recovery.plan.bonus);
                    e.Execute(e.Player,recovery.plan,"player"); heal[mode]=e.Player.hp-1;
                }
                Assert.Greater(attack[1],attack[0]); Assert.Greater(shield[1],shield[0]); Assert.Greater(potentialHeal[1],potentialHeal[0]); Assert.GreaterOrEqual(heal[1],heal[0]);
                Directory.CreateDirectory(Output); File.WriteAllText(Path.Combine(Output,"indirect-links.txt"),$"钢铁意志前/后：盾击整次计算伤害（含同配置词条） {attack[0]}/{attack[1]}；坚盾 {shield[0]}/{shield[1]}；护盾治疗计算恢复 {potentialHeal[0]}/{potentialHeal[1]}；实际恢复 {heal[0]}/{heal[1]}（生命从1开始，受最大生命限制）。\n");
            }
        }
        [Test] public void SpearAttackAndSpeedContributionsAreSeparatedOnResearchCopiesOnly()
        {
            var source=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset"); string original=JsonUtility.ToJson(source.Skill("迅攻架势"));
            Directory.CreateDirectory(Output);
            using(var trace=new StreamWriter(Path.Combine(Output,"spear-mechanism-actions.csv"),false,new UTF8Encoding(true)))
            using(var csv=new StreamWriter(Path.Combine(Output,"spear-mechanisms.csv"),false,new UTF8Encoding(true)))
            {
                trace.WriteLine("trial,time,skill,cards,target,damage_delta,hp,shield,attack,defense,speed,active_buffs,shield_gained,healed,heavy_intent,crit_rate,crit_multiplier");
                csv.WriteLine("component,scenario,seed,result,end_seconds,damage,actions,mean_attack,mean_speed,hp_lost");
                int count=0;
                foreach(string component in new[]{"直接攻击","双收益","仅物攻_机制隔离","仅速度_机制隔离"})
                using(var c=Make(source,3,5,false))
                {
                    var skill=c.data.Skill("迅攻架势");
                    if(component=="仅物攻_机制隔离") skill.effects.RemoveAll(f=>f.kind==EffectKind.SpeedPercent);
                    if(component=="仅速度_机制隔离") skill.effects.RemoveAll(f=>f.kind==EffectKind.AttackUp);
                    foreach(int scenario in new[]{0,1,2,3,4,5}) foreach(int seed in Seeds)
                    {
                        var r=Run(c,scenario,seed,component=="直接攻击"?0:2,trace,++count);
                        csv.WriteLine(CsvLine(component,r.scenario,seed,r.result,r.end,r.damage,r.playerActions,r.meanAttack,r.meanSpeed,r.hpLost));
                    }
                }
                Assert.AreEqual(192,count);
            }
            Assert.AreEqual(original,JsonUtility.ToJson(source.Skill("迅攻架势")),"Mechanism ablations must not change live data");
        }
    }
}
