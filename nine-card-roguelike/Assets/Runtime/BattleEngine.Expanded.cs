using System;
using System.Collections.Generic;
using System.Linq;
namespace Qiling
{
    public sealed partial class BattleEngine
    {
        bool shockResolving;
        void HealExpanded(Combatant source,Combatant target,int calculated,string skill,string reason)
        {
            if(!target.Alive)return;int actual=Math.Min(target.panel.hp-target.hp,Math.Max(0,calculated));target.hp+=actual;
            Write($"{reason} → {target.title} 恢复{actual}（计算{calculated}，溢出{Math.Max(0,calculated-actual)}）");
            Visual(VisualNode.Heal,source.id,target.id,skill,reason,amount:actual);
        }
        string ExpandedValidation(Combatant actor,SkillDef skill,Combatant target)
        {
            if(skill.shieldDamageBonus.At(1)>0&&target.shield>0&&target.shieldMode==ShieldMode.MeleeEfficient)return "限制：破盾增伤与半耗盾的组合顺序待定，请选择其他攻击。";
            if(skill.effects.Any(e=>e.kind==EffectKind.Shield) && target.shield>0 && target.shieldMode!=skill.shieldMode)return "限制：不同种类护盾共存顺序待定；请先耗尽当前护盾。";
            if(skill.pattern==Pattern.SplitRanks && Units.Any(u=>u.Alive&&u.player!=actor.player&&!u.backRow) && target.backRow)return "贯穿投枪首目标须为前排。";
            if(actor.State(EffectKind.Taunt)!=null && (skill.pattern==Pattern.Bounce||skill.pattern==Pattern.SplitRanks))return "限制：挑衅与弹射/贯穿目标序列的交互待定，请选择其他技能。";
            if(skill.effects.Any(e=>e.kind==EffectKind.Guard) && (actor.State(EffectKind.Guard)!=null||Units.Any(u=>u.Alive&&u.states.Any(s=>s.kind==EffectKind.Guard&&s.linkedTarget==target.id))))return "限制：多重守护的转移顺序待定。";
            return null;
        }
        void ShockAfterDamage(Combatant target,int actual)
        {
            if(shockResolving||PreviewMode||actual<=0||target.State(EffectKind.Shock)==null)return;
            shockResolving=true;
            try {while(target.Alive && Rng.Next()<.5) {Write("感电：独立50%继续判定，固定5点间接伤害，不暴击/不读双防。");ApplyDamage(target,5,"感电");}}
            finally {shockResolving=false;}
        }
        List<Combatant> SplitTargets(Combatant actor,Combatant primary)
        {
            var enemies=Units.Where(u=>u.Alive&&u.player!=actor.player).ToList();var result=new List<Combatant>{primary};
            var pool=enemies.Where(u=>u!=primary && u.backRow).ToList();var second=RandomTarget(pool);if(second!=null)result.Add(second);return result;
        }
        void AfterExpandedHit(Combatant actor,Combatant target,ActionPlan plan,CastContext ctx,int actual)
        {
            var enchant=actor.State(EffectKind.EnchantShock);
            if(enchant!=null && target.Alive)
            {
                var old=target.State(EffectKind.Shock);
                if(old==null)target.states.Add(new BattleState{kind=EffectKind.Shock,key="感电",source=actor.id,remaining=enchant.secondaryDuration,appliedAction=ActionSerial,negative=true});
                else {old.remaining=Math.Max(old.remaining,enchant.secondaryDuration);old.appliedAction=ActionSerial;}
                Write($"雷霆附锋施加感电{enchant.secondaryDuration}回合；本段已有伤害不追溯触发新感电。");Visual(VisualNode.StateChanged,actor.id,target.id,plan.skill.id,"感电");
            }
            var resonance=actor.State(EffectKind.Resonance);
            if(actual>0 && plan.skill.damageType==DamageType.Special && resonance!=null && ctx.stanceTargets.Add("共鸣:"+actor.id))
            {
                var source=Units.Find(u=>u.id==resonance.source && u.Alive);
                if(source!=null)HealExpanded(source,actor,BattleMath.Round(source.Stat(Attribute.SpecialDefense)*resonance.value),plan.skill.id,"共鸣每次出招一次/即时特防测试口径");
                else Write("共鸣来源已失效，未定边界：不执行治疗。");
            }
            foreach(var owner in Units.Where(u=>u.Alive&&u.player==actor.player))
            {
                var pressure=owner.State(EffectKind.Pressure);
                if(target.Alive&&pressure!=null && ctx.stanceTargets.Add("牵制:"+owner.id+":"+target.id))
                {double used;ctx.pushed.TryGetValue(target.id,out used);double value=Math.Min(pressure.value,Math.Max(0,Data.rules.pushCap-used));ctx.pushed[target.id]=used+value;Write("牵制架势：本次出招对该目标首次命中推条");Push(target,-value*100);}
            }
        }
        Combatant GuardReceiver(Combatant target,ActionPlan plan,CastContext ctx)
        {
            ctx.actualTarget=target;
            foreach(var guard in Units.Where(u=>u.Alive&&u.player==target.player&&u!=target))
            {
                var state=guard.states.Find(s=>s.kind==EffectKind.Guard&&s.linkedTarget==target.id&&s.charges>0);
                if(state==null)continue;
                if(plan.skill.pattern==Pattern.Sweep || plan.skill.target==TargetMode.AllEnemies) {Write("限制：群攻守护转移顺序待定，本段不转移。");continue;}
                state.charges--;ctx.actualTarget=guard;ctx.guardReduction=state.value;if(state.charges==0)guard.states.Remove(state);Write($"守护转移：{target.title} → {guard.title}，剩余{state.charges}段，以守护者双防/格挡/护盾结算。");return guard;
            }
            ctx.guardReduction=0;return target;
        }
        ActionPlan AsDirectReaction(ActionPlan source)
        {
            var p=new ActionPlan {skill=UnityEngine.JsonUtility.FromJson<SkillDef>(UnityEngine.JsonUtility.ToJson(source.skill)),chain=source.chain,nativeCoefficient=source.nativeCoefficient,nativeSegments=source.nativeSegments,nativeTotal=source.nativeTotal,bonus=source.bonus,damageUp=source.damageUp,physicalPen=source.physicalPen,specialPen=source.specialPen,crit=source.crit,critDamage=source.critDamage,criticalPen=source.criticalPen,bypass=source.bypass,amplify=source.amplify,fixedUp=source.fixedUp,extend=source.extend,pursuits=source.pursuits,conditionalBonuses=source.conditionalBonuses,traitHints=source.traitHints,currentChains=source.currentChains,durationSources=source.durationSources};
            p.nativeSegmentsBySlot=source.nativeSegmentsBySlot;
            p.skill.pattern=Pattern.Single;p.skill.target=TargetMode.Enemy;return p;
        }
        void WatchEnemyEnd(Combatant enemy)
        {
            if(!enemy.Alive)return;
            foreach(var owner in Units.Where(u=>u.Alive&&u.player!=enemy.player).ToList())
            foreach(var state in owner.states.Where(s=>s.kind==EffectKind.Watch && s.reaction!=null).ToList())
            {
                if(state.lastTrigger==ActionSerial)continue;state.lastTrigger=ActionSerial;var p=AsDirectReaction(state.reaction);
                if(LegalTargets(owner,p.skill).Contains(enemy)) {Write("警戒射击：敌人完整行动结束后独立出招，不额外结束使用者行动。");Execute(owner,p,enemy.id);}
            }
        }
        bool ReleaseCharge(Combatant actor)
        {
            var state=actor.states.Find(s=>s.kind==EffectKind.Charge&&s.charged!=null);if(state==null)return false;
            actor.states.Remove(state);var p=state.charged;p.releasing=true;var legal=LegalTargets(actor,p.skill);var target=legal.Find(u=>u.id==state.linkedTarget)??RandomTarget(legal);
            Write("蓄力释放替代本次正常行动（测试策略：排谱/系数快照，属性即时读取，目标失效合法转火；快照/中断待定）。");
            IsResolving=true;
            try{if(target!=null)Execute(actor,p,target.id);else Write("蓄力终止：无合法目标。");EndAction(actor);}
            finally{IsResolving=false;}return true;
        }
    }
}
