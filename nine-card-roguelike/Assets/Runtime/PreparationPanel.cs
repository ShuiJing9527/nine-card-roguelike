using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace Qiling
{
    [Serializable] public class PreparationBuildFile {public int version=2,encounter;public bool candidate;public string catalogJson,trainingJson;public DebugLoadout profile;}
    public class PreparationPanel:MonoBehaviour
    {
        public Dropdown weapon,card,skill,stage,budget,builds,encounter;
        public Toggle candidates;
        public InputField buildName;
        public Text title,details,deckText,growthText,message;
        public Button apply,cancel,traits,save,load,reset;
        BattleDemo host;DebugLoadout draft;bool binding;string[] files=Array.Empty<string>();
        public static readonly string[] Budgets={"初始原生单词条","词条少（普通单词条）","中等（6张双词条，无稀有）","成型（三词条，获取节奏假设）","极限：九卡追击＋锋锐＋连锁反应"};
        public void Bind(BattleDemo demo)
        {
            host=demo;draft=host.PreparationProfile;binding=true;
            weapon.ClearOptions();weapon.AddOptions(host.catalog.weapons.Select(w=>w.title).ToList());weapon.value=host.PreparingWeapon;
            stage.ClearOptions();stage.AddOptions(new[]{"强化0次","强化5次","强化10次","强化15次"}.ToList());stage.value=(draft.enhancements?.Count??0)/5;
            budget.ClearOptions();budget.AddOptions(Budgets.ToList());budget.value=Math.Max(0,Array.IndexOf(Budgets,draft.budget));candidates.isOn=host.CandidateEncounter;
            encounter.ClearOptions();encounter.AddOptions(host.catalog.encounters.Select(e=>e.title).ToList());encounter.SetValueWithoutNotify(host.PreparingEncounter);
            weapon.onValueChanged.RemoveAllListeners();weapon.onValueChanged.AddListener(i=>{if(binding)return;if(!host.StorePreparation(draft))return;host.SelectPreparationWeapon(i);Bind(host);});
            card.onValueChanged.RemoveAllListeners();card.onValueChanged.AddListener(_=>RefreshSkill());
            skill.onValueChanged.RemoveAllListeners();skill.onValueChanged.AddListener(_=>{if(binding)return;var pool=Pool();string id=draft.cards[card.value].cardId;string error=draft.SetSkill(host.catalog,id,pool[skill.value].id);message.text=error??"主技能已加入草稿；未改变九卡实体数量。";RefreshCards();});
            stage.onValueChanged.RemoveAllListeners();stage.onValueChanged.AddListener(i=>{if(binding)return;draft.enhancements=host.trainingConfig.Steps(draft.weaponId,i*5);RefreshText();});
            budget.onValueChanged.RemoveAllListeners();budget.onValueChanged.AddListener(i=>{if(binding)return;ApplyBudget(host.catalog,draft,i);RefreshCards();});
            candidates.onValueChanged.RemoveAllListeners();candidates.onValueChanged.AddListener(_=>{if(!binding)RefreshText();});encounter.onValueChanged.RemoveAllListeners();encounter.onValueChanged.AddListener(_=>{if(!binding)RefreshText();});
            apply.onClick.RemoveAllListeners();apply.onClick.AddListener(()=>{if(host.StorePreparation(draft)){host.SetPreparationEncounter(encounter.value);host.CandidateEncounter=candidates.isOn;host.ClosePreparation();}});
            cancel.onClick.RemoveAllListeners();cancel.onClick.AddListener(host.ClosePreparation);
            traits.onClick.RemoveAllListeners();traits.onClick.AddListener(()=>{if(host.StorePreparation(draft)){host.CandidateEncounter=candidates.isOn;host.PreparationTraits();}});
            reset.onClick.RemoveAllListeners();reset.onClick.AddListener(()=>{draft=DebugLoadout.Initial(host.catalog,draft.weaponId);stage.SetValueWithoutNotify(0);budget.SetValueWithoutNotify(0);RefreshCards();message.text="已恢复原始九卡、原生单词条、强化0次；点击应用保存。";});
            save.onClick.RemoveAllListeners();save.onClick.AddListener(Save);load.onClick.RemoveAllListeners();load.onClick.AddListener(Load);
            binding=false;RefreshFiles();RefreshCards();
        }
        SkillDef[] Pool()=>host.catalog.skills.Where(s=>s.weapons.Contains(draft.weaponId)).OrderBy(s=>s.id).ToArray();
        void RefreshCards()
        {
            int index=card.value;binding=true;card.ClearOptions();card.AddOptions(draft.cards.Select((c,i)=>$"{i+1}. {draft.Skill(host.catalog,c.cardId)} [{c.traits.Count}词条]").ToList());card.value=Math.Min(index,8);binding=false;RefreshSkill();RefreshText();
        }
        void RefreshSkill()
        {
            if(draft==null)return;binding=true;var pool=Pool();skill.ClearOptions();skill.AddOptions(pool.Select(s=>s.title+"〔"+Status(s)+"〕").ToList());skill.value=Math.Max(0,Array.FindIndex(pool,s=>s.id==draft.Skill(host.catalog,draft.cards[card.value].cardId)));binding=false;
            var selected=pool[skill.value];details.text=selected.title+" · "+(selected.match==MatchType.Offense?"攻势":selected.match==MatchType.Survival?"生存":"状态")+"\n"+selected.description+"\n"+Status(selected)+"："+SkillSupport.Limits(selected);
        }
        public static string Status(SkillDef s)=>s.effects.Any(e=>e.pending)||SkillSupport.Limits(s).Contains("待定")||SkillSupport.Limits(s).Contains("限制")?"已接入·有明确限制":"已接入";
        void RefreshText()
        {
            deckText.text="九张实体卡与词条（滚轮查看）\n\n"+string.Join("\n\n",draft.cards.Select((c,i)=>$"{i+1}. [{c.cardId}] {draft.Skill(host.catalog,c.cardId)}\n"+string.Join(" / ",c.traits.Select(id=>{var t=host.catalog.Trait(id);return t.title+"〔"+(string.IsNullOrEmpty(t.rarity)?"稀有度待配置":t.rarity)+"〕"+(t.pending?"（规则待定）":"");}))));
            var p=host.catalog.weapons.Single(w=>w.id==draft.weaponId).panel.Copy();foreach(var step in draft.enhancements)step.Apply(p);
            growthText.text=$"强化{draft.enhancements.Count}次，奇物0\n生命{p.hp} 物攻{p.attack} 特攻{p.specialAttack}\n物防{p.defense} 特防{p.specialDefense} 速度{p.speed}\n预算：{draft.budget}\n\n"+EncounterSummary()+"\n\n"+host.trainingConfig.assumptions+"\n候选敌人仅勾选后生效；本轮成长候选仅普通/彩虹史莱姆，熔岩/毒素调试仍用原面板。\n\n"+string.Join("\n",draft.enhancements.Select((s,i)=>$"{i+1}: {s.Description()}"));
            title.text="测试整备："+draft.weaponId+"（开战后锁定）";
        }
        string EncounterSummary()
        {
            var data=host.catalog;bool temporary=false;
            if(candidates.isOn){if(!host.trainingConfig.candidates.Any(c=>c.level==draft.enhancements.Count))return "当前强化次数没有候选遭遇，请关闭候选或在Inspector添加该阶段。";data=host.trainingConfig.Candidate(data,draft.enhancements.Count);temporary=true;}
            try{return "对应遭遇："+data.encounters[encounter.value].title+(candidates.isOn?"（独立候选）":"（原始）")+"\n"+string.Join("\n",data.encounters[encounter.value].enemies.Select(spawn=>{var m=data.monsters.Single(x=>x.id==spawn.monster);var p=m.panel;return $"{m.title} {(spawn.backRow?"后排":"前排")} HP{p.hp} 双攻{p.attack}/{p.specialAttack} 速度{p.speed}\n"+string.Join("；",m.phases.Select(f=>$"{f.title} 双防{f.defense}/{f.specialDefense} 系数{data.Skill(f.skill).coefficient.At(0):P0}"));}));}
            finally{if(temporary)Destroy(data);}
        }
        public static void ApplyBudget(BattleCatalog data,DebugLoadout p,int index)
        {
            if(index==0){foreach(var c in p.cards)c.traits=data.Card(c.cardId).traits.ToList();}
            else foreach(var c in p.cards)
            {
                var s=data.Skill(p.Skill(data,c.cardId));bool amount=s.effects.Any(BattleMath.IsFixed),percent=s.effects.Any(e=>e.percent&&!e.negative),stack=s.effects.Any(e=>e.stacking&&!e.negative);
                string pen=s.damageType==DamageType.Special?"破魔":"穿甲";
                var list=s.match==MatchType.Offense&&s.coefficient.At(5)>0?new[]{"追击","锋锐",pen}:s.effects.Any(e=>e.kind==EffectKind.Shield||e.kind==EffectKind.Heal)?new[]{"壁障","强化","顽强"}:s.effects.Any(e=>e.stacking&&e.negative)?new[]{"深化",s.effects.Any(e=>e.HasDuration)?"延续":"深化","连锁反应"}:new[]{stack?"深化":amount?"强化":s.effects.Any(e=>BattleMath.Amplifiable(e,s))?"增幅":"延续","延续","连锁反应"};
                c.traits=index==4?new[]{"追击","锋锐","连锁反应"}.ToList():list.Take(index==1?1:index==2?(p.cards.IndexOf(c)%3==0?1:2):3).ToList();
            }
            p.budget=Budgets[index];
        }
        string DirectoryPath=>Path.Combine(DebugFiles.Root,"Builds");
        void RefreshFiles(){Directory.CreateDirectory(DirectoryPath);files=Directory.GetFiles(DirectoryPath,"*.json").OrderBy(f=>f).Concat((host.trainingConfig.testBuilds??Array.Empty<TextAsset>()).Where(a=>a!=null).Select(a=>"builtin:"+a.name)).ToArray();builds.ClearOptions();builds.AddOptions(files.Length==0?new[]{"暂无保存构筑"}.ToList():files.Select(f=>f.StartsWith("builtin:")?"阶段测试 "+f.Substring(8):Path.GetFileNameWithoutExtension(f)).ToList());}
        void Save()
        {
            if(!host.CanPrepare)return;string error=draft.Validate(host.catalog);if(error!=null){message.text=error;return;}
            if(candidates.isOn&&!host.trainingConfig.candidates.Any(c=>c.level==draft.enhancements.Count)){message.text="此强化次数没有候选遭遇配置，请关闭候选或在Inspector添加。";return;}
            string name=string.IsNullOrWhiteSpace(buildName.text)?draft.weaponId+"_"+draft.enhancements.Count:buildName.text;
            name=new string(name.Where(c=>!Path.GetInvalidFileNameChars().Contains(c)&&c!='/'&&c!='\\').ToArray());if(string.IsNullOrWhiteSpace(name))name="构筑";
            Directory.CreateDirectory(DirectoryPath);string path=Path.Combine(DirectoryPath,name+".json");File.WriteAllText(path,JsonUtility.ToJson(new PreparationBuildFile{catalogJson=host.PreparationCatalogSnapshot(candidates.isOn,draft),trainingJson=JsonUtility.ToJson(host.trainingConfig),candidate=candidates.isOn,encounter=encounter.value,profile=draft.Copy()},true));RefreshFiles();message.text="已保存："+path;
        }
        void Load()
        {
            if(!host.CanPrepare||files.Length==0)return;
            try{string selected=files[builds.value];string json=selected.StartsWith("builtin:")?host.trainingConfig.testBuilds.Single(a=>a.name==selected.Substring(8)).text:File.ReadAllText(selected);var saved=JsonUtility.FromJson<PreparationBuildFile>(json);string error=saved?.profile?.Validate(host.catalog);if(saved?.version!=2||saved.profile==null||error!=null)throw new InvalidDataException(error??"格式不符");
                if(saved.profile.weaponId!=draft.weaponId)throw new InvalidDataException("请选择此构筑对应武器后再加载。");draft=saved.profile.Copy();candidates.isOn=saved.candidate;encounter.SetValueWithoutNotify(Mathf.Clamp(saved.encounter,0,host.catalog.encounters.Count-1));stage.SetValueWithoutNotify(draft.enhancements.Count/5);budget.SetValueWithoutNotify(Math.Max(0,Array.IndexOf(Budgets,draft.budget)));RefreshCards();message.text="已载入草稿、成长明细和遭遇选择；点击应用保存。规则/敌人快照随文件保留，实际开战使用当前可编辑规则。";}
            catch(Exception e){message.text="加载失败："+e.Message;}
        }
    }
}
