"""Independent validation of exported legal decks, five-card actions and paired payback curves."""
import csv, hashlib, json, math, sys
from collections import defaultdict
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
P=Path(sys.argv[1]) if len(sys.argv)>1 else ROOT/'Validation/FixedBuildStrategies'
data=json.loads((ROOT/'nine-card-roguelike/Assets/Data/InitialRules.json').read_text(encoding='utf-8'))
legal={t['id'] for t in data['traits'] if not t.get('pending')}
configs={}
for path in (P/'configs').glob('*.json'):
    cfg=json.loads(path.read_text(encoding='utf-8-sig')); entries=cfg['loadout']['cards']
    assert len(entries)==9 and len({c['cardId'] for c in entries})==9
    assert all(1<=len(c['traits'])<=3 and all(t in legal for t in c['traits']) for c in entries)
    compact=json.dumps(cfg['loadout'],ensure_ascii=False,separators=(',',':'))
    assert hashlib.sha256(compact.encode()).hexdigest()==cfg['hash'],cfg['id']
    weapon=next(w for w in data['weapons'] if w['id']==cfg['weapon'])
    expected=set(weapon['cards']); definitions={c['id']:c for c in cfg['cards']}
    if cfg['deck']=='战意合法替换组':
        index=5 if weapon['id']=='法杖' else 7
        expected.remove(weapon['cards'][index]); expected.add('扩展_'+weapon['id']+'_战意')
        assert definitions['扩展_'+weapon['id']+'_战意']['skill']=='战意'
    assert {c['cardId'] for c in entries}==expected
    original={c['id']:c['skill'] for c in data['cards']}
    assert all(c['skill']==original[c['id']] for c in cfg['cards'] if c['id'] in original),'A build must not rewrite an owned card main skill'
    configs[cfg['id']]=cfg
rows=list(csv.DictReader((P/'runs.csv').open(encoding='utf-8-sig')))
runs={r['trial']:r for r in rows}; counts=defaultdict(int); action_amounts=defaultdict(lambda:[0,0])
for r in rows: assert r['config_sha256']==configs[r['config']]['hash']
for a in csv.DictReader((P/'actions.csv').open(encoding='utf-8-sig')):
    row=runs[a['trial']]; cfg=configs[row['config']]; cards=a['cards'].split('>')
    assert len(cards)==5 and len(set(cards))==5
    defs={c['id']:c for c in cfg['cards']}; assert all(c in defs for c in cards)
    assert defs[cards[0]]['skill']==a['skill']
    counts[a['trial']]+=1; action_amounts[a['trial']][0]+=int(a['shield_gained']); action_amounts[a['trial']][1]+=int(a['healed'])
for r in rows:
    assert counts[r['trial']]==int(r['player_actions'])
    assert action_amounts[r['trial']]==[int(r['shield_gained']),int(r['actual_heal'])]
curves=defaultdict(list)
for p in csv.DictReader((P/'timelines.csv').open(encoding='utf-8-sig')):
    curves[p['trial']].append((float(p['time']),int(p['cumulative_hp_damage'])))
for r in rows:
    curve=curves[r['trial']]; assert curve[-1][1]==int(r['hp_damage'])
    assert all(b[0]>=a[0]-1e-8 and b[1]>=a[1] for a,b in zip(curve,curve[1:]))
direct={(r['config'],r['scenario'],r['seed']):r for r in rows if r['policy']=='直接攻击'}
paired=0
for row in rows:
    if row['policy']=='直接攻击': continue
    base=direct[row['config'],row['scenario'],row['seed']]
    a,b=curves[base['trial']],curves[row['trial']]
    until=min(float(base['end_seconds']),float(row['end_seconds']))
    times=sorted({t for t,_ in a+b if t<=until+1e-8}); i=j=0; behind=False; first=continuous=-1
    for t in times:
        while i+1<len(a) and a[i+1][0]<=t+1e-8: i+=1
        while j+1<len(b) and b[j+1][0]<=t+1e-8: j+=1
        if b[j][1]<a[i][1]: behind=True; continuous=-1
        elif behind and a[i][1]>0:
            if first<0: first=t
            if continuous<0: continuous=t
    assert math.isclose(first,float(row['first_payback']),abs_tol=1e-6),row['trial']
    assert math.isclose(continuous,float(row['sustained_payback']),abs_tol=1e-6),row['trial']
    paired+=1
report=dict(configs=len(configs),trials=len(rows),actions=sum(counts.values()),paired_payback_recomputed=paired,
            checks=['9 unique cards; 1-3 implemented traits per card','original main skills unchanged; only rule-defined war replacement','configuration SHA256 matches all trials','every action uses 5 distinct owned card IDs','main skill matches actual first card','actual shield/heal totals match actions','monotonic damage timelines match final damage','payback independently recomputed over common observation window'])
(P/'output-verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=True))
