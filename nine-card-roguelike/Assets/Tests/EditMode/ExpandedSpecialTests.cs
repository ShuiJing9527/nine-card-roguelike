using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace Qiling.Tests
{
    public class ExpandedSpecialTests
    {
        BattleCatalog data;
        [Serializable]class Snapshot{public List<SkillDef> skills;}
        static IEnumerable<TestCaseData> Cases()=>JsonUtility.FromJson<Snapshot>(File.ReadAllText("Assets/Data/InitialRules.json")).skills.Where(s=>s.weapons!=null&&s.weapons.Count>0&&s.extension).Select(s=>new TestCaseData(s.id).SetName("扩展实际施放_"+s.id));
        static IEnumerable<TestCaseData> NewCases()=>JsonUtility.FromJson<Snapshot>(File.ReadAllText("Assets/Data/InitialRules.json")).skills.Where(s=>s.extension&&!new[]{"调息","战意","护身之风","疾风步","坚岩加护","盾墙号令"}.Contains(s.id)).Select(s=>new TestCaseData(s.id).SetName("扩展规则资产一致_"+s.id));
        [SetUp]public void Setup(){data=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");}
        BattleEngine New(string skill,out string[] cards,int seed=1)
        {
            var s=data.Skill(skill);var w=data.weapons.Single(w=>w.id==s.weapons.First());var profile=DebugLoadout.Initial(data,w.id);
            string main=w.cards.FirstOrDefault(id=>data.Card(id).skill==skill)??w.cards[0];profile.cards.Single(c=>c.cardId==main).skill=skill;
            foreach(var c in profile.cards)c.traits=new List<string>{"同调"};cards=new[]{main}.Concat(w.cards.Where(id=>id!=main).Take(4)).ToArray();
            var e=new BattleEngine(data,seed,profile);e.Start(data.weapons.IndexOf(w),0);foreach(var enemy in e.Units.Where(u=>!u.player))enemy.hp=enemy.panel.hp=100000;
            e.Player.hp=1;e.Player.shield=s.shieldMode==ShieldMode.General?100:0;e.Player.panel.crit=0;
            var ally=e.Player.Copy();ally.id="ally";ally.title="测试友军";ally.hp=1;ally.shield=0;e.Units.Add(ally);
            Ready(e,e.Player);return e;
        }
        static void Ready(BattleEngine e,Combatant actor){e.ActiveId=null;e.Waiting.Clear();foreach(var u in e.Units)u.progress=0;actor.progress=100;e.Advance(0);}
        [TestCaseSource(nameof(Cases))]public void DefinedExtensionHasAnActualEffectAndPreviewDoesNotSpendRng(string skill)
        {
            var e=New(skill,out var cards);var s=data.Skill(skill);var target=e.LegalTargets(e.Player,s).First();long draws=e.Rng.Draws;
            string preview=e.Preview(cards,target.id);Assert.AreEqual(draws,e.Rng.Draws);StringAssert.Contains(s.title,preview);
            int hp=e.Player.hp,shield=e.Player.shield;Assert.IsNull(e.Confirm(cards,target.id));
            if(s.pattern==Pattern.Charge){Assert.NotNull(e.Player.State(EffectKind.Charge));Ready(e,e.Player);Assert.IsNull(e.Player.State(EffectKind.Charge));Assert.IsTrue(e.Damage.Any(d=>d.skill==skill&&d.calculated>0));}
            else if(s.pattern==Pattern.Watch){e.Player.hp=e.Player.panel.hp;e.Units[1].panel.attack=1;Ready(e,e.Units[1]);e.EnemyAction();Assert.IsTrue(e.Damage.Any(d=>d.source=="player"&&d.skill==skill));}
            else if(s.pattern==Pattern.Counter){Assert.IsTrue(e.Player.states.Any(x=>x.reaction!=null));}
            else Assert.IsTrue(e.Damage.Any(d=>d.calculated>0)||e.Units.Any(u=>u.states.Count>0)||e.Player.hp!=hp||e.Player.shield!=shield||e.Units.Any(u=>u.shield>0&&u.id=="ally")||e.Player.progress>0||s.effects.Any(x=>x.kind==EffectKind.Cleanse),skill+" must not be an empty implementation");
        }
        [TestCaseSource(nameof(NewCases))]public void AuthoredExtensionExactlyMatchesExplicitRuleMapping(string id)
        {
            var expected=JsonUtility.FromJson<Snapshot>(File.ReadAllText("Assets/Data/InitialRules.json")).skills.Single(s=>s.id==id);var actual=JsonUtility.FromJson<SkillDef>(JsonUtility.ToJson(data.Skill(id)));actual.icon=null;actual.presentation=null;
            Assert.AreEqual(JsonUtility.ToJson(expected),JsonUtility.ToJson(actual),id+" field mapping mismatch");
            foreach(int chain in new[]{1,3,5}){var e=New(id,out var cards);var p=e.Plan(e.Player,cards.Take(chain).ToArray());Assert.AreEqual(chain,p.chain);double coefficient=expected.coefficient.At(chain)+expected.missingHpCoefficient*(e.Player.panel.hp-e.Player.hp)/e.Player.panel.hp;Assert.AreEqual(coefficient,p.nativeCoefficient,1e-9,id);Assert.AreEqual(Math.Max(1,(int)expected.segments.At(chain)),p.nativeSegments);}
        }
        [Test]public void ShieldBonusOnlyAmplifiesShieldAndLifeStealUsesOnlyActualHp()
        {
            var e=New("破障箭",out var cards);var t=e.Units[1];t.shield=80;
            e.ApplyDamage(t,60,"盾伤样例",new DamageRecord{direct=true,damageType=DamageType.Physical,shieldMultiplier=2});
            var d=e.Damage.Last();Assert.AreEqual(80,d.shieldSpent);Assert.AreEqual(20,d.hpLost);Assert.AreEqual(40,d.shieldExtra);Assert.AreEqual(100,d.calculated);
            e=New("汲取箭",out cards);t=e.Units[1];t.shield=10000;int hp=e.Player.hp;e.Execute(e.Player,e.Plan(e.Player,cards),t.id);Assert.AreEqual(hp,e.Player.hp);
        }
        [Test]public void ShockIsNotRetroactiveAndExistingShockCanContinueThroughShield()
        {
            var e=New("雷霆附锋",out var cards);e.Execute(e.Player,e.Plan(e.Player,cards),"player");
            var p=e.Plan(e.Player,Array.Empty<string>(),data.Skill("投矛"));p.crit=0;var t=e.Units[1];
            e.Execute(e.Player,p,t.id);Assert.IsFalse(e.Damage.Any(d=>d.label=="感电"));Assert.AreEqual(5,t.State(EffectKind.Shock).remaining);
            t.shield=100;e.Execute(e.Player,p,t.id);Assert.IsTrue(e.Damage.Any(d=>d.label=="感电"));Assert.AreEqual(1,t.states.Count(s=>s.kind==EffectKind.Shock));
        }
        [Test]public void VolleyAndSplitRanksHaveSeparateTargetsAndTrueSegmentRecords()
        {
            var e=New("漫天箭雨",out var cards);e.Execute(e.Player,e.Plan(e.Player,cards),"enemy0");Assert.AreEqual(10,e.Damage.Count(d=>d.direct));Assert.IsTrue(e.Damage.All(d=>Math.Abs(d.coefficient-.5)<1e-9));
            e=New("贯穿投枪",out cards);e.Execute(e.Player,e.Plan(e.Player,cards),"enemy0");CollectionAssert.AreEquivalent(new[]{"enemy0","enemy1"},e.Damage.Select(d=>d.target));
        }
        [Test]public void GuardAndTauntPreserveLegalTargetsAndOwnerTiming()
        {
            var e=New("援护",out var cards);e.Player.hp=e.Player.panel.hp;e.Execute(e.Player,e.Plan(e.Player,cards),"ally");var enemy=e.Units[1];enemy.panel.attack=1;
            e.Execute(enemy,e.Plan(enemy,Array.Empty<string>(),data.Skill("弹跳撞击")),"ally");Assert.AreEqual("player",e.Damage.Last().target);Assert.AreEqual(4,e.Player.State(EffectKind.Guard).charges);
            e=New("挑衅",out cards);e.Execute(e.Player,e.Plan(e.Player,cards),"enemy0");Assert.AreEqual(2,e.Units[1].State(EffectKind.Taunt).remaining);
            var skill=data.Skill("弹跳撞击");CollectionAssert.AreEqual(new[]{"player"},e.LegalTargets(e.Units[1],skill).Select(u=>u.id));
            e.Player.backRow=true;Assert.IsFalse(e.LegalTargets(e.Units[1],skill).Contains(e.Player));
        }
        [Test]public void PressureTriggersOncePerCastAndResonanceOncePerSpecialCast()
        {
            var e=New("牵制架势",out var cards);e.Execute(e.Player,e.Plan(e.Player,cards),"player");var t=e.Units[1];t.progress=90;
            var p=e.Plan(e.Player,Array.Empty<string>(),data.Skill("连环突刺"));p.nativeSegments=5;p.nativeCoefficient=1;p.crit=0;e.Execute(e.Player,p,t.id);Assert.AreEqual(80,t.progress,1e-9);
            e=New("魔力共鸣",out cards);e.Execute(e.Player,e.Plan(e.Player,cards),"player");var magic=e.Plan(e.Player,Array.Empty<string>(),data.Skill("奥术连弹"));magic.nativeSegments=7;magic.crit=0;
            int before=e.VisualEvents.Count;e.Execute(e.Player,magic,"enemy0");Assert.AreEqual(1,e.VisualEvents.Skip(before).Count(v=>v.node==VisualNode.Heal));
        }
        [Test]public void PreparedMainSkillAndAdjacentTypeMatchingUseOverrides()
        {
            var e=New("火球术",out var cards);Assert.AreEqual("火球术",e.Card(cards[0]).skill);Assert.AreEqual(MatchType.Offense,e.Card(cards[0]).match);
            Assert.AreEqual(109,data.skills.Count);Assert.AreEqual(data.skills.Count,data.skills.Select(s=>s.id).Distinct().Count());
        }
        [Test]public void GroupStatusesReachEachLegalEnemyAndEachAllyGetsOwnShieldBoost()
        {
            var e=New("迟缓威压",out var cards);e.Execute(e.Player,e.Plan(e.Player,cards),"enemy0");Assert.IsTrue(e.Units.Where(u=>!u.player).All(u=>u.State(EffectKind.SpeedDown)!=null));
            e=New("挑战怒吼",out cards);e.Execute(e.Player,e.Plan(e.Player,cards),"enemy0");Assert.IsTrue(e.Units.Where(u=>!u.player).All(u=>u.State(EffectKind.Taunt).remaining==2));
            e=New("群体屏障",out cards);e.Player.shield=0;var ally=e.Units.Single(u=>u.id=="ally");ally.states.Add(new BattleState{kind=EffectKind.ShieldBoost,value=10});e.Execute(e.Player,e.Plan(e.Player,cards),"player");
            Assert.AreEqual(BattleMath.Round(e.Player.panel.hp*.11),e.Player.shield);Assert.AreEqual(BattleMath.Round(e.Player.panel.hp*.22),ally.shield);
        }
        [Test]public void AmplificationSupportsEnemyPercentDebuffsButNeverLifeStealOrShieldDamageBonus()
        {
            foreach(string name in new[]{"魔力封锁","威压","汲取箭","破障箭"})
            {
                var e=New(name,out var cards);var profile=e.Loadout;foreach(var c in profile.cards)c.traits=new List<string>{"增幅"};var p=e.Plan(e.Player,cards,configuration:profile);
                if(name=="魔力封锁"||name=="威压"){Assert.AreEqual(.75,p.amplify,1e-9);e.Execute(e.Player,p,"enemy0");var f=p.skill.effects.Single();Assert.AreEqual(f.value.At(5)*1.75,e.Units[1].State(f.kind).value,1e-9);}
                else {Assert.AreEqual(0,p.amplify);Assert.IsTrue(p.traitHints.Any(h=>h.Contains("不放大吸血")));}
            }
        }
    }
}
