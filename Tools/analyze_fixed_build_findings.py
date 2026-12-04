"""Compare holdout winners against the best screened pure-attack baseline, including cross-build payback."""
import csv, json, statistics as st
from collections import defaultdict
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]; P=ROOT/'Validation/FixedBuildStrategies'; C=P/'confirm'
def read(path): return list(csv.DictReader(path.open(encoding='utf-8-sig')))
def num(r,key): return float(r[key])
def ranking(r):
    if r['scenario'].startswith('耐久'): return (-num(r,'damage'),-num(r,'end'))
    return (-num(r,'win_rate'),num(r,'kill_time') if r['kill_time'] else 10000,-num(r,'damage'),num(r,'hp_lost'))
screen=read(P/'strategy-summary.csv'); summary=read(C/'strategy-summary.csv'); winners=read(C/'best-tested.csv')
baseline={}
for r in screen:
    if r['policy']!='直接攻击': continue
    key=(r['weapon'],r['deck'],r['scenario'])
    if key not in baseline or ranking(r)<ranking(baseline[key]): baseline[key]=r
runs=read(C/'runs.csv'); indexed={(r['config'],r['scenario'],r['policy'],r['seed']):r for r in runs}
curves=defaultdict(list)
for r in read(C/'timelines.csv'): curves[r['trial']].append((num(r,'time'),num(r,'cumulative_hp_damage')))
def payback(a,b,include_survival=False):
    ca,cb=curves[a['trial']],curves[b['trial']]
    until=min(num(a,'end_seconds'),num(b,'end_seconds'))
    if include_survival and a['scenario'].startswith('耐久'): until=min(num(a,'horizon'),num(b,'horizon'))
    i=j=0; behind=False; first=last=-1
    for t in sorted({t for t,_ in ca+cb if t<=until+1e-8}):
        while i+1<len(ca) and ca[i+1][0]<=t+1e-8:i+=1
        while j+1<len(cb) and cb[j+1][0]<=t+1e-8:j+=1
        if cb[j][1]<ca[i][1]: behind=True;last=-1
        elif behind and ca[i][1]>0:
            if first<0:first=t
            if last<0:last=t
    return first,last
rows=[]
for winner in winners:
    base=baseline[winner['weapon'],winner['deck'],winner['scenario']]
    for r in runs:
        if (r['config'],r['scenario'],r['policy'])!=(winner['config'],winner['scenario'],winner['policy']):continue
        a=indexed[base['config'],r['scenario'],'直接攻击',r['seed']]; first,last=payback(a,r); life_first,life_last=payback(a,r,True)
        rows.append(dict(weapon=r['weapon'],deck=r['deck'],scenario=r['scenario'],winner_config=r['config'],winner_policy=r['policy'],direct_config=a['config'],seed=r['seed'],
                         winner_damage=r['hp_damage'],direct_damage=a['hp_damage'],winner_result=r['result'],direct_result=a['result'],winner_end=r['end_seconds'],direct_end=a['end_seconds'],first_cross=first,sustained_cross=last,including_survival_first=life_first,including_survival_sustained=life_last))
with (P/'cross-build-payback.csv').open('w',encoding='utf-8-sig',newline='') as f:
    writer=csv.DictWriter(f,fieldnames=rows[0].keys()); writer.writeheader(); writer.writerows(rows)
lines=['# 固定构筑补充比较：结果解读（2026-10-29）','','**本次没有削弱任何技能或词条。** 持续时间、迅攻/疾风步速度、其他基础面板和追击固定50%均保留。旧报告的“同支持构筑内提高约120%”只能证明准备在该构筑内有价值，不能证明超出其他构筑；本次不据此提出削弱数值。','','## 不同遭遇中哪些策略占优','','筛选为70套九卡×6场景×8种子×适用策略，共25,536场；随后用16个独立种子复核每场景前两种不同构筑，并加入筛选阶段最强纯直接攻击基准。复核候选的胜率/击杀时间或耐久输出排名与原筛选分开保存。以下表格取独立复核结果，所有“最佳”限定于所测候选，部分场景存在并列。','','### 原预组九卡：真实生命首次遭遇','','|武器|复核领先构筑/策略|胜率|击杀秒均值|玩家行动均值|失血均值|','|---|---|---:|---:|---:|---:|']
for r in winners:
    if r['deck']=='原预组' and r['scenario']=='首次遭遇': lines.append(f"|{r['weapon']}|{r['build']}／{r['policy']}|{r['wins']}/{r['n']}|{num(r,'kill_time'):.2f}|{num(r,'actions'):.2f}|{num(r,'hp_lost'):.2f}|")
lines+=['','现有真实生命遭遇中，多数强进攻构筑在1～2次出招内结束，增益施放机会成本往往无法追回。短战倾向直接输出；这也包括意图策略尚未触发准备、实际仍直接出招的并列方案。若同样行动数就能击杀，仍需比较失血，不能把第一名输出顺序当成直接攻击唯一最优。不能从击杀快推导防御技能无价值：Boss通常尚未进入蓝相重击便已被击杀。','','“全攻连锁”每卡固定追击＋锋锐＋连锁反应；五卡X=2/4/6/8/10，追击30段、每段50%，锋锐累计+300%增伤。这里的爆发来自合法词条组合和初始敌人生命门槛，并未提高武器基础系数。短战结果不支持先削弱三个增益。','','### 原预组九卡：180秒压力耐久靶','','|武器|复核领先构筑/策略|180秒伤害|失血|同配置首次/持续回本中位秒（人数）|相对最强进攻构筑：共存窗口持续回本|相对最强进攻构筑：含生存收益持续回本|','|---|---|---:|---:|---|---|---|']
for r in winners:
    if r['deck']!='原预组' or r['scenario']!='耐久Boss180':continue
    cross=[x for x in rows if (x['weapon'],x['deck'],x['scenario'])==(r['weapon'],r['deck'],r['scenario']) and x['sustained_cross']>=0]
    ct=f"{st.median(x['sustained_cross'] for x in cross):.1f}（{len(cross)}/{r['n']}）" if cross else f"未回本（0/{r['n']}）"
    life=[x for x in rows if (x['weapon'],x['deck'],x['scenario'])==(r['weapon'],r['deck'],r['scenario']) and x['including_survival_sustained']>=0]
    lt=f"{st.median(x['including_survival_sustained'] for x in life):.1f}（{len(life)}/{r['n']}）" if life else f"未回本（0/{r['n']}）"
    own=f"{float(r['first_payback']):.1f}/{float(r['sustained_payback']):.1f}（{r['first_payback_n']}/{r['n']}；{r['sustained_n']}/{r['n']}）" if r['first_payback'] else '不适用'
    lines.append(f"|{r['weapon']}|{r['build']}／{r['policy']}|{num(r,'damage'):.1f}|{num(r,'hp_lost'):.1f}|{own}|{ct}|{lt}|")
lines+=['','“共存窗口”在较早胜负/结束处停止；“含生存收益”仅对耐久靶延伸至相同180秒，死亡一方此后伤害保持不变，计入活得更久带来的输出。猎弓可能在共存窗口没有追回最强直接攻击，却在后续靠护盾维持存活、于等时窗口内反超；不能将这部分生存收益抹去。真实生命战斗仍不延伸胜利后的伤害曲线，避免用最终都扣完敌人生命伪造回本。']
lines+=['','长战领先策略并不统一：猎弓倾向将增益与意图防守/护盾结合；大剑可以只开场狂战、避免频繁补状态；法杖补魔力灌注；长矛用迅攻与偏暴击的攻击词条；盾牌用钢铁意志＋护盾强化＋实际护盾来源。盾牌两种分工构筑在筛选/复核中名次互换，未证明某一配法稳定唯一第一。大剑回本也非所有种子成立，不能只公布已回本样本的中位数。','','30秒靶多数仍偏直接输出；法杖轻羽术在当前行动阈值下能提前多得到一次攻击机会，所测强连锁构筑中已可在约27.8秒追回准备成本。速度收益需要观察具体行动阈值，而非只将15%/50%当成相同时间内必然多15%/50%伤害。','','## 合理组合与收益来源','','- **护盾强化**：相关组合策略真的施放坚盾等护盾技能，导出护盾生成与实际吸收；没有再用“护盾强化后永不获得护盾”的策略来判断它的强弱。短战准备多步损失大，长战可同时提供防御和碎盾资源。','- **战意＋暴击伤害**：新增合法战意实体卡替换一张工具卡，攻击牌可配破势；各策略保留同一套九卡。法杖的多增益/偏暴击组合在长靶中很有收益，长矛的额外战意收益较小，盾牌加入战意未必胜过原预组防御组合。不能把战意当成所有武器的同等收益。原预组和扩展替换组始终分开排名，未宣称扩展换卡UI已经开放。','- **敌方强意图**：除开场准备与补增益，还测试仅在公开的重击意图进入下一次自身行动前窗口时才准备，以及护盾/治疗防守策略。采用现有Boss3.0与熔岩1.8系数识别重击，没有提高敌人攻击造出防御收益。以失血、吸盾、存活和行动机会共同评价，不能只按输出排序判定防守技能强弱。','- **不同增益组合**：大剑狂战与磐石、法杖灌注与轻羽、盾牌钢铁与护盾强化、扩展组再加战意，全部实际施放并按各自时长计时；不重复叠加同名增益。','','## 迅攻架势：攻击与速度机制拆解','','以下为固定“分工强度”九卡、180秒耐久靶的8种子均值。只在研究副本中移除某个效果做机制隔离，不是合法构筑排名，也没有更改当前资产。配置不重铸，现行双收益版本仍原样保留。','','|隔离条件|伤害|总行动（含施放增益）|时间平均物攻|时间平均速度|','|---|---:|---:|---:|---:|']
mechanisms=read(P/'spear-mechanisms.csv')
for component in ['直接攻击','仅物攻_机制隔离','仅速度_机制隔离','双收益']:
    rs=[r for r in mechanisms if r['component']==component and r['scenario']=='耐久Boss180']
    lines.append('|'+component+'|'+ '|'.join(f"{st.mean(num(r,k) for r in rs):.2f}" for k in ['damage','actions','mean_attack','mean_speed'])+'|')
lines+=['','速度部分提高总行动机会，但单独加速可能被补增益占用的行动抵消；物攻提高每段、含追击的属性基数。双收益同时保留时，两种作用互相补充，仍需较长战斗追回准备成本。没有从双收益直接推出应削弱其中之一。','','## 钢铁意志：输出、护盾与治疗链','','实际引擎验证（同配置出招，包含词条，不是单段基础系数）：','','```text', (P/'indirect-links.txt').read_text(encoding='utf-8').strip(),'```','','物防提高直接改变盾击及读取物防的追击；也改变坚盾的属性基数与壁障加值；更多护盾再提高护盾治疗基数，或成为碎盾的一次性消耗资源。治疗实际值受生命缺口限制，达到上限时只能增加潜在治疗/溢出，不能记为更多实际回血。上述关系均沿用既有规则，没有新增免费资源或重复追击加值。','','## 解释边界与数据入口','','- 候选有7种构筑（含全攻穿透、连锁、双锋、暴击和3种逐卡分工），最多8种策略。排谱候选按每个主技能遍历全部70种四张支持卡组合、两种顺序，再保留强度/时长取向的候选；不是全部24种顺序的穷举，也不是全卡池/全词条全局最优证明。','- 攻击选择使用不消耗战斗随机数的公式预估；正式每段、暴击、闪避、格挡、转火、状态、资源全部由BattleEngine结算。预估不含所有控制与长期中毒价值，因此不能把排名外技能判为弱。','- 真实四遭遇使用现有生命和面板；耐久30/180秒仅将Boss生命改为1000000，玩家仍使用原生命，敌人正常行动。动画时间不计入自然战斗时间。','- 原始runs.csv记录胜负、击杀/结束时间、每个敌人击杀时间、双方行动次数、失血、实际回血、吸盾及覆盖。configs/固定每卡技能与词条；actions.csv给出实际出招；timelines.csv支持独立重算回本；output-verification.json给出独立合法性和曲线校验。','- 独立复核只复核筛选候选与最强直接攻击基准，没有重新全搜索；因此复核表中的并列数仅限复核候选。全部筛选并列结果保留在上一级表中。','','**结论：当前结果支持技能在特定构筑、长度和敌人意图下具有选择价值，未证明魔力灌注、迅攻架势或钢铁意志跨所有可用构筑持续超标。本次不提出具体削弱参数，先保留现行数值。**']
lines=[line.replace('70套九卡×6场景×8种子×适用策略，共25,536场',f"{len({r['config'] for r in screen})}套九卡×6场景×8种子×适用策略，共{sum(int(r['n']) for r in screen):,}场")
       .replace('候选有7种构筑','候选有8种构筑').replace('和3种逐卡分工','和4种逐卡分工') for line in lines]
lines=[line.replace('30秒靶多数仍偏直接输出；法杖轻羽术在当前行动阈值下能提前多得到一次攻击机会，所测强连锁构筑中已可在约27.8秒追回准备成本。速度收益需要观察具体行动阈值，而非只将15%/50%当成相同时间内必然多15%/50%伤害。',
       '30秒靶多数仍偏直接输出。法杖全攻连锁组是一个阈值例外：直接攻击在16.7秒出招一次；轻羽术在16.7秒准备、27.8秒攻击，仍只有一次攻击，并非凭空多射一次。Boss在20秒后换相，直接方案选择附魔杖击，轻羽方案在新双防下选择魔力飞弹，因攻击属性与目标防御不同而在约27.8秒回本。该差异来自行动时点、Boss相位和主技能选择，不能只按速度百分比解释为线性增伤。') for line in lines]
table=['## 同一字段适配构筑：重击前的输出与防御取舍','','以下为筛选阶段8种子、180秒压力靶；同一武器每列使用同一固定“分工字段适配”九卡，没有为防守换词条。未对不同武器的数字强行拉平。','','|武器|直接攻击：伤害/失血|持续主增益：伤害/失血|意图防守：伤害/失血|仅重击前准备：伤害/失血|意图防守的重击前防守次数均值|','|---|---:|---:|---:|---:|---:|']
for weapon in ['猎弓','大剑','法杖','长矛','盾牌']:
    rs={r['policy']:r for r in screen if r['weapon']==weapon and r['deck']=='原预组' and r['scenario']=='耐久Boss180' and r['build']=='分工字段适配'}
    fields=[weapon]+[f"{num(rs[p],'damage'):.1f}/{num(rs[p],'hp_lost'):.1f}" for p in ['直接攻击','主增益到期补','意图防守','仅重击前准备']]+[f"{num(rs['意图防守'],'defenses'):.1f}"]
    table.append('|'+ '|'.join(fields)+'|')
table+=['','护盾、格挡与治疗会占用行动；减少失血并不保证同时间伤害更高。长矛没有护盾生成时使用其真实远程招架，对应公开的远程重击；不以缺少护盾来源而将防守候选跳过。全量生存/输出非支配候选另见pareto-tested.csv（同武器/九卡组/场景，耐久比较伤害、存活时长、剩余生命；真实遭遇比较胜率、击杀时间、剩余生命）。','']
lines[lines.index('## 迅攻架势：攻击与速度机制拆解'):lines.index('## 迅攻架势：攻击与速度机制拆解')]=table
# Do not keep an old anecdote about a rank flip if the expanded candidate set changes the observed winner.
initial_shield=min((r for r in screen if r['weapon']=='盾牌' and r['deck']=='原预组' and r['scenario']=='耐久Boss180'),key=ranking)
holdout_shield=next(r for r in winners if r['weapon']=='盾牌' and r['deck']=='原预组' and r['scenario']=='耐久Boss180')
if initial_shield['config']==holdout_shield['config']:
    lines=[line.replace('盾牌两种分工构筑在筛选/复核中名次互换，未证明某一配法稳定唯一第一。','盾牌的防御与资源组合在长战有优势，但本次有限候选和种子仍不能证明某一配法全局唯一最优。') for line in lines]
(P/'结果解读.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print('Cross-build paired comparisons:',len(rows))
