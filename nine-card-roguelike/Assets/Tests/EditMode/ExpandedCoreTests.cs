using System.Linq;
using NUnit.Framework;
using UnityEditor;
namespace Qiling.Tests
{
    public class ExpandedCoreTests
    {
        BattleCatalog data;
        [SetUp]public void Setup(){data=AssetDatabase.LoadAssetAtPath<BattleCatalog>("Assets/Data/BattleCatalog.asset");}
        BattleEngine Setup(string skill,out string[] cards)
        {
            string weapon=data.Skill(skill).weapons.First();var w=data.weapons.Single(x=>x.id==weapon);var p=DebugLoadout.Initial(data,weapon);
            p.cards[0].skill=skill;foreach(var entry in p.cards)entry.traits=new System.Collections.Generic.List<string>{"同调"};cards=w.cards.Take(5).ToArray();
            var e=new BattleEngine(data,43,p);e.Start(data.weapons.IndexOf(w),0);e.Player.progress=100;e.Advance(0);return e;
        }
        [Test]public void RecoveryUsesBeneficiaryMaxHpAndShieldSourceAttribute()
        {
            var e=Setup("生命回流",out var cards);e.Player.hp=1;int before=e.Player.hp;e.Execute(e.Player,e.Plan(e.Player,cards),"player");
            Assert.AreEqual(before+BattleMath.Round(e.Player.panel.hp*.3),e.Player.hp);
            e=Setup("应急疗伤",out cards);e.Player.hp=1;e.Execute(e.Player,e.Plan(e.Player,cards),"player");Assert.AreEqual(1+BattleMath.Round(e.Player.panel.hp*.25),e.Player.hp);
        }
        [Test]public void SweepAndVolleyNativeSegmentsAndSelfAdvanceAreNotLost()
        {
            var e=Setup("回旋扫击",out var cards);foreach(var u in e.Units.Where(u=>!u.player))u.hp=10000;
            e.Execute(e.Player,e.Plan(e.Player,cards),"enemy0");Assert.AreEqual(2,e.Damage.Count);Assert.IsTrue(e.Damage.All(d=>System.Math.Abs(d.coefficient-.9)<1e-9));
            e=Setup("踏风射击",out cards);e.Confirm(cards,"enemy0");Assert.AreEqual(30,e.Player.progress,1e-9);
        }
        [Test]public void UnblockableAndNextReductionUseTruePerSegmentResolution()
        {
            var e=Setup("破阵斩",out var cards);var t=e.Units[1];t.hp=10000;t.states.Add(new BattleState{kind=EffectKind.Block,value=2});
            e.Execute(e.Player,e.Plan(e.Player,cards),t.id);Assert.Greater(e.Damage[0].hpLost,0);Assert.AreEqual(2,t.State(EffectKind.Block).value);
        }
        [Test]public void TypedPoolsRestrictMixingAndMeleeShieldConsumesHalfPoints()
        {
            var e=Setup("固守枪围",out var cards);e.Execute(e.Player,e.Plan(e.Player,cards),"player");e.Player.shield=20;
            e.ApplyDamage(e.Player,50,"近战盾测试",new DamageRecord{direct=true,reach=Reach.Melee,damageType=DamageType.Physical});
            var d=e.Damage.Last();Assert.AreEqual(20,d.shieldSpent);Assert.AreEqual(40,d.absorbed);Assert.AreEqual(10,d.hpLost);
        }
        [Test]public void SpecialShieldImmunityAndArmorBreakPendingAreExplicit()
        {
            var e=Setup("抗魔屏障",out var cards);e.Execute(e.Player,e.Plan(e.Player,cards),"player");int shield=e.Player.shield;
            e.ApplyDamage(e.Player,5,"物理穿过特殊盾",new DamageRecord{direct=true,damageType=DamageType.Physical});Assert.AreEqual(shield,e.Player.shield);
            e.ApplyDamage(e.Player,5,"特殊扣盾",new DamageRecord{direct=true,damageType=DamageType.Special});Assert.AreEqual(shield-5,e.Player.shield);
            Assert.IsTrue(data.Skill("破甲斩").effects.Single().pending);
        }
        [Test]public void PreparationLockAndGrowthRecordAreEnforced()
        {
            var e=Setup("投矛",out var cards);StringAssert.Contains("锁定",e.ApplyLoadout(e.Loadout));
            var config=TrainingConfig.Defaults(data);try{foreach(var w in data.weapons)foreach(int n in new[]{0,5,10,15}){var steps=config.Steps(w.id,n);Assert.AreEqual(n,steps.Count);Assert.IsTrue(steps.All(s=>s.Valid));if(w.id=="盾牌")Assert.IsTrue(steps.All(s=>s.hp>=1&&s.defense>=1),"盾牌保底为生命点数与物防");}}finally{UnityEngine.Object.DestroyImmediate(config);}
        }
    }
}
