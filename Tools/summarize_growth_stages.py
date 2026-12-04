"""Summarize real engine trials; do not overwrite live enemy or weapon parameters."""
import csv,json,statistics as st,sys
from pathlib import Path
from collections import defaultdict
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Validation/GrowthStages/Final'
if len(sys.argv)>1:OUT=Path(sys.argv[1]).resolve()
rows=list(csv.DictReader((OUT/'runs.csv').open(encoding='utf-8-sig')))
assert len(rows)==4160,len(rows)
configs={p.stem:json.loads(p.read_text(encoding='utf-8')) for p in (OUT/'configs').glob('*.json')}
assert len(configs)==65,len(configs)
for c in configs.values():
    p=c['profile'];assert len(p['cards'])==len({x['cardId'] for x in p['cards']})==9
    assert len(p['enhancements'])==c['level'] and not p['relics']
    assert all(1<=len(x['traits'])<=3 for x in p['cards'])
    if c['level']==0:assert all(len(x['traits'])==1 for x in p['cards']) and all(not x.get('skill') for x in p['cards'])
    if p['weaponId']=='盾牌':assert all(x['hp']>=1 and x['defense']>=1 for x in p['enhancements'])
fields=['time','attack_actions','total_actions','buff_actions','defense_actions','heal_actions','hp_lost','healed','shield_absorbed','damage','boss_basic','boss_prepare','boss_heavy','minion_attack_actions','boss_attack_actions']
def med(rs,f):return st.median(float(r[f]) for r in rs)
groups=defaultdict(list)
for r in rows:groups[r['config'],r['scenario'],r['policy']].append(r)
aggregate=[]
for (cid,scenario,policy),rs in groups.items():
    assert len(rs)==4 and len({r['seed'] for r in rs})==4
    first=rs[0];aggregate.append(dict(config=cid,weapon=first['weapon'],stage=first['stage'],budget=first['budget'],deck=first['deck'],scenario=scenario,policy=policy,wins=sum(r['result']=='胜' for r in rs),trials=len(rs),win_pct=sum(r['result']=='胜' for r in rs)*100/len(rs),**{f:med(rs,f) for f in fields}))
def write(name,rs):
    with (OUT/name).open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rs[0]));w.writeheader();w.writerows(rs)
write('按策略汇总.csv',aggregate)
by=defaultdict(list)
for a in aggregate:by[a['config'],a['scenario']].append(a)
best={k:sorted(v,key=lambda a:(-a['wins'],a['time'],a['hp_lost']))[0] for k,v in by.items()}
budgets={0:'原生单词条',1:'词条少',2:'中等',3:'成型',4:'极限全追击锋锐链反'}
notes=['# 成长阶段自动比较','',
'使用正式 BattleEngine、当前 BattleCatalog、TrainingConfig 和整备所用 DebugLoadout；未修改武器强度、追击50%或原始敌人。',
'65套九卡配置 × 4场景 × 4策略 × 4种子＝4160场。初始强化0仅原生单词条预组；强化5/10/15分别交叉词条少、中等、成型、极限四预算，均无奇物。四种子胜率仅作回归筛查，不能作为精确统计估计。',
'强化按各武器保底生成固定种子前缀：每次4/5点各50%，额外点六属性等权是测试假设；每次获得点数及最终面板见 configs/*.json 与正常整备界面。盾牌保底为生命点数与物防。词条预算不代表某强化次数就能获得；正式获取节奏未接入。',
'场景0＝同阶段候选首遇；1＝同阶段候选单Boss；2＝原始首遇（用于回打早期）；3＝180自然时间耐久靶。耐久靶保留候选防御和相位，敌人生命1000万、双攻0；玩家面板完全不变。耐久靶的胜负和战损不用于评价生存。',
'策略是可复现启发式：直接输出；主增益到期补；敌方重击意图前防守/低血治疗并择机增益；另加已定义毒、灼伤、减速策略。每次五张不同实体卡、每卡最多三词条，全战固定构筑，不战中重铸。仅选取两种候选排谱，不宣称穷尽构筑或全局最优。',
'“总行动”指玩家完整行动，包含准备/防守/治疗；攻击行动再按实际分段记录受击的随从与Boss分别计数，同一次转火可以记入两者。胜者击杀时间为自然时间；失败/时间上限的time是存活或截断时间，不能解释为击杀时间。',
'', '## 同阶段首遇：同构筑内优先胜率、其次击杀时间的策略','',
'|武器|强化|预算|策略|胜/4|自然时间|攻击/总行动|随从/Boss受攻行动|失血/治疗/吸盾|Boss普攻/准备/重击|',
'|---|---:|---|---|---:|---:|---:|---:|---:|---:|']
for cid in sorted(configs,key=lambda k:(int(k.split('_')[0][1:]),configs[k]['level'],configs[k]['budget'])):
    a=best[cid,'0'];notes.append(f"|{a['weapon']}|{a['stage']}|{budgets[int(a['budget'])]}|{a['policy']}|{a['wins']}/4|{a['time']:.2f}|{a['attack_actions']:g}/{a['total_actions']:g}|{a['minion_attack_actions']:g}/{a['boss_attack_actions']:g}|{a['hp_lost']:g}/{a['healed']:g}/{a['shield_absorbed']:g}|{a['boss_basic']:g}/{a['boss_prepare']:g}/{a['boss_heavy']:g}|")
notes+=['','## 成型回打与等时间输出','', '|武器|强化|成型/极限|早期首遇胜率|早期攻击次数|耐久直接输出|耐久增益输出|', '|---|---:|---|---:|---:|---:|---:|']
for cid,c in configs.items():
    if c['budget'] not in (3,4):continue
    early=best[cid,'2'];direct=next(a for a in by[cid,'3'] if a['policy']=='直接输出');buff=next(a for a in by[cid,'3'] if a['policy']=='增益准备')
    notes.append(f"|{c['profile']['weaponId']}|{c['level']}|{budgets[c['budget']]}|{early['win_pct']:g}%|{early['attack_actions']:g}|{direct['damage']:g}|{buff['damage']:g}|")
candidates=[]
for stage in (0,5,10,15):
    selected=[a for (cid,s),a in best.items() if s=='0' and int(a['stage'])==stage and int(a['budget'])==(0 if stage==0 else 2)]
    for a in selected:
        c=configs[a['config']];m=next(m for m in c['monsters'] if m['id']=='普通史莱姆');b=next(m for m in c['monsters'] if m['id']=='彩虹史莱姆');n=a['boss_attack_actions'];small=a['minion_attack_actions'];won=a['wins']==4
        candidates.append(dict(stage=stage,weapon=a['weapon'],budget=budgets[int(a['budget'])],policy=a['policy'],wins=a['wins'],minion_hp=m['panel']['hp'],boss_hp=b['panel']['hp'],minion_attack_actions=small,boss_attack_actions=n,boss_heavy=a['boss_heavy'],minion_hp_estimate_low=round(m['panel']['hp']/small) if won and small else '',minion_hp_estimate_high=round(m['panel']['hp']/small*2) if won and small else '',boss_hp_estimate_low=round(b['panel']['hp']/n*6) if won and n else '',boss_hp_estimate_high=round(b['panel']['hp']/n*8) if won and n else '',advice='原始面板保留，不据此提高' if stage==0 else '存在失败，先分开检查防守与敌方威胁，不能从失败场线性反推血量' if not won else '仅生命线性一阶候选；需重跑，不修改双攻双防速度，不承诺6～8次'))
write('敌人参数建议.csv',candidates)
independent=[]
for level in (0,5,10,15):
    c=next(c for c in configs.values() if c['level']==level);data=json.loads(c['catalogJson']);skillmap={s['id']:s for s in data['skills']}
    for monster in data['monsters']:
        if monster['id'] not in ('普通史莱姆','彩虹史莱姆'):continue
        for phase in monster['phases']:
            independent.append(dict(stage=level,monster=monster['id'],phase=phase['title'],**monster['panel'],actual_defense=phase['defense'],actual_special_defense=phase['specialDefense'],skill=phase['skill'],coefficient=skillmap[phase['skill']]['coefficient']['basis']))
write('候选敌人独立参数.csv',independent)
notes+=['','## 参数判断与限制','',
'按策略汇总.csv 保留全部胜率、攻击/总行动、失血、实际治疗、实际吸盾和Boss三种意图次数，分输出与生存评价；不能只读胜者表的总伤害。',
'敌人参数建议.csv 对原生初始预算/中等预算逐武器列出偏差及血量一阶候选区间。只在4/4全胜时按现有每攻击收益估算随从1～2次、Boss6～8次的HP区间；防御、相位、增益覆盖和行动间隔会使关系非线性，估算不是已校准结果。失败组合不产生血量反推建议。',
'敌方双攻/双防/速度/普攻/重击系数均在 TrainingConfig 独立设置；当前5/10/15候选供比较，并非已达到全部验收节奏的定稿。优先按抗性和威胁分别试调，不统一倍率成长，也不削弱全部武器。',
'若同阶段不同合法预算的击杀次数相差很大，应先明确该阶段词条预算与获取节奏；不能让“极限九卡三词条”兼任初期标尺。成型回打早期允许碾压。Boss没有重击机会的配置单独由boss_heavy=0揭示，不据此静默提高初始面板。',
'所有种子、每次行动技能/目标/伤害、九卡主技能/词条/稀有度、逐次成长与敌人面板都已导出。每份config兼容整备构筑加载格式；项目内 TextAsset 引用提供相同配置。']
notes+=['','## 本轮具体发现','',
'- 初始原生预组：五武器在所测四种子均有4/4获胜策略。Boss受攻行动中位数分别为猎弓7、大剑3.5、法杖5、长矛6、盾牌4；Boss重击均有机会施放。原始面板保持不变，不因部分武器较快就提高初始敌人。',
'- 强化5、中等预算：意图防守使猎弓/大剑/法杖/长矛均4/4获胜；盾牌增益准备也4/4且更快。盾牌准备策略Boss受攻7.5次、实际失血147；意图防守受攻8次、失血11、实际吸盾210，显示输出速度与生存取舍，不能只按伤害排强弱。',
'- 强化10、中等预算：猎弓/法杖/长矛/盾牌意图防守4/4获胜，但Boss受攻30/19/26/16次；大剑四策略在300自然时间内均未获胜。强化15、中等预算仅猎弓/长矛的防守或状态策略完成击杀，受攻约50/42次；其余出现死亡或超时。当前候选已明显超出目标节奏，不能据此判定应削弱增益。',
'- 强化15、成型预算、180自然时间靶：增益准备/直接输出的生命伤害中位数为猎弓24930.5/21372.5、大剑13303/11456、法杖10050/7497、长矛23838.5/16820、盾牌11443.5/8666.5。长矛同时提高攻击和后续速度，盾牌提高计伤物防并改善实战承伤；这些是本构筑内收益，不证明超出所有合法构筑。',
'- 所测状态策略没有稳定取代意图防守：灼伤固定5及中毒固定每层2不会随强化自动放大；施放状态占用攻击行动，减速又会推迟以目标行动结束触发的DOT。需分清输出与控制价值，不把推条当作加速跳毒。',
'- 建议下一轮先试Boss生命：强化5约1400、强化10约1800、强化15约2400，保留现有抗性相位分别复核，再独立微调重击系数/速度；这是尚未运行的第二轮候选，不覆盖当前资产，也不承诺同时满足所有武器6～8次。当前中等预算的逐武器HP建议区间互不完全重叠，应先明确实际获取预算。随从先按建议CSV的逐武器1～2次区间检查，不作全属性统一倍率。']
(OUT/'结果摘要.md').write_text('\n'.join(notes)+'\n',encoding='utf-8')
print('Validated configs:',len(configs),'trials:',len(rows),'strategy groups:',len(aggregate))
