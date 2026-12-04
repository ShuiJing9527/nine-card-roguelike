"""Aggregate paired Unity trials without treating failed partial fights as Boss kill counts."""
import csv,json,statistics as st,sys
from pathlib import Path
from collections import defaultdict
OUT=Path(sys.argv[1]).resolve()
rows=list(csv.DictReader((OUT/'runs.csv').open(encoding='utf-8-sig')))
assert all(int(r['hp_damage'])==sum(int(r[k]) for k in ['physical_hp','special_hp','dot_hp']) for r in rows)
groups=defaultdict(list)
for r in rows:groups[tuple(r[k] for k in ('variant','weapon','stage','budget','encounter','policy','probe'))].append(r)
metrics=['attack','prepare','defend','heal','status','utility','total','boss_attack','minion_attack','time','hp_lost','healed','shield_absorbed','physical_hp','special_hp','dot_hp','boss_basic','boss_prepare','boss_heavy']
def median(rs,key):return st.median(float(r[key]) for r in rs) if rs else ''
summary=[]
for key,rs in groups.items():
    wins=[r for r in rs if r['result']=='胜'];assert all(int(r['total'])==sum(int(r[k]) for k in ['attack','prepare','defend','heal','status','utility']) for r in rs)
    a=dict(zip(('variant','weapon','stage','budget','encounter','policy','probe'),key));a.update(trials=len(rs),wins=len(wins),win_pct=len(wins)/len(rs)*100,deaths=sum(r['result']=='负' for r in rs),timeouts=sum(r['result']=='超时' for r in rs),end_time_all=median(rs,'time'))
    a.update({k:median(wins,k) for k in metrics});summary.append(a)
def write(name,data):
    with (OUT/name).open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
write('按策略汇总.csv',summary)
best=defaultdict(list)
for a in summary:best[tuple(a[k] for k in ('variant','weapon','stage','budget','encounter','probe'))].append(a)
best={k:sorted(v,key=lambda a:(-a['wins'],a['time'] if a['time']!='' else float('inf'),a['hp_lost'] if a['hp_lost']!='' else float('inf')))[0] for k,v in best.items()}
write('最佳已测策略.csv',list(best.values()))
variants=list(dict.fromkeys(r['variant'] for r in rows));weapons=['猎弓','大剑','法杖','长矛','盾牌'];budgets={0:'原生预组',1:'少词条9条',2:'中等15条（假设）',3:'成型27条',4:'极限追锋链27条'}
notes=['# 独立成长敌人校准','',f'有效试验 {len(rows)} 场。结果来自正式BattleEngine；策略间不重铸，前后构筑hash相同。',
'攻击计数为一次完整直接攻击行动，不是箭数/段数。Boss受攻攻击数只计本行动真实记录命中或判闪避/格挡的Boss目标；随从攻击另记，同次转火可同时触及双方。准备、防守、治疗、纯状态、解控互斥分类之和等于玩家总行动。带伤害状态牌算攻击；治疗副效果计实际治疗量，不再重复算治疗行动。',
'准备包括数值增益和姿态安装，钢铁意志等同时有防御收益的增益仍只记一次准备；保护盾/闪避/招架/减伤记防守。胜率使用全部种子；击杀攻击数及下面的动作/时间中位数只读取胜场，失败或超时的累计行动不是击杀需求。原始逐场csv保留失败详情。',
'校准主要同时参考原生预组和中等15词条预算（六张双词条、三张单词条）；获取节奏未定，不认定任何强化次数一定已获得该预算。少词条是压力对照；成型和极限单列，允许快杀。成长点与九卡配置沿用上一轮固定文件，奇物0。',
'测试驱动修正了“已有较高闪避仍重复刷新”以及“无减益时把解控N当成大量防守收益”的评分问题；破缚的招架有用，但清理不存在的减益不能压过护盾加招架。前后均用同一新版驱动重跑，不能将本轮before直接视为旧报告的相同策略结果。该修正未改变正式战斗逻辑。',
'策略0直接输出、1增益准备、2意图防守/适时治疗、3状态与防疗。固定有限候选排谱，不声称全局最优。胜场不足全部种子时必须结合胜率看攻击数。','']
for v in variants:
    notes += [f'## {v}：常规预算首遇','', '|强化|武器|预算|胜/种子|策略|Boss攻击|全部攻击|准备|防守|治疗|纯状态|自然时间|Boss重击|', '|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
    for level in [0,5,10,15]:
        for weapon in weapons:
            for budget in ([0] if level==0 else [0,2]):
                a=best.get((v,weapon,str(level),str(budget),'0','standard'))
                if not a:continue
                def f(k):return '未击杀' if a[k]=='' else f"{a[k]:g}"
                notes.append(f"|{level}|{weapon}|{budgets[budget]}|{a['wins']}/{a['trials']}|{a['policy']}|{f('boss_attack')}|{f('attack')}|{f('prepare')}|{f('defend')}|{f('heal')}|{f('status')}|{f('time')}|{f('boss_heavy')}|")
comparison=[]
if 'recommended' in variants:
    for level in [0,5,10,15]:
        for weapon in weapons:
            for budget in ([0] if level==0 else [0,1,2,3,4]):
                for encounter in [0,1]:
                    old=best['before',weapon,str(level),str(budget),str(encounter),'standard'];new=best['recommended',weapon,str(level),str(budget),str(encounter),'standard']
                    comparison.append(dict(stage=level,weapon=weapon,budget=budgets[budget],encounter='首遇' if encounter==0 else '单Boss',before_win=old['win_pct'],after_win=new['win_pct'],before_policy=old['policy'],after_policy=new['policy'],**{'before_'+k:old[k] for k in metrics},**{'after_'+k:new[k] for k in metrics}))
    write('调整前后.csv',comparison)
    same=[]
    lookup={tuple(a[k] for k in ['variant','weapon','stage','budget','encounter','policy','probe']):a for a in summary}
    for a in summary:
        if a['variant']!='recommended' or a['probe']!='standard':continue
        old=lookup['before',a['weapon'],a['stage'],a['budget'],a['encounter'],a['policy'],a['probe']]
        same.append(dict(stage=a['stage'],weapon=a['weapon'],budget=a['budget'],encounter=a['encounter'],policy=a['policy'],before_win=old['win_pct'],after_win=a['win_pct'],**{'before_'+k:old[k] for k in metrics},**{'after_'+k:a[k] for k in metrics}))
    write('同策略前后.csv',same)
    # Paired seeds and policies must use identical per-card skills, traits and growth.
    hashes=defaultdict(set)
    for r in rows:hashes[tuple(r[k] for k in ['weapon','stage','budget','encounter','policy','probe','seed'])].add(r['loadout_hash'])
    assert all(len(s)==1 for s in hashes.values())
    zero={}
    for r in rows:
        if r['stage']!='0':continue
        key=tuple(r[k] for k in ['weapon','budget','encounter','policy','probe','seed']);body={k:v for k,v in r.items() if k!='variant'}
        if key in zero:assert zero[key]==body,('Initial encounter changed',key)
        else:zero[key]=body
probes=[a for a in summary if a['probe']!='standard']
if probes:write('抗性与穿透对照.csv',probes)
write('全量最佳策略.csv',list(best.values()))
(OUT/'结果摘要.md').write_text('\n'.join(notes)+'\n',encoding='utf-8')
print('trials',len(rows),'strategy groups',len(summary),'best groups',len(best))
for v in variants:
    for level in [0,5,10,15]:
        rs=[a for key,a in best.items() if key[0]==v and key[2]==str(level) and key[3]==('0' if level==0 else '2') and key[4]=='0' and key[5]=='standard']
        if rs:print(v,level,[(r['weapon'],r['wins'],r['boss_attack'],r['prepare'],r['defend'],r['heal'],r['boss_heavy']) for r in rs])
