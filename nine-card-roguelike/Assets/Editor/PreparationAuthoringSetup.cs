using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace Qiling.Editor
{
    public static partial class ExpandedAuthoringSetup
    {
        const string PrepPath="Assets/Presentation/UI/PreparationPanel.prefab";
        static Font prepFont;
        [MenuItem("器灵战斗/更新扩展卡与整备入口（保留现有布局）")]
        public static void SetupPreparation()
        {
            ImportAll();var theme=AssetDatabase.LoadAssetAtPath<BattleViewConfig>("Assets/Presentation/BattleViewConfig.asset");prepFont=theme.font;
            var training=AssetDatabase.LoadAssetAtPath<TrainingConfig>("Assets/Data/TrainingConfig.asset");
            if(training.growthVersion<2){var fresh=TrainingConfig.Defaults(AssetDatabase.LoadAssetAtPath<BattleCatalog>(DemoSetup.CatalogPath));training.growth=fresh.growth;training.growthVersion=2;Object.DestroyImmediate(fresh);EditorUtility.SetDirty(training);}
            if(AssetDatabase.IsValidFolder("Assets/Data/TestBuilds")){training.testBuilds=AssetDatabase.FindAssets("t:TextAsset",new[]{"Assets/Data/TestBuilds"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p).Select(p=>AssetDatabase.LoadAssetAtPath<TextAsset>(p)).Where(a=>a!=null).ToArray();EditorUtility.SetDirty(training);}
            if(!training.baselinePreserved){var fresh=TrainingConfig.Defaults(AssetDatabase.LoadAssetAtPath<BattleCatalog>(DemoSetup.CatalogPath));training.candidates[0]=fresh.candidates[0];training.baselinePreserved=true;Object.DestroyImmediate(fresh);EditorUtility.SetDirty(training);}
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrepPath);
            if(prefab==null)
            {
                var root=R("Preparation Panel",null,0,0,1920,1080);root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);root.anchoredPosition=Vector2.zero;root.sizeDelta=new Vector2(1920,1080);
                root.gameObject.AddComponent<Image>().color=new Color(.025f,.045f,.075f,.995f);var p=root.gameObject.AddComponent<PreparationPanel>();
                p.title=T(root,"测试整备：开战后锁定",60,25,1800,60,32);
                p.weapon=D(root,"武器",60,110,270);p.stage=D(root,"强化次数",350,110,230);p.budget=D(root,"独立词条预算",600,110,470);
                p.candidates=Toggle(root,1090,110);p.encounter=D(root,"遭遇",1390,110,460);
                p.card=D(root,"九张实体卡",60,195,520);p.skill=D(root,"适用技能库",610,195,1240);
                p.details=Scroll(root,"技能与边界",60,260,1790,125);
                p.deckText=Scroll(root,"九卡与词条",60,405,870,430);p.growthText=Scroll(root,"成长逐次记录",960,405,890,430);
                p.buildName=Input(root,60,865,340);p.builds=D(root,"已保存构筑",420,865,480);
                p.save=B(root,"保存命名构筑",920,865,290);p.load=B(root,"加载到草稿",1230,865,280);p.reset=B(root,"恢复初始预组与0强化",1530,865,320);
                p.message=T(root,"配置草稿：应用前不会改变开战数据。词条预算与强化次数独立，不表示获取进度。",60,925,1780,38,19);
                p.apply=B(root,"应用保存并返回",60,985,400);p.traits=B(root,"应用后编辑词条",490,985,400);p.cancel=B(root,"返回（放弃未应用草稿）",920,985,520);
                prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,PrepPath);Object.DestroyImmediate(root.gameObject);
            }
            var editable=PrefabUtility.LoadPrefabContents(PrepPath);
            try
            {
                var background=editable.GetComponent<Image>();var color=background.color;color.a=1;background.color=color;
                foreach(var toggle in editable.GetComponentsInChildren<Toggle>(true))if(toggle.graphic!=null)toggle.graphic.color=new Color(.12f,.7f,.42f);
                foreach(var drop in editable.GetComponentsInChildren<Dropdown>(true))if(drop.transform.Find("Dropdown Arrow Hint")==null)
                {var old=drop.transform.Find("Arrow");if(old!=null)old.gameObject.SetActive(false);var hint=T(drop.transform,"▼",drop.GetComponent<RectTransform>().rect.width-32,13,24,30,18);hint.name="Dropdown Arrow Hint";hint.color=Color.black;}
                foreach(var scroll in editable.GetComponentsInChildren<ScrollRect>(true))if(scroll.verticalScrollbar==null)
                {
                    var barObject=DefaultControls.CreateScrollbar(new DefaultControls.Resources());barObject.name="Vertical Scrollbar";barObject.transform.SetParent(scroll.transform,false);var bar=barObject.GetComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
                    var rect=bar.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,1);rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(16,scroll.GetComponent<RectTransform>().rect.height);bar.GetComponent<Image>().color=new Color(.1f,.17f,.22f);bar.handleRect.GetComponent<Image>().color=new Color(.4f,.56f,.63f);scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
                }
                prefab=PrefabUtility.SaveAsPrefabAsset(editable,PrepPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(editable);}
            var selection=PrefabUtility.LoadPrefabContents("Assets/Presentation/UI/SelectionPage.prefab");
            try
            {
                var page=selection.GetComponentsInChildren<RectTransform>(true).Single(t=>t.name=="Selection");
                if(!page.GetComponentsInChildren<Button>(true).Any(b=>b.name=="整备 / 换卡 / 成长"))
                {
                    var source=page.GetComponentsInChildren<Button>(true).Single(b=>b.name=="开始战斗");var add=Object.Instantiate(source.gameObject,page);add.name="整备 / 换卡 / 成长";add.GetComponent<BattleUiElement>().bindingKey="Button#12";
                    var rect=add.GetComponent<RectTransform>();rect.anchoredPosition=new Vector2(1120,-490);rect.sizeDelta=new Vector2(355,55);var label=add.GetComponentInChildren<Text>(true);label.text=add.name;label.fontSize=23;label.rectTransform.sizeDelta=new Vector2(339,45);add.GetComponent<Button>().onClick.RemoveAllListeners();
                    PrefabUtility.SaveAsPrefabAsset(selection,"Assets/Presentation/UI/SelectionPage.prefab");
                }
            }
            finally{PrefabUtility.UnloadPrefabContents(selection);}
            var scene=EditorSceneManager.OpenScene(DemoSetup.ScenePath);var demo=Object.FindFirstObjectByType<BattleDemo>();demo.preparationTemplate=prefab.GetComponent<PreparationPanel>();demo.trainingConfig=training;
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Debug.Log("Preparation prefab, growth asset and normal scene references saved.");
        }
        static RectTransform R(string name,Transform parent,float x,float y,float w,float h)
        {var go=new GameObject(name,typeof(RectTransform));go.layer=5;var r=go.GetComponent<RectTransform>();if(parent!=null)r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;}
        static Text T(Transform parent,string value,float x,float y,float w,float h,int size=22)
        {var r=R(value,parent,x,y,w,h);var t=r.gameObject.AddComponent<Text>();t.font=prepFont;t.fontSize=size;t.color=Color.white;t.text=value;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;t.raycastTarget=false;return t;}
        static Button B(Transform parent,string text,float x,float y,float w)
        {var r=R(text,parent,x,y,w,55);r.gameObject.AddComponent<Image>().color=new Color(.15f,.27f,.36f);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();var t=T(r,text,7,8,w-14,39,22);t.alignment=TextAnchor.MiddleCenter;return b;}
        static Dropdown D(Transform parent,string title,float x,float y,float w)
        {var go=DefaultControls.CreateDropdown(new DefaultControls.Resources());go.name=title;go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,55);var drop=go.GetComponent<Dropdown>();foreach(var t in go.GetComponentsInChildren<Text>(true)){t.font=prepFont;t.fontSize=20;t.color=Color.black;}return drop;}
        static InputField Input(Transform parent,float x,float y,float w)
        {var go=DefaultControls.CreateInputField(new DefaultControls.Resources());go.name="构筑名称";go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,55);foreach(var t in go.GetComponentsInChildren<Text>(true)){t.font=prepFont;t.fontSize=22;}return go.GetComponent<InputField>();}
        static Toggle Toggle(Transform parent,float x,float y)
        {var go=DefaultControls.CreateToggle(new DefaultControls.Resources());go.name="使用阶段候选敌人";go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(280,55);var t=go.GetComponentInChildren<Text>();t.text=go.name;t.font=prepFont;t.fontSize=20;t.color=Color.white;return go.GetComponent<Toggle>();}
        static Text Scroll(Transform parent,string name,float x,float y,float w,float h)
        {
            var box=R(name,parent,x,y,w,h);box.gameObject.AddComponent<Image>().color=new Color(.06f,.1f,.15f);var scroll=box.gameObject.AddComponent<ScrollRect>();var viewport=R("Viewport",box,0,0,w,h);viewport.gameObject.AddComponent<RectMask2D>();
            var content=R("Content",viewport,0,0,w-25,h);var text=T(content,name,10,8,w-45,h-16,20);text.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(10,10,8,8);layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.scrollSensitivity=35;scroll.movementType=ScrollRect.MovementType.Clamped;return text;
        }
    }
}
