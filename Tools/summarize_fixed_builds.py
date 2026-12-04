"""Summarize paired fixed-loadout experiments, preserving wins, censoring and deck availability."""
import csv, json, statistics as st
from collections import defaultdict, Counter
from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[1]
BASE=ROOT/'Validation/FixedBuildStrategies'
P=Path(sys.argv[1]) if len(sys.argv)>1 else BASE
raw=list(csv.DictReader((P/'runs.csv').open(encoding='utf-8-sig')))
numeric='seed end_seconds horizon hp_damage calculated outgoing_shield_absorbed incoming_shield_absorbed hp_lost actual_heal shield_gained remaining_hp player_actions enemy_actions buff_casts shield_casts heal_casts criticals coverage_alive_pct first_buff_time first_payback sustained_payback multi_buff_actions heavy_defense_casts mean_attack mean_defense mean_speed'.split()
for r in raw:
    for key in numeric: r[key]=float(r[key])
mean=lambda rows,key: st.mean(r[key] for r in rows)
groups=defaultdict(list)
for r in raw: groups[(r['config'],r['scenario'],r['policy'])].append(r)
summ=[]
for key,rs in groups.items():
    wins=[r for r in rs if r['result']=='胜']; paid=[r for r in rs if r['first_payback']>=0]; sustained=[r for r in rs if r['sustained_payback']>=0]
    row={k:rs[0][k] for k in ['config','weapon','deck','build','scenario','policy']}
    row.update(n=len(rs),wins=len(wins),win_rate=len(wins)/len(rs),kill_time=mean(wins,'end_seconds') if wins else None,
               damage=mean(rs,'hp_damage'),hp_lost=mean(rs,'hp_lost'),actions=mean(rs,'player_actions'),end=mean(rs,'end_seconds'),hp=mean(rs,'remaining_hp'),
               shield=mean(rs,'shield_gained'),heal=mean(rs,'actual_heal'),defenses=mean(rs,'heavy_defense_casts'),coverage=mean(rs,'coverage_alive_pct'),buff_casts=mean(rs,'buff_casts'),
               first_payback_n=len(paid),first_payback=st.median(r['first_payback'] for r in paid) if paid else None,
               sustained_n=len(sustained),sustained_payback=st.median(r['sustained_payback'] for r in sustained) if sustained else None,
               multi_buffs=mean(rs,'multi_buff_actions'),attack=mean(rs,'mean_attack'),defense=mean(rs,'mean_defense'),speed=mean(rs,'mean_speed'))
    summ.append(row)
def save(name,rows):
    if not rows: return
    with (P/name).open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.DictWriter(f,fieldnames=rows[0].keys()); w.writeheader(); w.writerows(rows)
save('strategy-summary.csv',summ)
by_build=defaultdict(list)
for r in summ: by_build[(r['config'],r['scenario'])].append(r)
paired=[]
for _,rs in by_build.items():
    direct=next(r for r in rs if r['policy']=='直接攻击')
    for r in rs:
        if r is direct: continue
        delta={k:r[k] for k in ['config','weapon','deck','build','scenario','policy','n']}
        delta.update(direct_win_rate=direct['win_rate'],prep_win_rate=r['win_rate'],direct_kill_time=direct['kill_time'],prep_kill_time=r['kill_time'],
                     direct_damage=direct['damage'],prep_damage=r['damage'],damage_delta_pct=(r['damage']/max(1,direct['damage'])-1)*100,
                     direct_hp_lost=direct['hp_lost'],prep_hp_lost=r['hp_lost'],shield=r['shield'],heal=r['heal'],
                     first_payback_n=r['first_payback_n'],first_payback=r['first_payback'],sustained_n=r['sustained_n'],sustained_payback=r['sustained_payback'])
        paired.append(delta)
save('within-build-pairs.csv',paired)
def rank(r):
    if r['scenario'].startswith('耐久'): return (-r['damage'],-r['end'],r['hp_lost'])
    return (-r['win_rate'],r['kill_time'] if r['kill_time'] is not None else 10000,-r['damage'],r['hp_lost'])
contexts=defaultdict(list)
for r in summ: contexts[(r['weapon'],r['deck'],r['scenario'])].append(r)
best=[]
for _,rs in contexts.items():
    rs.sort(key=rank); winner=rs[0].copy()
    if winner['scenario'].startswith('耐久'): winner['co_best']=sum(abs(r['damage']-winner['damage'])<.001 for r in rs)
    else: winner['co_best']=sum(r['win_rate']==winner['win_rate'] and r['kill_time']==winner['kill_time'] for r in rs)
    best.append(winner)
save('best-tested.csv',best)
frontier=[]
for _,rs in contexts.items():
    def utility(r):
        return (r['damage'],r['end'],r['hp']) if r['scenario'].startswith('耐久') else (r['win_rate'],-(r['kill_time'] if r['kill_time'] is not None else 10000),r['hp'])
    for r in rs:
        v=utility(r)
        if not any(all(x>=y-1e-8 for x,y in zip(utility(o),v)) and any(x>y+1e-8 for x,y in zip(utility(o),v)) for o in rs): frontier.append(r)
save('pareto-tested.csv',frontier)
def fmt(v): return '—' if v is None else f'{v:.1f}'
lines=['# 固定九卡构筑：跨策略比较','','本表先在同一固定九卡配置内比较策略，再在所测构筑间择优；从不在战斗内改词条。真实遭遇先按胜率、再按胜场击杀时间排序；耐久靶按同窗口伤害排序，另列生存。表中的“最佳”仅指本次候选集合，不是全部合法构筑的全局最优。并列数按相同胜率/击杀时间或相同耐久伤害统计，不能把第一名输出顺序当成唯一优势。','','原预组与战意替换组分开列。后者按规则适用武器加入一张新的战意实体卡，替换一张指定工具卡；当前正式换卡UI尚未接入，仅在独立模拟数据中组出这套合法九卡。','','|武器|九卡组|场景|所测最佳构筑|策略|胜场/样本|胜场击杀秒均值|伤害|玩家行动|失血|护盾生成/治疗|回本数/样本；首次回本中位秒|并列数|','|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---|---:|']
for r in best:
    lines.append(f"|{r['weapon']}|{r['deck']}|{r['scenario']}|{r['build']}|{r['policy']}|{r['wins']}/{r['n']}|{fmt(r['kill_time'])}|{r['damage']:.1f}|{r['actions']:.1f}|{r['hp_lost']:.1f}|{r['shield']:.1f}/{r['heal']:.1f}|{r['first_payback_n']}/{r['n']}；{fmt(r['first_payback'])}|{r['co_best']}|")
lines+=['','## 回本口径','','按每个种子的同配置直接攻击曲线进行逐事件比较，先出现严格伤害落后，之后追平/超过才计首次回本；持续回本要求直到共同观察窗口结束不再落后。只观察两场均还在进行的时间，截止较早的胜负/窗口时点，避免双方最终都扣完同样生命而自动“回本”。未回本以−1保存，不能剔除未回本样本后当成整体回本时间。','','真实遭遇的累计扣血受敌人总生命上限限制，不能拿相同最终伤害认定策略同强；以胜率、击杀时间、行动和失血为主。配对种子相同，但出招路径不同会改变随机数消耗，暴击结果不是锁步相同。','','详细配对结果：within-build-pairs.csv；逐配置策略汇总：strategy-summary.csv；逐场：runs.csv；全部伤害曲线：timelines.csv；玩家逐行动、实际护盾/治疗与属性：actions.csv；固定卡片技能、词条和SHA256：configs/。']
(P/'跨构筑策略比较.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
# Select winners plus runners-up by deck/weapon/scenario for fresh-seed confirmation; always include the same-config direct baseline.
policies=['直接攻击','开场增益一次','主增益到期补','次增益到期补','多增益组合','意图防守','意图增益防疗','仅重击前准备']
data=json.loads((ROOT/'nine-card-roguelike/Assets/Data/InitialRules.json').read_text(encoding='utf-8'))
scenarios=[e['title'] for e in data['encounters']]+['耐久Boss30','耐久Boss180']
selection=set()
for _,rs in contexts.items():
    distinct_configs={}
    for r in sorted(rs,key=rank): distinct_configs.setdefault(r['config'],r)
    for r in list(distinct_configs.values())[:2]:
        for policy in [0,policies.index(r['policy'])]: selection.add((r['config'],scenarios.index(r['scenario']),policy))
    strongest_direct=min((r for r in rs if r['policy']=='直接攻击'),key=rank)
    selection.add((strongest_direct['config'],scenarios.index(strongest_direct['scenario']),0))
(P/'selection.json').write_text(json.dumps(dict(entries=[dict(config=c,scenario=s,policy=p) for c,s,p in sorted(selection)],seeds=[307,331,353,379,401,433,461,487,509,541,569,593,617,647,673,701]),ensure_ascii=False,indent=2),encoding='utf-8')
print('Runs',len(raw),'configs',len({r['config'] for r in raw}),'summary groups',len(summ),'confirmation selectors',len(selection))
print('Best original-deck strategies:',json.dumps(dict(Counter(r['policy'] for r in best if r['deck']=='原预组')),ensure_ascii=True))
