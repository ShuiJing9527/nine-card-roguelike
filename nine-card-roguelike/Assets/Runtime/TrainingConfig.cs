using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Qiling
{
    [Serializable] public class GrowthStep
    {
        public int hp,attack,specialAttack,defense,specialDefense,speed;
        public int Points=>hp+attack+specialAttack+defense+specialDefense+speed;
        public bool Valid=>hp>=0&&attack>=0&&specialAttack>=0&&defense>=0&&specialDefense>=0&&speed>=0&&Points>=4&&Points<=5;
        public GrowthStep Copy()=>(GrowthStep)MemberwiseClone();
        public void Apply(Panel p){p.hp+=hp*10;p.attack+=attack;p.specialAttack+=specialAttack;p.defense+=defense;p.specialDefense+=specialDefense;p.speed+=speed;}
        public string Description()=>$"生命点{hp}(生命+{hp*10})/物攻{attack}/特攻{specialAttack}/物防{defense}/特防{specialDefense}/速度{speed}，共{Points}点";
    }
    [Serializable] public class WeaponGrowth { public string weapon;public int seed;public List<GrowthStep> steps=new List<GrowthStep>(); }
    [Serializable] public class EncounterCandidate
    {
        public int level;
        public string title,notes;
        public int hp,bossHp;
        public double attack,specialAttack,defense,specialDefense,speed,bossAttack,bossSpecialAttack,bossDefense,bossSpecialDefense,bossSpeed;
        public double minionCoefficient=1,bossBasicCoefficient=1,bossHeavyCoefficient=3;
    }
    [CreateAssetMenu(menuName="器灵战斗/成长与遭遇测试")]
    public class TrainingConfig:ScriptableObject
    {
        public string assumptions="测试假设：4/5点各50%，额外点在生命/双攻/双防/速度等权；不代表已确定概率。词条预算独立于强化次数，奇物为0。";
        public List<WeaponGrowth> growth=new List<WeaponGrowth>();
        public List<EncounterCandidate> candidates=new List<EncounterCandidate>();
        public bool baselinePreserved;
        public int growthVersion;
        [Tooltip("可在正常整备界面载入的已验证构筑快照；可直接替换JSON资源")]
        public TextAsset[] testBuilds=Array.Empty<TextAsset>();
        public List<GrowthStep> Steps(string weapon,int count)=>growth.Single(g=>g.weapon==weapon).steps.Take(count).Select(s=>s.Copy()).ToList();
        public static TrainingConfig Defaults(BattleCatalog data)
        {
            var c=CreateInstance<TrainingConfig>();c.growthVersion=2;
            foreach(var w in data.weapons)
            {
                var g=new WeaponGrowth {weapon=w.id,seed=20261000+data.weapons.IndexOf(w)};var rng=new System.Random(g.seed);
                int[] bias=w.id=="猎弓"||w.id=="长矛"?new[]{1,5}:w.id=="大剑"?new[]{1,3}:w.id=="法杖"?new[]{2,4}:new[]{0,3};
                for(int i=0;i<15;i++) {int[] p=new int[6];foreach(int k in bias)p[k]++;int n=4+rng.Next(2);for(int k=2;k<n;k++)p[rng.Next(6)]++;g.steps.Add(new GrowthStep{hp=p[0],attack=p[1],specialAttack=p[2],defense=p[3],specialDefense=p[4],speed=p[5]});}c.growth.Add(g);
            }
            // Independent editable candidates; never overwrite the authored initial encounters.
            var minion=data.monsters.Single(m=>m.id=="普通史莱姆").panel;var boss=data.monsters.Single(m=>m.id=="彩虹史莱姆").panel;
            c.candidates.Add(new EncounterCandidate{level=0,title="候选0：保持原始面板",hp=minion.hp,bossHp=boss.hp,attack=minion.attack,specialAttack=minion.specialAttack,defense=minion.defense,specialDefense=minion.specialDefense,speed=minion.speed,bossAttack=boss.attack,bossSpecialAttack=boss.specialAttack,bossDefense=15,bossSpecialDefense=15,bossSpeed=boss.speed});c.baselinePreserved=true;
            const string calibrationNote="2026-10-30成长校准：原生与中等15词条预算为对照假设，非获取保证。保留双攻、双防与技能系数；主要压缩生命和过密行动。";
            c.candidates.Add(new EncounterCandidate{level=5,title="候选5：魔抗随从＋相位Boss",notes=calibrationNote,hp=240,bossHp=1200,attack=12,specialAttack=9,defense=8,specialDefense=18,speed=12,bossAttack=20,bossSpecialAttack=19,bossDefense=26,bossSpecialDefense=22,bossSpeed=11});
            c.candidates.Add(new EncounterCandidate{level=10,title="候选10：低血高威胁随从＋Boss",notes=calibrationNote,hp=360,bossHp=1400,attack=26,specialAttack=20,defense=12,specialDefense=10,speed=19,bossAttack=31,bossSpecialAttack=29,bossDefense=34,bossSpecialDefense=30,bossSpeed=13,minionCoefficient=1.2});
            c.candidates.Add(new EncounterCandidate{level=15,title="候选15：双防分化随从＋Boss",notes=calibrationNote,hp=300,bossHp=1500,attack=35,specialAttack=28,defense=30,specialDefense=15,speed=25,bossAttack=42,bossSpecialAttack=40,bossDefense=42,bossSpecialDefense=36,bossSpeed=17});return c;
        }
        public BattleCatalog Candidate(BattleCatalog original,int level)
        {
            var d=Instantiate(original);var cfg=candidates.Single(x=>x.level==level);var a=d.monsters.Single(m=>m.id=="普通史莱姆");var b=d.monsters.Single(m=>m.id=="彩虹史莱姆");
            a.panel=new Panel{hp=cfg.hp,attack=cfg.attack,specialAttack=cfg.specialAttack,defense=cfg.defense,specialDefense=cfg.specialDefense,speed=cfg.speed,crit=0};a.phases[0].defense=cfg.defense;a.phases[0].specialDefense=cfg.specialDefense;
            b.panel=new Panel{hp=cfg.bossHp,attack=cfg.bossAttack,specialAttack=cfg.bossSpecialAttack,defense=cfg.bossDefense,specialDefense=cfg.bossSpecialDefense,speed=cfg.bossSpeed,crit=0};
            b.phases[0].defense=cfg.bossDefense;b.phases[0].specialDefense=cfg.bossSpecialDefense;b.phases[1].defense=cfg.bossDefense+10;b.phases[1].specialDefense=Math.Max(0,cfg.bossSpecialDefense-10);b.phases[2].defense=Math.Max(0,cfg.bossDefense-10);b.phases[2].specialDefense=cfg.bossSpecialDefense+10;
            OverrideSkill(d,a.phases[0],cfg.minionCoefficient,"随从_"+level);OverrideSkill(d,b.phases[0],cfg.bossBasicCoefficient,"Boss基础_"+level);OverrideSkill(d,b.phases[2],cfg.bossHeavyCoefficient,"Boss重击_"+level);return d;
        }
        static void OverrideSkill(BattleCatalog data,PhaseDef phase,double value,string tag){var s=JsonUtility.FromJson<SkillDef>(JsonUtility.ToJson(data.Skill(phase.skill)));s.id="候选_"+tag+"_"+s.id;s.coefficient.basis=value;data.skills.Add(s);phase.skill=s.id;}
    }
}
