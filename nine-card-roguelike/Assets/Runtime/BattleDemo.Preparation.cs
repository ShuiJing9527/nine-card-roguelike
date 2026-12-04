using UnityEngine;
namespace Qiling
{
    public partial class BattleDemo
    {
        [Header("正式整备入口与独立成长配置")]
        public PreparationPanel preparationTemplate;
        public TrainingConfig trainingConfig;
        PreparationPanel preparationView;
        BattleCatalog trainingBattleData;
        public bool CanPrepare=>battle==null;
        public int PreparingWeapon=>selectedWeapon;
        public int PreparingEncounter=>selectedEncounter;
        public void SetPreparationEncounter(int index){if(CanPrepare){selectedEncounter=index;SaveProfiles();}}
        public string PreparationCatalogSnapshot(bool candidate,DebugLoadout profile){if(!candidate)return JsonUtility.ToJson(catalog);var data=trainingConfig.Candidate(catalog,profile.enhancements.Count);string json=JsonUtility.ToJson(data);Destroy(data);return json;}
        public DebugLoadout PreparationProfile=>CurrentProfile.Copy();
        public bool CandidateEncounter{get=>debugSession.useCandidateEncounters;set{if(CanPrepare){debugSession.useCandidateEncounters=value;SaveProfiles();}}}
        public void OpenPreparation()
        {
            if(!CanPrepare){message="战斗中不能整备，请返回选择界面。";return;}
            if(preparationTemplate==null||trainingConfig==null){message="整备资源未配置，请检查场景Preparation Template与Training Config引用。";return;}
            HideHover();preparationView=Instantiate(preparationTemplate,root);preparationView.transform.SetAsLastSibling();preparationView.Bind(this);
        }
        public bool StorePreparation(DebugLoadout draft)
        {
            if(!CanPrepare)return false;string error=draft.Validate(catalog);if(error!=null){message=error;return false;}debugSession.Save(draft);return SaveProfiles();
        }
        public void SelectPreparationWeapon(int index){if(CanPrepare){selectedWeapon=index;SaveProfiles();}}
        public void ClosePreparation(){if(preparationView!=null)DisposeView(preparationView.gameObject);preparationView=null;ShowSelection();}
        public void PreparationTraits(){ClosePreparation();OpenTraitEditor();}
    }
}
