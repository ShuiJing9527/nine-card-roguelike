"""Publish the checked regular/low-budget recommendations and their separate action counts."""
import csv,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Validation/EnemyCalibration'
def read(p):return list(csv.DictReader(p.open(encoding='utf-8-sig')))
regular=read(OUT/'Verified/最佳已测策略.csv');low=read(OUT/'LowBudgetVerified/最佳已测策略.csv')
lookup={tuple(r[k] for k in ['variant','weapon','stage','budget','encounter','probe']):r for r in regular+low}
plan=json.loads((OUT/'recommended-plan.json').read_text(encoding='utf-8'));v={v['id']:{c['level']:c for c in v['stages']} for v in plan['variants']}
weapons=['猎弓','大剑','法杖','长矛','盾牌']
def row(variant,w,level,budget,encounter='0'):return lookup[variant,w,str(level),str(budget),encounter,'standard']
def f(r,k):return '未击杀' if r[k]=='' else f"{float(r[k]):g}"
lines=['# 成长敌人数值校准 · 2026-10-30','',
'已将推荐参数写入正常Demo使用的独立候选资产，初始遭遇、武器面板、技能与词条公式不变，追击仍每段50%。',
'主对照10,912场，另完成低预算定案1,920场，共12,832场有效定案数据。每组8个固定种子，四种策略、首遇/单Boss分别统计。先导和旧驱动探索保留在Pilot、Final、LowBudget目录，不作为最终推荐表；以Verified、LowBudgetVerified为准。',
'获取节奏未确定，因此提供两套显式预算假设，不暗定强化5次必然拥有某套词条：常规档参考15条（六张双词条、三张单词条），低预算档参考原生或少词条9条。成型27条及极限追击＋锋锐＋连锁反应单列。玩家成长点、九卡主技能和逐卡词条全战固定，奇物0。',
'', '## 推荐参数','',
'|强化|原Boss生命|常规档生命|低预算档生命|Boss速度 原→常规/低预算|前排生命 原→新|', '|---:|---:|---:|---:|---|---|']
for level in [0,5,10,15]:
    b=v['before'][level];a=v['recommended'][level];l=v['low_budget'][level]
    lines.append(f"|{level}|{b['bossHp']}|{a['bossHp']}|{l['bossHp']}|{b['bossSpeed']:g}→{a['bossSpeed']:g}/{l['bossSpeed']:g}|{b['hp']}→{a['hp']}|")
lines+=['',
'其余双攻、双防、普攻/重击系数及随从速度均未调整。红色相位物防+10/特防−10、蓝色相位相反的差异保留。完整独立属性见推荐敌人参数.csv，未采用全属性统一倍率。',
'低预算强化15生命700低于强化10的750不等于整体变弱：透明相位物防由34升42，无穿透物理有效耐久约3300→3640；特防30→36的对应有效耐久3000→3220，同时双攻和速度仍更高。该有效耐久仅为公式量级对照，不含穿透、暴击或相位变化。',
'', '## 统计口径','',
'- Boss攻击＝玩家一次完整攻击行动在真实逐段记录中触及Boss；每箭/追击段不另计行动。随从攻击另记；同次转火可同时触及两者。',
'- 准备＝数值增益/姿态安装；防守＝盾、闪避、招架、减伤等；治疗＝治疗主技能；纯状态/解控另列。带直伤的状态牌算攻击，吸血等副效果计实际治疗量但不重复计治疗行动。破缚带招架，归防守。每局互斥分类之和严格等于总行动。',
'- 下表为胜率优先、再比较自然时间的“已测最佳策略”，不是全构筑最优。所有主要推荐格均8/8获胜；前后可能选择不同策略。同策略前后.csv提供固定策略逐项比较，不能把策略切换收益全部归于怪物修改。',
'- 攻击和辅助次数只统计胜场中位数；未获胜不把死亡/超时前的出招当击杀需求。小数表示跨种子中位数，不是半个行动。各栏分别取中位数，其加总不一定等于总行动中位数，逐场原始值严格可核对。',
'- 前排优先策略下的首遇自然时间含处理随从，单Boss对照另表；自然时间不含玩家排谱及动画等待，实际等待还受clockScale影响，不能直接当人工战斗总时长。',
'', '## 常规15词条档：调整前后（首遇）','',
'强化0仍使用原生单词条预组，前后每个种子/策略的完整结果逐字段一致。',
'', '|强化|武器|Boss攻击 前→后|准备 后|防守 后|治疗 后|总行动 后|自然时间 后|Boss重击 后|胜率 前→后|', '|---:|---|---|---:|---:|---:|---:|---:|---:|---|']
details=[]
for level in [0,5,10,15]:
    for w in weapons:
        budget=0 if level==0 else 2;b=row('before',w,level,budget);a=row('recommended',w,level,budget)
        lines.append(f"|{level}|{w}|{f(b,'boss_attack')}→{f(a,'boss_attack')}|{f(a,'prepare')}|{f(a,'defend')}|{f(a,'heal')}|{f(a,'total')}|{f(a,'time')}|{f(a,'boss_heavy')}|{b['wins']}/{b['trials']}→{a['wins']}/{a['trials']}|")
        details.append(dict(tier='常规',stage=level,weapon=w,budget=budget,before_win=b['win_pct'],after_win=a['win_pct'],before_policy=b['policy'],after_policy=a['policy'],**{'before_'+k:b[k] for k in ['boss_attack','attack','prepare','defend','heal','status','utility','total','time','hp_lost','healed','shield_absorbed','boss_basic','boss_prepare','boss_heavy']},**{'after_'+k:a[k] for k in ['boss_attack','attack','prepare','defend','heal','status','utility','total','time','hp_lost','healed','shield_absorbed','boss_basic','boss_prepare','boss_heavy']}))
lines+=['','## 原生9词条低预算档（首遇）','', '|强化|武器|Boss攻击 前→后|准备 后|防守 后|治疗 后|总行动 后|自然时间 后|Boss重击 后|', '|---:|---|---|---:|---:|---:|---:|---:|---:|']
for level in [5,10,15]:
    for w in weapons:
        b=row('before',w,level,0);a=row('low_budget',w,level,0)
        lines.append(f"|{level}|{w}|{f(b,'boss_attack')}→{f(a,'boss_attack')}|{f(a,'prepare')}|{f(a,'defend')}|{f(a,'heal')}|{f(a,'total')}|{f(a,'time')}|{f(a,'boss_heavy')}|")
        details.append(dict(tier='低预算',stage=level,weapon=w,budget=0,before_win=b['win_pct'],after_win=a['win_pct'],before_policy=b['policy'],after_policy=a['policy'],**{'before_'+k:b[k] for k in ['boss_attack','attack','prepare','defend','heal','status','utility','total','time','hp_lost','healed','shield_absorbed','boss_basic','boss_prepare','boss_heavy']},**{'after_'+k:a[k] for k in ['boss_attack','attack','prepare','defend','heal','status','utility','total','time','hp_lost','healed','shield_absorbed','boss_basic','boss_prepare','boss_heavy']}))
lines+=['','## 成型与极限单列（常规敌人档）','', '|强化|武器|成型Boss攻击|极限Boss攻击|成型/极限Boss重击|', '|---:|---|---:|---:|---|']
for level in [5,10,15]:
    for w in weapons:
        a=row('recommended',w,level,3);b=row('recommended',w,level,4)
        lines.append(f"|{level}|{w}|{f(a,'boss_attack')}|{f(b,'boss_attack')}|{f(a,'boss_heavy')}/{f(b,'boss_heavy')}|")
lines+=['','## 原因判断与五武器差异','',
'1. 主要是生命过高：旧强化10的常规预算五武器Boss受攻约16～31次，强化15多达28～51次或超时，物理和特殊都受影响。先导仅降生命即显著压缩回合；正式前后对照在相同新版驱动和相同构筑下重跑。没有用单一武器倒逼全体削弱。',
'2. 频率是独立压力：仅降生命时高阶段大剑/法杖仍频繁防疗；单Boss与首遇对照又显示前排造成额外消耗。因此强化10、15降低Boss速度，强化15减少高威胁随从生命；保留其双攻、双防和系数，单次重击仍有威胁。未继续叠加降低所有伤害。',
'3. 没有确认“特殊伤害普遍异常过慢”：纯特殊法杖、同预算破魔替换、移除特防诊断均实跑。推荐档纯特殊仍可通关；移除特防当然更快，但其它物理职业在原高血候选也普遍慢，因此保留双防及相位抗性。穿透替换会牺牲追击或锋锐，不保证所有构筑都收益。逐组数据见Verified/抗性与穿透对照.csv。',
'4. 差异保留：强化5的常规档盾牌约4次、法杖约5次较快，但仍有多次Boss重击；不为强行凑6次提高生命。强化15猎弓约9次略慢；同预算穿透替换未稳定改善，不据此继续压低全体Boss。长矛速度增益让自然时间较短；大剑、法杖在低预算档防守/治疗更多，盾牌慢速但防御与护盾降低战损。完整失血、治疗和实际吸盾见汇总csv。',
'5. 推荐常规/低预算主格各五武器均有8/8获胜策略且Boss有机会进入准备与重击；成型、极限可更快，部分格无重击，按要求保留碾压价值。8个种子是回归筛查，不是精确总体胜率估计。',
'', '## 剩余异常与边界','',
'- 低预算原生大剑/法杖仍有较多防守或治疗，强化15约123～132自然时间，明显慢于长矛/猎弓。攻击次数已接近目标，没有再压成与高速武器相同；后续若要求更少决策，可单独复核低预算防守时机，不改武器数值。',
'- 常规档套原生9条在高阶段仍约9～16次Boss攻击；两档不能混用标尺。若实际获取长期停留9条，应采用低预算档，不把15条假设当获取保证。反之成型构筑进入低预算档允许更快。',
'- 测试为固定成长种子前缀、有限排谱与前排优先选目标；未穷尽跨武器所有成长歪点、多增益组合或远程越前排抢Boss策略。首遇和单Boss均保留，不能把单Boss等同于仍受随从攻击的越前排玩法。',
'- 流血等缺少明确公式的边界沿用已有提示，不在本次校准中补收益；状态策略使用已实现的中毒、灼伤和减速。',
'- 驱动修正已有高闪避重复刷新及无减益解控评分，原生大剑的部分旧失败来自测试策略，不能说全部由怪物削弱挽救。游戏逻辑和技能从未因此修改。',
'', '## 在Unity使用','',
'常规档：Assets/Data/TrainingConfig.asset；低预算档：Assets/Data/TrainingConfig_LowBudget.asset。非Play模式选中BattleDemo根节点，将Training Config引用设为要测试的资产并保存场景，再Play。整备选择强化0/5/10/15及对应词条预算，勾选“使用阶段候选敌人”，应用后开战。默认场景继续引用常规档；不勾选仍用原始遭遇。',
'候选档位不随词条选择暗中切换。加载内置构筑只恢复玩家配置，旧规则/敌人快照保留供比对，实际使用当前Training Config；以整备显示的实际敌人面板及本场导出catalogJson为准。65套内置常规快照已同步新参数，玩家九卡、逐卡词条、强化记录未变。',
'推荐参数可在两资产Candidates逐项编辑；重跑脚本与原始种子、动作、构筑在本目录。输出是实际引擎记录，不把总伤害平均拆为攻击次数。']
lines+=['','## 实际验证与复跑','',
'- Unity 6000.0.66f2，独立副本验证后同步主项目；未关闭用户的原Unity编辑器。',
'- verified-unity.xml：正式前后10,912场及分类/防守评分用例3项通过；低预算的5/10阶段取low-budget-unity.xml，15阶段取low-budget-15-unity.xml，各3项通过，合并定案1,920场。过时15阶段数据未混入LowBudgetVerified。',
'- regression-unity.xml：260项EditMode通过，含两档推荐资产、初始遭遇和50%追击不变、65套玩家构筑原样及当前敌人快照一致性检查。',
'- playmode-unity.xml：5项PlayMode通过，含正常整备换卡、保存加载、重试、读取常规新参数，以及把低预算资产接入真实整备后开战/重试实际为700生命的Boss。',
'- 主项目与验证副本的源码、两候选资产和65套快照逐文件一致；BattleCatalog.asset、InitialRules.json及战斗公式文件SHA256与本轮开始时一致，见protected-hashes.json。',
'- 在Unity Test Runner运行EnemyCalibrationTests。默认读取recommended-plan.json，写入本目录Runs/唯一时间戳；可用QILING_CALIBRATION_PLAN与QILING_CALIBRATION_OUTPUT指定计划/输出。运行python Tools/analyze_enemy_calibration.py <输出目录>生成统计。每局cards与目标顺序、seed、构筑hash以及完整配置均在导出中，可人工复现。',
'- 本轮数值校准不改美术与交互布局；已有演出继续读取真实逐段结果，未因快慢调整伤害。']
(OUT/'校准结果.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
def write(name,data):
    with (OUT/name).open('w',encoding='utf-8-sig',newline='') as f:w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
write('主要预算调整前后.csv',details)
params=[]
for variant,stages in v.items():
    for level,cfg in stages.items():params.append(dict(variant=variant,**cfg))
write('推荐敌人参数.csv',params)
print('Wrote final report,',len(details),'primary comparisons and',len(params),'stage parameter rows')
