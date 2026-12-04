"""Verify this task only renamed the confirmed counter skill in both canonical data files."""
import json, subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def head(path): return subprocess.check_output(['git','show','HEAD:'+path],cwd=ROOT).decode('utf-8')
json_path='nine-card-roguelike/Assets/Data/InitialRules.json'
before=head(json_path).replace('迎击架势','招架反击')
after=(ROOT/json_path).read_text(encoding='utf-8')
assert json.loads(before)==json.loads(after),'Unexpected numeric or rule change in snapshot'
asset_path='nine-card-roguelike/Assets/Data/BattleCatalog.asset'
old=''.join('\\u%04X'%ord(c) for c in '迎击架势');new=''.join('\\u%04X'%ord(c) for c in '招架反击')
assert head(asset_path).replace(old,new).replace('迎击架势','招架反击').splitlines()==(ROOT/asset_path).read_text(encoding='utf-8').splitlines(),'Unexpected authored asset change'
output=ROOT/'Validation/FixedBuildStrategies/no-balance-change.json'
output.write_text(json.dumps(dict(snapshot_only_counter_renamed=True,inspector_asset_only_counter_renamed=True,
                                 panels_unchanged=True,skill_strength_and_duration_unchanged=True,pursuit_fixed_half_unchanged=True),indent=2),encoding='utf-8')
print('PASS: both data files unchanged except canonical counter name')
