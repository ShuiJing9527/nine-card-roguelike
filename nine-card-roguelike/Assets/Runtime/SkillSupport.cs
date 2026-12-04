using System.Linq;
namespace Qiling
{
    public static class SkillSupport
    {
        public static string Limits(SkillDef skill)
        {
            string text=skill.note??"";
            if(skill.effects.Any(e=>e.kind==EffectKind.SpeedDown||e.kind==EffectKind.SpeedPercent))text+="\n加速/减速混合顺序待定，当前不同时叠放；附带直伤仍正常。";
            if(skill.effects.Any(e=>e.kind==EffectKind.SpeedDown||e.kind==EffectKind.SpecialAttackDown))text+="\n减益下限未单独定稿：当前测试沿用属性最低0；重复同名不叠幅，其他同类减益加算。增幅可提高对敌属性百分比减益，不提高自身代价。";
            if(skill.effects.Any(e=>e.kind==EffectKind.Weakness||e.kind==EffectKind.SpecialAttackDown))text+="\n虚弱与特攻封锁组合顺序待定，当前不同时叠放。";
            if(skill.target==TargetMode.OtherAlly)text+="\n当前单角色遭遇没有其他己方目标时无法施放；实体卡可在后槽贡献词条。";
            if(skill.pattern==Pattern.Counter||skill.pattern==Pattern.Watch)text+="\n多种反应姿态并存和递归反应边界待定，当前使用者仅允许一种反应姿态生效。";
            if(skill.shieldMode!=ShieldMode.General)text+="\n不同盾种不并存；特殊盾的免疫范围暂沿用negative字段，间接伤害分类边界待定。";
            if(skill.shieldMode==ShieldMode.MeleeEfficient)text+="\n半耗盾遇奇数伤害时盾点向上取整；与破盾额外伤害的组合顺序待定，当前限制该组合。";
            foreach(var e in skill.effects.Where(e=>e.pending))text+="\n"+e.note;
            return text;
        }
    }
}
