"""Executable mappings for the current extension sheet. Explicit unresolved boundaries stay in notes."""
import json,re
from pathlib import Path
from chain_growth_rules import KINDS,dump_skill
ROOT=Path(__file__).resolve().parents[1]
KINDS=KINDS+'NextReduction DirectReduction SpecialReduction SpeedDown SpecialAttackDown ArmorBreak ImmunityCharges Taunt EnchantShock Shock Resonance Pressure Charge'.split()
def lin(b=0,p=0):return dict(basis=b,perChain=p)
def effect(k,b=0,p=0,d=0,**kw):
    e=dict(kind=KINDS.index(k),attribute=0,value=lin(b,p),duration=d);e.update(kw);return e
def build(data):
    source=json.loads((ROOT/'Tools/RulesSnapshot.json').read_text(encoding='utf-8'))
    def cells(row):return dict(re.findall(r'([A-Z]+)\d+: (.*?)(?= \| [A-Z]+\d+: |$)',row))
    rows=[cells(r) for s in source if s['sheet'].startswith('14') for r in s['rows']]
    defs={}
    def put(n,b=0,p=0,a=0,pat=0,e=None,**kw):defs[n]=dict(id=n,title=n,attribute=a,pattern=pat,coefficient=lin(b,p),segments=lin(1),effects=e or [],**kw)
    put('稳固招架',e=[effect('Block',p=1,d=1,undispellable=True)])
    put('应急疗伤',e=[effect('Heal',.1,.03,attribute=5)])
    put('乱射',1.2,pat=5,repeatChance=lin(0,.15))
    put('漫天箭雨',.5,pat=6);defs['漫天箭雨']['segments']=lin(0,2)
    put('缝影箭',1,.1,e=[effect('Freeze',1,onHit=True,negative=True)])
    put('火焰箭矢',.5,e=[effect('Burn',1,onHit=True,negative=True,durationPerChain=1)])
    put('蓄力狙击',6,.6,pat=8,penetration=lin(.5))
    put('追猎箭',2.5,condition='debuff',conditionRate=lin(0,.1))
    put('警戒射击',1.5,.1,pat=9,duration=2)
    put('破障箭',2.5,shieldDamageBonus=lin(0,.2))
    put('汲取箭',2.5,lifeSteal=lin(0,.1))
    put('避厄之风',e=[effect('ImmunityCharges',p=1)])
    put('风之庇护',e=[effect('NextReduction',p=.1,percent=True)])
    put('踏风射击',1.5,e=[effect('Advance',p=.06,percent=True,toCaster=True)])
    put('磐石斩',2.7,.15,a=9)
    put('蓄力斩',10,.6,pat=8)
    put('破甲斩',3.4,e=[effect('ArmorBreak',p=1,d=2,onHit=True,stacking=True,negative=True,pending=True,note='破甲层数已记录；每层物防降幅/下限待定，当前不产生防御收益。')])
    put('逆境重斩',3,.15,missingHpCoefficient=3)
    put('破阵斩',3.4,.15,unblockable=True)
    put('铁壁防御',e=[effect('DirectReduction',p=.05,d=1,percent=True)])
    put('援护',e=[effect('Guard',0,d=1)])
    put('挑衅',e=[effect('Taunt',1,d=1,durationStepEvery=3,negative=True)],tauntDuration=True)
    put('威压',e=[effect('SpeedDown',p=.05,d=2,percent=True,negative=True)])
    put('火球术',3,.12,a=1,e=[effect('Burn',1,d=2,onHit=True,negative=True)])
    put('疾风刃',1,a=1,e=[effect('Bleed',p=1,onHit=True,stacking=True,negative=True,pending=True,note='流血伤害/衰减仍待定；直伤正常，层数可查看。')])
    put('寒冰锥',3,a=1,e=[effect('SpeedDown',p=.04,d=2,onHit=True,percent=True,negative=True)])
    put('地刺',1.45,.12,a=1,pat=2)
    put('奥术连弹',.72,a=1,pat=1);defs['奥术连弹']['segments']=lin(2,1)
    put('疾风加护',e=[effect('Advance',p=.06,percent=True)])
    put('抗魔屏障',e=[effect('Shield',2,.2,attribute=3)],shieldMode=1)
    put('生命回流',e=[effect('Heal',.15,.03,attribute=5,targetAttribute=True)])
    put('法术庇护',e=[effect('NextReduction',p=.1,percent=True)])
    put('魔力封锁',e=[effect('SpecialAttackDown',p=.1,d=2,percent=True,negative=True)])
    put('魔力共鸣',e=[effect('Resonance',.3,.05,d=2)])
    put('投矛',3.3,.11)
    put('奔袭突刺',2.2,.11,a=10)
    put('破盾刺',2.75,shieldDamageBonus=lin(0,.2))
    put('贯穿投枪',1.65,.11,pat=7)
    put('回旋扫击',.7,.04,pat=2);defs['回旋扫击']['segments']=lin(2)
    put('振矛破缚',e=[effect('Cleanse',p=1),effect('Shield',1.5,.15,attribute=2)])
    put('固守枪围',e=[effect('Shield',2,.2,attribute=2)],shieldMode=2)
    put('迟滞刺',1.1,e=[effect('SpeedDown',p=.05,d=2,onHit=True,percent=True,negative=True)])
    put('雷霆附锋',e=[effect('EnchantShock',1,d=2,secondaryDurationPerChain=1)])
    put('牵制架势',e=[effect('Pressure',p=.02,d=2,percent=True)])
    put('突进盾击',3.75,a=2,e=[effect('Push',p=.03,onHit=True,percent=True)])
    put('震荡盾击',1.5,.15,a=2,pat=2)
    put('反震架势',1.5,.15,a=2,pat=4,duration=1)
    put('抗魔防御',e=[effect('SpecialReduction',p=.1,d=1,percent=True)])
    put('援盾',e=[effect('Shield',2,.2,attribute=2)])
    put('群体屏障',e=[effect('Shield',.06,.01,attribute=5)])
    put('舍盾疗伤',shieldCost=1,resourceHeal=lin(.6,.12))
    put('震慑怒吼',e=[effect('Weakness',p=1,d=2,stacking=True,negative=True)])
    put('迟缓威压',e=[effect('SpeedDown',p=.03,d=2,percent=True,negative=True)])
    put('挑战怒吼',e=[effect('Taunt',1,d=1,durationStepEvery=3,negative=True)],tauntDuration=True)
    overrides={
      '援护':5,'援盾':5,'疾风加护':4,'抗魔屏障':4,'生命回流':4,'法术庇护':4,'魔力共鸣':4,
      '地刺':2,'漫天箭雨':2,'贯穿投枪':0,'回旋扫击':1,'震荡盾击':1,'震慑怒吼':1,'迟缓威压':2,'挑战怒吼':2,'反震架势':3,'群体屏障':6}
    notes={
      '蓄力斩':'测试策略：下次正常行动自动替代；保存排谱/词条/系数，释放时读取属性；目标失效按合法目标转火。快照、中断、驱散交互待定；延续不改变等待。镜像此组合受限。',
      '蓄力狙击':'测试策略：下次正常行动自动替代；保存排谱/词条/系数，释放时读取属性；目标失效按合法目标转火。快照、中断、驱散交互待定；延续不改变等待。镜像此组合受限。',
      '抗魔屏障':'专属盾与其他种类护盾的扣除顺序待定：当前禁止不同盾种并存，单独测试。仅特殊直接伤害吸收，间接伤害分类待定；屏障存在期间免疫减益。',
      '固守枪围':'与其他盾种混合扣除顺序待定：当前禁止不同盾种并存，单独测试。近战直接伤害消耗半量盾点；护盾总值/资源消耗仍读取真实盾点。',
      '舍盾疗伤':'同种盾可消耗全部；混合盾池不开放，避免自行决定多盾消耗顺序。',
      '魔力共鸣':'测试策略：每次特殊直接伤害出招至多恢复一次，读取施法者即时特防；快照/来源失效待定。镜像/词条属性整次加值用于继发治疗的交互受限。',
      '援护':'基本单体守护已接入；同目标多重守护与群攻转移顺序待定，组合受限。',
      '避厄之风':'按每个独立Effect施加事件消耗一次；同技能多种减益的合并事件粒度待定，日志明确逐Effect测试口径。'}
    initial={s['id']:s for s in data['skills']}
    for card in data['cards']:
        s=initial[card['skill']];s.setdefault('weapons',[])
        for w in data['weapons']:
            if card['id'] in w['cards'] and w['id'] not in s['weapons']:s['weapons'].append(w['id'])
        s['match']=card['match']
    for row in rows:
        if row.get('C') not in ('物理','特殊','变化'):continue
        name=row['B'];weapons=row['A'].split('／');match={'攻势':0,'生存':1,'状态':2}[row['E']]
        if name in initial and name not in defs:
            initial[name].update(weapons=sorted(set(initial[name].get('weapons',[])+weapons)),extension=True,match=match);continue
        s=defs[name];s.update(weapons=weapons,extension=True,match=match,description=row['F'],note=notes.get(name,row.get('G','')),
            damageType={'物理':0,'特殊':1,'变化':2}[row['C']],reach={'—':0,'近战':1,'远程':2}[row['D']])
        s['target']=overrides.get(name,0 if s['coefficient']['basis'] or name in ('挑衅','威压','魔力封锁','警戒射击') else 3)
        if name in ('警戒射击','反震架势','蓄力斩','蓄力狙击'):s['target']=3 if name=='警戒射击' else s['target']
        if name in initial:initial[name].update(s)
        else:data['skills'].append(s)
    rarity={}
    for sh in source:
        if sh['sheet'].startswith('15'):
            for raw in sh['rows']:
                r=cells(raw)
                if r.get('A') in [t['id'] for t in data['traits']]:rarity[r['A']]=r.get('C','待配置')
    for t in data['traits']:t['rarity']=rarity.get(t['id'],'待定')
    data['pending']=[p for p in data['pending'] if '完整扩展技能卡池' not in p and not p.startswith('扩展技能已接入；')]
    data['pending'].append('扩展技能已接入；破甲降幅、流血、蓄力快照、多盾顺序与部分反应组合仍按技能具体限制提示。成长点分布/词条获取节奏为可编辑测试假设，不等同掉落进度。')
    return data

if __name__=='__main__':
    path=ROOT/'nine-card-roguelike/Assets/Data/InitialRules.json'
    data=build(json.loads(path.read_text(encoding='utf-8')));path.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print('Registered skills:',len(data['skills']))
