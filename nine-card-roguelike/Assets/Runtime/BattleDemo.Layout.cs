using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Qiling
{
    public partial class BattleDemo
    {
        sealed class UnitView
        {
            public RectTransform body, below, above, avatar;
            public Image hp;
            public Image portrait;
            public Text name, life, state, intent, progress;
            public RectTransform statusIcons;
            public GameObject selected;
            public Outline targetOutline;
        }
        readonly List<UnitView> unitViews = new List<UnitView>();
        readonly List<HandCardInteraction> handInteractions = new List<HandCardInteraction>();
        readonly List<RectTransform> slotRoots = new List<RectTransform>();
        readonly List<Text> cardKinds = new List<Text>(), cardTraits = new List<Text>();
        readonly Dictionary<Graphic, Color> battlePanelColors = new Dictionary<Graphic, Color>();
        readonly Dictionary<RectTransform, Vector2> bookPanelPositions = new Dictionary<RectTransform, Vector2>();
        Image paperConfirmImage;
        Sprite originalConfirmSprite;
        bool UsesPaperCards => Storybook?.paperCards == true && catalog.weapons[selectedWeapon].id == "猎弓";
        GameObject hoverPanel, settingsPanel, previewPanel;
        Text hoverText, settingsSummary, sequenceHeading;
        Button confirmButton;
        Func<string> hoverContent;
        Func<bool> hoverValid;
        Behaviour hoverOwner;
        int hoverGeneration;
        bool hoverInside, showSettings, showPreview, battlePaused;
        float hideHoverAt;
        const float RailStart = 390, RailLength = 1030;

        RectTransform CenterBox(Transform parent, string title, float width, float height, Color color)
        {
            var rt = Box(parent, title, 0, 0, width, height, color);
            if (!Fresh(rt)) return rt;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = Vector2.zero; return rt;
        }
        RectTransform ModalShade(string title)
        {
            HideHover();
            var page = uiPage.GetComponent<RectTransform>();
            return CreateAuthoredModal(page, title);
        }
        static void Decorative(Transform parent)
        {
            foreach (var graphic in parent.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
        }
        void Border(Transform parent, float width, float height, Color color, float thickness = 2, bool visible = true)
        {
            BorderEdge(parent, "Border Top", 0, 0, width, thickness, color, visible);
            BorderEdge(parent, "Border Bottom", 0, height - thickness, width, thickness, color, visible);
            BorderEdge(parent, "Border Left", 0, 0, thickness, height, color, visible);
            BorderEdge(parent, "Border Right", width - thickness, 0, thickness, height, color, visible);
        }
        void BorderEdge(Transform parent, string name, float x, float y, float width, float height, Color color, bool visible)
        {
            var edge = Box(parent, name, x, y, width, height, color);
            edge.GetComponent<Image>().raycastTarget = false;
            edge.gameObject.SetActive(visible);
        }
        void BuildBattlePage()
        {
            NewPage(1920, 1080); var page = uiPage.transform;
            unitViews.Clear(); unitLabels.Clear(); unitBars.Clear(); targetButtons.Clear(); cardButtons.Clear(); cardLabels.Clear(); slotLabels.Clear(); slotRoots.Clear(); cardKinds.Clear(); cardTraits.Clear(); handInteractions.Clear();
            detailText = previewText = null; showSettings = showPreview = battlePaused = false;
            var header = Box(page, "Battle Header", 0, 0, 1920, 142, new Color(.055f, .06f, .047f, .96f));
            var title = Label(page, UsesFirstEncounterBackdrop ? "秩序之地" : "器灵战斗", 28, 17, 285, 50, 36, gold);
            var subtitle = Label(page, catalog.encounters[selectedEncounter].title, 30, 80, 285, 32, 22, muted);
            var railTitle = Label(page, "公共行动轴", 355, 11, 220, 29, 21, gold);
            var rail = Box(page, "Shared Action Rail", RailStart, 76, RailLength, 4, gold); rail.GetComponent<Image>().raycastTarget = false;
            for (int i = 0; i <= 4; i++)
            {
                var tick = Box(page, "Progress Tick", RailStart + RailLength * i / 4, 69, 2, 18, muted);
                tick.GetComponent<Image>().raycastTarget = false;
                var label = Label(page, i == 4 ? "100% 行动" : (i * 25) + "%", RailStart - 18 + RailLength * i / 4, 110, 130, 28, 18, muted);
                tick.gameObject.SetActive(!UsesDaylight);
                label.gameObject.SetActive(!UsesDaylight);
            }
            var controlTint = new Color(.15f, .17f, .155f);
            var reforge = Button(page, "自由重铸（锁定）", 1515, 25, 180, 54, OpenTraitEditor, new Color(.23f, .2f, .31f), 22);
            var settings = Button(page, "设置", 1708, 25, 102, 54, OpenSettings, null, 22);
            ApplyBattlePanelColor(reforge.image, controlTint);
            ApplyBattlePanelColor(settings.image, controlTint);
            var pause = Button(page, "暂停", 1822, 25, 76, 54, () => { battlePaused = !battlePaused; dirty = true; }, null, 19);
            ApplyBattlePanelColor(pause.image, controlTint);
            pause.gameObject.name = "Pause Battle";
            if (UsesDaylight) StyleDaylightHeader(header, title, subtitle, railTitle, rail, reforge, settings, pause);

            for (int i = 0; i < battle.Units.Count; i++) BuildUnitView(i);

            var handBackdrop = Box(page, "Hand Backdrop", 0, 816, 1920, 264, new Color(.047f, .049f, .039f, .92f));
            if (UsesDaylight) ApplyBattlePanelColor(handBackdrop.GetComponent<Image>(), Color.clear);
            turnLabel = Label(page, "", 470, 615, 980, 38, 27, gold); if (Fresh(turnLabel.transform)) turnLabel.alignment = TextAnchor.MiddleCenter;
            phaseLabel = Label(page, "", 490, 651, 940, 30, 19, muted); if (Fresh(phaseLabel.transform)) phaseLabel.alignment = TextAnchor.MiddleCenter;
            if (Storybook?.paperCards == true)
            {
                MoveBookLabel(turnLabel.rectTransform, 638);
                MoveBookLabel(phaseLabel.rectTransform, 665);
            }
            sequenceHeading = Label(page, "排谱", 330, 709, 100, 37, 25, gold);
            if (UsesDaylight) StyleDaylightSequenceHeading();
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                var slot = Box(page, "Slot " + i, 450 + i * 202, 690, 190, 120, Color.clear); slotRoots.Add(slot);
                Border(slot, 190, 120, i == 0 ? new Color(.84f, .68f, .42f, .62f) : new Color(.72f, .72f, .64f, .4f));
                slot.GetComponent<Image>().raycastTarget = true;
                slotLabels.Add(Label(slot, "", 10, 8, 170, 68, 20, i == 0 ? gold : ink));
                Button(slot, "←", 8, 84, 39, 28, () => { }, null, 17);
                Button(slot, "移除", 53, 84, 84, 28, () => { }, null, 17);
                Button(slot, "→", 143, 84, 39, 28, () => { }, null, 17);
                BindSlotHover(slot.gameObject.GetOrAdd<BattleHover>(), index, 460 + index * 165, 278);
                if (UsesDaylight) StyleDaylightSlot(slot, slotLabels[index], index);
            }
            BuildFanHand(page);
            var logButton = Button(page, "查看完整战斗日志", 22, 1004, 195, 50, ShowLog, null, 19);
            var previewButton = Button(page, "出招预览", 1680, 864, 215, 48, OpenPreview, null, 22);
            ApplyBattlePanelColor(logButton.image, controlTint);
            ApplyBattlePanelColor(previewButton.image, controlTint);
            confirmButton = Button(page, "确认出招", 1665, 928, 235, 70, Confirm, new Color(.32f, .39f, .22f), 29);
            ApplyBattlePanelColor(confirmButton.image, new Color(.2f, .255f, .212f));
            if (Storybook?.confirmPlate != null)
            {
                paperConfirmImage = confirmButton.image;
                originalConfirmSprite = paperConfirmImage.sprite;
                paperConfirmImage.sprite = Storybook.confirmPlate;
                paperConfirmImage.color = Color.white;
                ApplyBattlePanelColor(confirmButton.GetComponentInChildren<Text>(), new Color(.12f,.075f,.036f));
            }
            var clearButton = Button(page, "清空", 1700, 1012, 165, 43, ClearComposition, null, 22);
            ApplyBattlePanelColor(clearButton.image, controlTint);
            notice = Label(page, "", 260, 1055, 1355, 25, 17, gold); if (Fresh(notice.transform)) notice.alignment = TextAnchor.MiddleCenter;
            if (UsesDaylight) StyleDaylightControls(logButton, previewButton, clearButton);
            CreateHoverPanel(page);
            renderedSequence = null; Refresh();
        }
        void ApplyBattlePanelColor(Graphic graphic, Color color)
        {
            if (Storybook?.mutedPanels != true || graphic == null) return;
            battlePanelColors.TryAdd(graphic, graphic.color);
            graphic.color = color;
        }
        void RestoreBattlePanelColors()
        {
            RestoreDaylightLayout();
            foreach (var pair in battlePanelColors)
                if (pair.Key != null) pair.Key.color = pair.Value;
            battlePanelColors.Clear();
            foreach (var pair in bookPanelPositions)
                if (pair.Key != null) pair.Key.anchoredPosition = pair.Value;
            bookPanelPositions.Clear();
            if (paperConfirmImage != null) paperConfirmImage.sprite = originalConfirmSprite;
            paperConfirmImage = null;
            originalConfirmSprite = null;
        }
        void MoveBookLabel(RectTransform label, float top)
        {
            var position = label.anchoredPosition;
            bookPanelPositions[label] = position;
            label.anchoredPosition = new Vector2(position.x, -top);
        }
        bool sequenceLocked;
        int committedSerial = -1;
        string[] renderedSequence;
        public bool SequenceLocked => sequenceLocked;
        // The hand is a projection of the original nine IDs, never a second mutable card collection.
        public IReadOnlyList<string> CurrentHand => catalog.weapons[selectedWeapon].cards.Where(id => !sequence.Contains(id)).ToList().AsReadOnly();
        bool CanEditComposition
        {
            get { SyncCompositionTurn(); return battle != null && !OpeningBook && !battlePaused && !sequenceLocked && !PresentationBusy && !battle.Finished && battle.Active == battle.Player; }
        }
        void BeforeCardMove()
        {
            renderedSequence = null; InvalidateHoverBindings();
            foreach (var hand in handInteractions) hand.CancelInteraction();
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
        void CompositionChanged()
        {
            ChooseDefaultTarget(); RememberComposition(); message = ""; dirty = true; RefreshCardZones();
        }
        void SyncCompositionTurn()
        {
            // Only a new normal player action unlocks the committed composition. Reactions do not start turns.
            if (!sequenceLocked || battle == null || PresentationBusy || battle.Active != battle.Player || battle.ActionSerial == committedSerial) return;
            BeforeCardMove(); sequence.Clear(); sequenceLocked = false; CompositionChanged();
        }
        void RefreshCardZones()
        {
            if (handInteractions.Count != 9 || renderedSequence != null && renderedSequence.SequenceEqual(sequence)) return;
            BeforeCardMove(); renderedSequence = sequence.ToArray();
            var visible = handInteractions.Where(h => !sequence.Contains(h.CardId)).ToList();
            Vector2 center = handInteractions[4].AuthoredPosition;
            center.x = handInteractions.Average(h => h.AuthoredPosition.x);
            float spacing = (handInteractions[8].AuthoredPosition.x - handInteractions[0].AuthoredPosition.x) / 8;
            float rise = (center.y - (handInteractions[0].AuthoredPosition.y + handInteractions[8].AuthoredPosition.y) / 2) / 4;
            float angleStep = Mathf.DeltaAngle(handInteractions[8].AuthoredAngle, handInteractions[0].AuthoredAngle) / 8;
            int generation = hoverGeneration; var run = battle;
            foreach (var hand in handInteractions)
            {
                bool inHand = !sequence.Contains(hand.CardId);
                hand.face.gameObject.SetActive(inHand); hand.gameObject.SetActive(inHand);
                var button = hand.GetComponent<Button>(); button.onClick.RemoveAllListeners();
                if (!inHand) continue;
                int order = visible.IndexOf(hand); float offset = order - (visible.Count - 1) * .5f;
                float edge = hand.face.rect.width * .5f + 20;
                hand.Arrange(visible.Count == 9 ? hand.AuthoredPosition : center + new Vector2(offset * spacing, -Mathf.Abs(offset) * rise),
                    visible.Count == 9 ? hand.AuthoredAngle : -offset * angleStep, order,
                    visible.Count == 9 && !UsesDaylight ? hand.AuthoredBandMin : order == 0 ? -edge : -spacing * .5f,
                    visible.Count == 9 && !UsesDaylight ? hand.AuthoredBandMax : order == visible.Count - 1 ? edge : spacing * .5f);
                string cardId = hand.CardId;
                button.onClick.AddListener(() => { if (HoverScopeValid(hand, generation, run)) AddCard(cardId); });
                BindHandHover(hand, cardId, catalog.weapons[selectedWeapon].id, Mathf.Clamp(hand.face.anchoredPosition.x - 230, 28, 1410), 360);
            }
            for (int i = 0; i < slotRoots.Count; i++)
            {
                int slotIndex = i; string cardId = i < sequence.Count ? sequence[i] : null; var slot = slotRoots[i];
                BindSlotHover(slot.GetComponent<BattleHover>(), i, 460 + i * 165, 278);
                foreach (var button in slot.GetComponentsInChildren<Button>(true))
                {
                    string title = button.GetComponentInChildren<Text>(true).text;
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() =>
                    {
                        if (!HoverScopeValid(slot.GetComponent<BattleHover>(), generation, run) || cardId == null || slotIndex >= sequence.Count || sequence[slotIndex] != cardId) return;
                        if (title == "移除") RemoveCard(cardId); else MoveCard(cardId, title == "←" ? -1 : 1);
                    });
                }
            }
            for (int i = 0; i < unitViews.Count; i++)
            {
                var unit = battle.Units[i]; var view = unitViews[i];
                BindUnitHover(view.below.GetComponent<BattleHover>(), unit, unit.player ? 60 : 1380, 220);
                BindUnitHover(view.avatar.GetComponent<BattleHover>(), unit, 720, 165);
            }
            BindPopupHover();
        }
        void ClearComposition()
        {
            if (!CanEditComposition) return;
            BeforeCardMove(); sequence.Clear(); CompositionChanged();
        }
        void BuildUnitView(int index)
        {
            var page = uiPage.transform; var unit = battle.Units[index]; int id = index;
            var view = new UnitView(); unitViews.Add(view);
            view.body = Box(page, "Unit " + index, 0, 0, 240, 225);
            var select = Button(view.body, "选择", 0, 0, 240, 225, () => { if(!CanEditComposition) return; targetId = battle.Units[id].id; RememberComposition(); message = ""; dirty = true; }, new Color(.3f, .52f, .65f, .015f), 1);
            select.GetComponentInChildren<Text>().enabled = false; targetButtons.Add(select);
            var frame = Box(view.body, "Selected Target", 0, 0, 240, 225); Border(frame, 240, 225, gold, 2); Decorative(frame); view.selected = frame.gameObject;
            view.below = Box(page, "Unit Info " + index, 0, 0, 320, 126, new Color(.025f, .045f, .075f, .86f));
            view.targetOutline = view.below.GetComponent<Outline>();
            if (Storybook?.paperCards == true)
            {
                view.targetOutline = view.below.gameObject.GetOrAdd<Outline>();
                view.targetOutline.effectColor = new Color(.99f,.72f,.36f,.90f);
                view.targetOutline.effectDistance = new Vector2(2,-2);
            }
            if (view.targetOutline != null) view.targetOutline.enabled = false;
            view.name = Label(view.below, "", 8, 3, 304, 30, 22); if (Fresh(view.name.transform)) view.name.alignment = TextAnchor.MiddleCenter;
            var health = Box(view.below,"Health Bar",10,37,300,26);
            var track = Box(health, "Life Track", 0, 0, 300, 22, new Color(.2f, .11f, .12f));
            ApplyBattlePanelColor(track.GetComponent<Image>(), new Color(.18f, .14f, .125f));
            view.hp = Box(health, "Life Fill", 0, 0, 300, 22, new Color(.19f, .66f, .4f)).GetComponent<Image>();
            bool paper = Storybook?.paperCards == true;
            ApplyBattlePanelColor(view.hp, paper ? new Color(.58f,.19f,.12f) : new Color(.31f,.43f,.33f));
            if (paper) ApplyBattlePanelColor(view.below.GetComponent<Image>(), new Color(.18f,.126f,.077f,.55f));
            view.life = Label(health, "", 0, -2, 300, 26, 20); if (Fresh(view.life.transform)) view.life.alignment = TextAnchor.MiddleCenter;
            view.state = Label(view.below, "", 10, 65, 300, 56, 18, muted); if (Fresh(view.state.transform)) view.state.alignment = TextAnchor.UpperCenter;
            view.statusIcons=Box(view.below,"Status Icons",6,128,310,28);
            Decorative(view.below);
            // The info panel remains a hover target; no invisible rectangle blocks selecting the unit.
            view.below.GetComponent<Image>().raycastTarget = true;
            BindUnitHover(view.below.gameObject.GetOrAdd<BattleHover>(), unit, unit.player ? 60 : 1380, 220);
            view.above = Box(page, "Intent " + index, 0, 0, 320, 66, new Color(.025f, .045f, .075f, .87f));
            if (paper) ApplyBattlePanelColor(view.above.GetComponent<Image>(), new Color(.13f,.086f,.052f,.74f));
            view.intent = Label(view.above, "", 10, 6, 300, 58, 20, unit.player ? blue : gold); if (Fresh(view.intent.transform)) view.intent.alignment = TextAnchor.MiddleCenter; Decorative(view.above);
            view.avatar = Box(page, "Action Avatar " + index, 0, 0, 44, 44);
            var portrait = unit.player ? catalog.weapons[selectedWeapon].portrait : catalog.monsters.Find(m => m.id == unit.monsterId).portrait;
            string presentationId = unit.player ? catalog.weapons[selectedWeapon].id : unit.monsterId;
            var encounterPortrait = Storybook?.UnitPortrait(presentationId);
            portrait = UsesDaylight && (presentationId is "猎弓" or "普通史莱姆" or "彩虹史莱姆")
                ? encounterPortrait : encounterPortrait ?? portrait;
            var picture = Box(view.avatar,"Portrait",0,0,44,44).gameObject.GetOrAdd<Image>();
            view.portrait = picture;
            picture.sprite = portrait; picture.preserveAspect = true; picture.enabled = portrait != null;
            var fallback = view.avatar.gameObject.GetOrAdd<BattlePortrait>(); fallback.color = UnitColor(unit); fallback.enabled = !picture.enabled;

            var mark = Label(view.avatar, unit.player ? catalog.weapons[selectedWeapon].title.Last().ToString() : unit.title.Substring(0, 1), 0, 0, 44, 44, 21); if (Fresh(mark.transform)) mark.alignment = TextAnchor.MiddleCenter;
            mark.enabled = !picture.enabled;
            view.progress = Label(view.avatar, "", -28, -22, 110, 22, 15); if (Fresh(view.progress.transform)) view.progress.alignment = TextAnchor.MiddleCenter;
            BindUnitHover(view.avatar.gameObject.GetOrAdd<BattleHover>(), unit, 720, 165);
            if (UsesDaylight) StyleDaylightUnit(view, health, track, picture, unit.player);
        }
        Color UnitColor(Combatant u) => viewConfig != null && viewConfig.units.Exists(v=>v.id==(u.player?u.title:u.monsterId)) ? viewConfig.units.Find(v=>v.id==(u.player?u.title:u.monsterId)).color : u.player ? blue : u.monsterId == "彩虹史莱姆" ? new Color(.67f, .48f, .85f) : u.monsterId == "熔岩史莱姆" ? new Color(.88f, .36f, .18f) : new Color(.3f, .72f, .48f);
        void BuildFanHand(Transform page)
        {
            var faces = Box(page, "Hand Faces", 0, 0, 1920, 1080);
            var hits = Box(page, "Hand Hit Regions", 0, 0, 1920, 1080);
            var weapon = catalog.weapons[selectedWeapon];
            var storybook = weapon.id == "猎弓" ? Storybook : null;
            for (int i = 0; i < 9; i++)
            {
                int index = i; var card = CurrentCard(weapon.cards[i]); var skill = catalog.Skill(card.skill);
                float x = 310 + i * 155, y = 945 + Mathf.Abs(i - 4) * 3, angle = (4 - i) * 2;
                var face = Box(faces, "Card Face " + i, x, y, 170, 220, new Color(.065f, .12f, .18f));
                if (Fresh(face)) face.pivot = new Vector2(.5f, .5f);
                var original = catalog.Card(card.id);
                var backing = face.GetComponent<Image>();
                backing.sprite = storybook?.cardFrame ?? original.frame ?? viewConfig?.cardFrame ?? backing.sprite;
                Border(face, 170, 220, TypeColor(card.match), visible: backing.sprite == null);
                var title = CardFaceLabel(face, 10, 136, 150, 24, 20, 13, ink); cardLabels.Add(title);
                var kind = Label(face, "", 10, 161, 150, 18, 15, TypeColor(card.match)); if (Fresh(kind.transform)) kind.alignment = TextAnchor.MiddleCenter; cardKinds.Add(kind);
                var icon = Box(face, "Replaceable Skill Icon", 16, 16, 138, 107).gameObject.GetOrAdd<Image>();
                var art = card.skill == original.skill && original.art != null ? original.art : skill.icon;
                if (storybook == null) icon.sprite = art ?? viewConfig?.FallbackCardArt(card.match);
                else if (card.skill != original.skill && skill.icon != null) icon.sprite = skill.icon;
                else icon.sprite = storybook.cardIllustrations?.Find(entry => entry.id == skill.id)?.icon
                        ?? (skill.id == "连射" ? storybook.rapidVolley : skill.icon);
                icon.preserveAspect = true; icon.enabled = icon.sprite != null;
                var placeholder = Box(face, "Placeholder Art", 16, 16, 138, 107, new Color(.13f, .22f, .3f)); placeholder.gameObject.SetActive(storybook == null && !icon.enabled);
                var glyph = Label(placeholder, skill.title.Substring(0, 1), 1, 2, 136, 103, 40, TypeColor(card.match)); if (Fresh(glyph.transform)) glyph.alignment = TextAnchor.MiddleCenter;
                var traits = CardFaceLabel(face, 11, 181, 148, 29, 14, 11, muted); cardTraits.Add(traits);
                if (UsesPaperCards)
                {
                    ApplyBattlePanelColor(title, new Color(.14f,.08f,.04f));
                    ApplyBattlePanelColor(traits, new Color(.23f,.135f,.066f));
                }
                Decorative(face);
                var hit = Box(hits, "Hand Card " + i, x, y, i == 0 || i == 8 ? 210 : 155, 380, Color.clear); if (Fresh(hit)) hit.pivot = new Vector2(.5f, .5f);
                var button = hit.gameObject.GetOrAdd<Button>(); button.onClick.RemoveAllListeners(); button.targetGraphic = hit.GetComponent<Image>(); button.transition = Selectable.Transition.None;
                var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
                cardButtons.Add(button);
                var interaction = hit.gameObject.GetOrAdd<HandCardInteraction>(); interaction.face = face; interaction.index = i; interaction.config = viewConfig; interaction.angle = Fresh(face) ? angle : face.localEulerAngles.z;
                if (Fresh(hit)) { if (i == 0) interaction.bandMin = -105; if (i == 8) interaction.bandMax = 105; }
                interaction.CardId = card.id;
                interaction.Initialize();
                if (UsesDaylight) StyleDaylightCard(face, hit, title, kind, icon, traits, interaction, i);
                handInteractions.Add(interaction);
                BindHandHover(interaction, card.id, weapon.id, Mathf.Clamp(x - 230, 28, 1410), 360);
            }
        }
        Text CardFaceLabel(Transform face, int x, int y, int width, int height, int size, int minimumSize, Color color)
        {
            var label = Label(face, "", x, y, width, height, size, color);
            if (Fresh(label.transform))
            {
                label.alignment = TextAnchor.MiddleCenter;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = minimumSize;
                label.resizeTextMaxSize = size;
            }
            return label;
        }
        Color TypeColor(MatchType type) => viewConfig != null && viewConfig.types.Exists(t=>t.id == type.ToString()) ? viewConfig.types.Find(t=>t.id == type.ToString()).color : type == MatchType.Offense ? gold : type == MatchType.Survival ? new Color(.31f, .79f, .72f) : new Color(.74f, .52f, .95f);
        string CardDescription(string id)
        {
            var c = CurrentCard(id); var s = catalog.Skill(c.skill);
            int slot = sequence.IndexOf(id);
            string role = slot == 0 ? "本次1号位：执行此主技能，自身词条也参与。" : slot > 0 ? $"本次{slot + 1}号位：仅贡献词条，下面的卡面主技能不施放。" : "尚未排入，本次不参与结算。";
            string validity = slot >= 0 ? string.Join("\n", battle.Plan(battle.Player, sequence).traitHints.Where(h => h.StartsWith((slot + 1) + "号位"))) : "";
            return $"{s.title}\n{MatchName(c.match)} · {DamageName(s.damageType)} · {ReachName(s.reach)}\n{role}\n{validity}\n\n{s.description}\n\n" + string.Join("\n\n", c.traits.Select(t => { var trait = catalog.Trait(t); return $"{trait.title}〔{MatchName(trait.match)}〕\n{trait.description}\n{trait.note}"; })) + "\n\n" + s.note;
        }
        string UnitDescription(Combatant u)
        {
            u=DisplayUnit(u);
            int waiting = battle.Waiting.IndexOf(u.id);
            string order = !u.Alive ? "已倒下" : battle.Active == u ? "正在行动" : waiting >= 0 ? "实际等待队列第" + (waiting + 1) + "位" : "自然跑条中";
            string spacing = UsesDaylight ? "（相近头像沿行动轴避让）" : "（头像竖向错位仅用于避让）";
            return $"{u.title} [{u.id}] {(u.backRow ? "后排" : "前排")}\n生命 {u.hp}/{u.panel.hp} / 护盾 {u.shield}\n行动进度 {u.progress:F2}% / 速度 {u.Stat(Attribute.Speed):F2}\n{order}{spacing}\n物攻 {u.Stat(Attribute.Attack):F2} / 特攻 {u.Stat(Attribute.SpecialAttack):F2}\n物防 {u.Stat(Attribute.Defense):F2} / 特防 {u.Stat(Attribute.SpecialDefense):F2}\n{battle.Intent(u)}\n\n" + string.Join("\n", u.states.Select(s => $"{KindName(s.kind)} {StateValue(s)} " + (s.remaining > 0 ? $"剩余{s.remaining}回合（持有者行动结束计时，施加/刷新当次跳过）" : "无回合倒计时") + (s.pending ? "（待定）" : "")));
        }
        void CreateHoverPanel(Transform page)
        {
            var panel = Box(page, "Hover Details", 30, 300, 475, 350, new Color(.025f, .045f, .075f, .99f)); hoverPanel = panel.gameObject;
            Border(panel, 475, 350, new Color(.42f, .56f, .65f));
            hoverText = ScrollText(panel, 8, 8, 459, 333, 19);
            BindPopupHover(); hoverPanel.SetActive(false);
        }
        void BindPopupHover()
        {
            int generation = hoverGeneration; var run = battle; var popup = hoverPanel;
            hoverPanel.GetOrAdd<BattleHover>().Changed = entered =>
            {
                if (generation != hoverGeneration || !ReferenceEquals(run, battle) || hoverPanel != popup || hoverContent == null) return;
                hoverInside = entered; if (!entered) ScheduleHideHover();
            };
        }
        bool HoverScopeValid(Behaviour source, int generation, BattleEngine run)
        {
            return generation == hoverGeneration && ReferenceEquals(run, battle) && battle != null && source != null && source.isActiveAndEnabled
                && uiPage != null && source.transform.IsChildOf(uiPage.transform);
        }
        void BindSlotHover(BattleHover source, int slot, float x, float y)
        {
            int generation = hoverGeneration; var run = battle;
            source.Changed = entered =>
            {
                if (!entered) { ExitHover(source, generation, run); return; }
                if (!HoverScopeValid(source, generation, run)) return;
                // Resolve once on pointer entry. Later reads use this physical card ID, never sequence[slot].
                if (slot >= sequence.Count) { HideHover(); return; }
                string cardId = sequence[slot];
                ShowHover(source, () => slot < sequence.Count && sequence[slot] == cardId,
                    () => CardDescription(cardId) + "\n\n" + run.Preview(sequence, targetId), x, y);
            };
        }
        void BindHandHover(HandCardInteraction source, string cardId, string weaponId, float x, float y)
        {
            int generation = hoverGeneration; var run = battle;
            source.Hovered = entered =>
            {
                if (!entered) { ExitHover(source, generation, run); return; }
                if (!HoverScopeValid(source, generation, run)) return;
                ShowHover(source, () => catalog.weapons[selectedWeapon].id == weaponId && catalog.weapons[selectedWeapon].cards.Contains(cardId) && !sequence.Contains(cardId),
                    () => CardDescription(cardId), x, y);
            };
        }
        void BindUnitHover(BattleHover source, Combatant unit, float x, float y)
        {
            int generation = hoverGeneration; var run = battle;
            source.Changed = entered =>
            {
                if (!entered) { ExitHover(source, generation, run); return; }
                if (!HoverScopeValid(source, generation, run)) return;
                ShowHover(source, () => run.Units.Contains(unit), () => UnitDescription(unit), x, y);
            };
        }
        void ExitHover(Behaviour source, int generation, BattleEngine run)
        {
            if (generation != hoverGeneration || !ReferenceEquals(run, battle) || hoverOwner != source) return;
            if (source == null || !source.isActiveAndEnabled) HideHover(); else ScheduleHideHover();
        }
        void ShowHover(Behaviour source, Func<bool> valid, Func<string> content, float x, float y)
        {
            if (hoverPanel == null || showAllLogs || showTraitEditor || showSettings || showPreview) return;
            int generation = hoverGeneration; var run = battle;
            hoverOwner = source; hoverValid = () => HoverScopeValid(source, generation, run) && valid(); hoverContent = content;
            hideHoverAt = float.PositiveInfinity; hoverInside = false;
            if (!ValidateHoverTarget()) return;
            hoverPanel.GetComponent<RectTransform>().anchoredPosition = new Vector2(Mathf.Clamp(x, 15, 1430), -Mathf.Clamp(y, 150, 680));
            hoverPanel.SetActive(true); hoverPanel.transform.SetAsLastSibling(); SetScroll(hoverText, hoverContent());
        }
        void ScheduleHideHover() { hideHoverAt = Time.unscaledTime + .15f; }
        void HideHover()
        {
            // Clear identity and delegates before disabling the panel, whose OnDisable can issue an exit.
            hoverContent = null; hoverValid = null; hoverOwner = null; hoverInside = false; hideHoverAt = float.PositiveInfinity;
            if (hoverPanel != null) hoverPanel.SetActive(false);
            foreach (var hand in handInteractions) if (hand != null) hand.Restore();
        }
        void InvalidateHoverBindings()
        {
            HideHover(); hoverGeneration++;
            if (uiPage != null)
            {
                foreach (var source in uiPage.GetComponentsInChildren<BattleHover>(true)) source.Changed = null;
                foreach (var hand in uiPage.GetComponentsInChildren<HandCardInteraction>(true)) hand.Hovered = null;
            }
        }
        bool ValidateHoverTarget()
        {
            if (hoverContent == null) return false;
            if (hoverValid != null && hoverValid()) return true;
            HideHover(); return false;
        }
        void UpdateHover()
        {
            if (hoverPanel == null || !hoverPanel.activeSelf) { if (hoverContent != null) HideHover(); return; }
            if (!ValidateHoverTarget()) return;
            if (!hoverInside && Time.unscaledTime >= hideHoverAt) { HideHover(); return; }
            SetScroll(hoverText, hoverContent());
        }
        void LateUpdate()
        {
            if (battle == null || unitViews.Count != battle.Units.Count || uiPage == null) return;
            var camera = Camera.main; if (camera == null) return;
            var page = uiPage.GetComponent<RectTransform>();
            // Keep the world camera in the same fitted 16:9 frame as the UI at every aspect ratio.
            // Projecting the world into the whole window would make unit labels drift on 4:3.
            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(uiCamera, page.TransformPoint(page.rect.min));
            Vector2 topRight = RectTransformUtility.WorldToScreenPoint(uiCamera, page.TransformPoint(page.rect.max));
            Vector2 pixels = canvas.renderingDisplaySize;
            if (pixels.x > 0 && pixels.y > 0)
                camera.rect = new Rect(bottomLeft.x / pixels.x, bottomLeft.y / pixels.y, (topRight.x - bottomLeft.x) / pixels.x, (topRight.y - bottomLeft.y) / pixels.y);
            camera.cullingMask &= ~(1 << 5);
            for (int i = 0; i < unitViews.Count; i++)
            {
                var u = DisplayUnit(battle.Units[i]); var view = unitViews[i];
                if (i < stageObjects.Count && stageObjects[i] != null)
                {
                    var obj = stageObjects[i];
                    var rig = obj.GetComponent<UnitPresentation>();
                    var bounds = UnitBodyBounds(obj, rig) ?? new Bounds(obj.transform.position, Vector3.one);
                    Vector2 foot = Project(rig != null && rig.healthAnchor != null ? rig.healthAnchor.position : bounds.center - Vector3.up * bounds.extents.y, page, camera);
                    Vector2 head = Project(bounds.center + Vector3.up * bounds.extents.y, page, camera);
                    float x = Mathf.Clamp(foot.x, 180, 1740);
                    view.below.anchoredPosition = new Vector2(x - 160, -Mathf.Clamp(foot.y + (viewConfig != null ? viewConfig.unitInfoOffset : 12), viewConfig != null ? viewConfig.infoVerticalRange.x : 440, viewConfig != null ? viewConfig.infoVerticalRange.y : 480));
                    view.above.anchoredPosition = new Vector2(x - 160, -Mathf.Clamp(head.y - (viewConfig != null ? viewConfig.intentOffset : 82), viewConfig != null ? viewConfig.intentVerticalRange.x : 160, viewConfig != null ? viewConfig.intentVerticalRange.y : 330));
                    if(rig!=null && rig.statusAnchor!=null) { var status=Project(rig.statusAnchor.position,page,camera); view.statusIcons.position=page.TransformPoint(new Vector3(status.x-page.rect.width/2,page.rect.height/2-status.y,0)); }
                    view.body.anchoredPosition = new Vector2(x - 120, -Mathf.Clamp(head.y - 8, 220, 330));
                    if (UsesDaylight)
                    {
                        var mount = bookStage != null ? bookStage.UnitMount(i) : null;
                        Vector2 ground = mount != null ? Project(mount.position, page, camera) : foot;
                        PlaceDaylightUnit(view, Mathf.Clamp(ground.x, 180, 1740), ground, head);
                    }
                }
                float progress = (float)BattleMath.Clamp(u.progress, 0, 100); int lane = 0;
                for (int j = 0; j < i; j++) if (DisplayUnit(battle.Units[j]).Alive && Mathf.Abs((float)DisplayUnit(battle.Units[j]).progress - progress) < (viewConfig != null ? viewConfig.avatarSeparation : 7)) lane++;
                float offset = lane == 0 ? 0 : lane % 2 == 1 ? -(viewConfig != null ? viewConfig.avatarLaneHeight : 44) : (viewConfig != null ? viewConfig.avatarLaneHeight : 44);
                if (!UsesDaylight)
                    view.avatar.anchoredPosition = new Vector2(ActionRail.anchoredPosition.x + ActionRail.rect.width * progress / 100 - view.avatar.rect.width / 2, -(54 + offset));
                bool visible = u.Alive && !OpeningBook;
                var phaseMotion = i < stageObjects.Count && stageObjects[i] != null ? stageObjects[i].GetComponent<UnitPresentation>()?.rainbowPhase : null;
                view.avatar.gameObject.SetActive(visible); view.body.gameObject.SetActive(visible); view.below.gameObject.SetActive(!OpeningBook && (bookStage == null || u.Alive));
                view.above.gameObject.SetActive(visible && (!UsesDaylight || !PresentationBusy || phaseMotion != null && phaseMotion.Transitioning));
                view.progress.text = u.title + " " + progress.ToString("F0") + "%";
                view.progress.gameObject.SetActive(!UsesDaylight && !battle.Units.Any(other => other.id != u.id && DisplayUnit(other).Alive && Math.Abs(DisplayUnit(other).progress - u.progress) < 7));
            }
            if (UsesDaylight) PlaceDaylightAvatars();
        }
        Vector2 Project(Vector3 world, RectTransform page, Camera camera)
        {
            Vector2 screen = camera.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(page, screen, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out Vector2 local);
            return new Vector2(local.x + page.rect.width * .5f, page.rect.height * .5f - local.y);
        }
        void Refresh()
        {
            if (battle == null || turnLabel == null) return;
            SyncCompositionTurn(); RefreshCardZones();
            bool paper = bookStage != null;
            bool composing = CanEditComposition;
            var targetName = battle.Units.Find(u => u.id == (PresentationBusy?playbackTarget:targetId))?.title ?? "未选";
            turnLabel.text = OpeningBook ? "展开战场…" : PresentationBusy ? "出招逐段播放中 · 全场暂停" : battle.Finished ? battle.Won ? "胜利 · 全部敌人倒下" : "失败 · 器灵倒下" : battlePaused ? "战斗已暂停" : battle.Active == null ? "按速度自然跑条中" : battle.Active.player ? $"你的行动 · 总连锁：{sequence.Count} / 5" : battle.Active.title + "行动 · 全场暂停";
            if (paper && composing) turnLabel.text = $"你的行动 　目标：{targetName}　 连锁 {sequence.Count} / 5";
            if (UsesDaylight && composing) turnLabel.text = $"当前目标：{targetName}　　总连锁：{sequence.Count} / 5";
            if (paper && PresentationBusy) turnLabel.text = playbackTarget == null ? "出招演出中" : $"出招演出中 · {targetName}";
            var pause = uiPage.transform.Find("Pause Battle"); if (pause != null) pause.GetComponentInChildren<Text>().text = battlePaused ? "继续" : "暂停";
            List<Combatant> legal = sequence.Count > 0 ? battle.LegalTargets(battle.Player, catalog.Skill(CurrentCard(sequence[0]).skill)) : new List<Combatant>();
            for (int i = 0; i < unitViews.Count; i++)
            {
                var u = DisplayUnit(battle.Units[i]); var view = unitViews[i];
                view.name.text = u.title + " · " + (u.backRow ? "后排" : "前排") + (!u.Alive ? " [倒下]" : "");
                view.life.text = $"{u.hp} / {u.panel.hp}";
                float fillWidth = view.hp.transform.parent.GetComponent<RectTransform>().rect.width - (UsesDaylight ? 20 : 0);
                view.hp.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fillWidth * (float)u.hp / u.panel.hp);
                var states = string.Join("  ", u.states.Select(s => KindName(s.kind) + (s.reaction == null ? StateValue(s) : "") + (s.remaining > 0 ? $"({s.remaining})" : "")));
                view.state.text = paper ? (u.shield > 0 ? $"护盾 {u.shield}  " : "") + states
                    : $"护盾 {u.shield}  ·  双防 {u.Stat(Attribute.Defense):F1}/{u.Stat(Attribute.SpecialDefense):F1}\n" + (u.states.Count == 0 ? "无状态" : states);
                RefreshStatusIcons(view.statusIcons,u);
                view.intent.text = u.player ? $"速度 {u.Stat(Attribute.Speed):F1} · {(battle.Active?.id == u.id ? "正在排谱" : "等待行动")}" : battle.Intent(u);
                if (UsesDaylight && !u.player)
                {
                    var phase = battle.Data.monsters.Find(monster => monster.id == u.monsterId).phases[u.phase];
                    view.intent.text = battle.Data.Skill(phase.skill).title;
                    var phaseMotion = Rig(u.id)?.rainbowPhase;
                    if (phaseMotion != null)
                    {
                        view.intent.text = phase.title + " · " + view.intent.text;
                        view.portrait.color = phaseMotion.PortraitTint;
                    }
                }
                targetButtons[i].interactable = CanEditComposition && legal.Any(t=>t.id==u.id) && !battle.Finished;
                bool highlighted = (PresentationBusy?playbackTarget:targetId) == u.id && u.Alive;
                if (UsesDaylight) view.life.color = highlighted ? new Color(.53f, .22f, .07f) : DaylightInk;
                view.selected.SetActive(!paper && highlighted);
                if (view.targetOutline != null) view.targetOutline.enabled = paper && highlighted;
                if (i < stageObjects.Count && !PresentationBusy && presentationCursor >= battle.VisualEvents.Count)
                {
                    var obj = stageObjects[i];
                    bool holdsDefeat = obj.GetComponent<UnitPresentation>()?.neutralIdle?.Defeated == true;
                    obj.SetActive((u.Alive || holdsDefeat) && !OpeningBook);
                }
            }
            sequenceHeading.gameObject.SetActive(composing);
            for (int i = 0; i < slotRoots.Count; i++)
            {
                var slot = slotRoots[i];
                slot.gameObject.SetActive(composing);
                bool occupied = i < sequence.Count;
                slot.GetComponent<Image>().raycastTarget = composing && occupied;
                slotLabels[i].gameObject.SetActive(occupied || UsesDaylight);
                if (!occupied && UsesDaylight) slotLabels[i].text = (i + 1).ToString();
                if (occupied)
                {
                    var card = CurrentCard(sequence[i]);
                    var skillTitle = catalog.Skill(card.skill).title;
                    slotLabels[i].text = UsesDaylight ? $"{i + 1}号位 · {skillTitle}"
                        : $"{i + 1}号位{(i == 0 ? " · 主技能" : "")}\n{skillTitle}\n{string.Join(" / ", card.traits.Select(id => catalog.Trait(id).title))}";
                }
                foreach (var button in slot.GetComponentsInChildren<Button>(true))
                {
                    button.gameObject.SetActive(occupied);
                    button.interactable = composing && occupied;
                }
            }
            for (int i = 0; i < 9; i++)
            {
                var c = CurrentCard(catalog.weapons[selectedWeapon].cards[i]); var skill = catalog.Skill(c.skill);
                cardLabels[i].text = skill.title;
                cardKinds[i].text = UsesDaylight && c.match == MatchType.Offense ? "攻击" : MatchName(c.match);
                cardKinds[i].color = UsesPaperCards ? new Color(.28f,.16f,.08f) : TypeColor(c.match);
                cardTraits[i].text = string.Join(" / ", c.traits.Select(id => catalog.Trait(id).title));
                handInteractions[i].SetSelected(false); cardButtons[i].interactable=CanEditComposition && sequence.Count < 5;
            }
            foreach(string title in new[]{"自由重铸","出招预览"}) { var obj=uiPage.transform.Find(title); if(obj!=null) obj.GetComponent<Button>().interactable=!PresentationBusy; }
            var clear = uiPage.transform.Find("清空"); if (clear != null) clear.GetComponent<Button>().interactable = CanEditComposition;
            string validation = sequence.Count > 0 ? battle.Validate(battle.Player, sequence, targetId) : null;
            notice.text = !string.IsNullOrEmpty(message) ? message : validation ?? "点击单位选择目标；悬停卡牌查看技能与词条。";
            confirmButton.interactable = validation == null && sequence.Count > 0 && !battle.Finished && battle.Active == battle.Player && CanEditComposition;
            phaseLabel.gameObject.SetActive(!paper);
            phaseLabel.text = (PresentationBusy?"本段目标：":"当前目标：") + targetName + " · 近战优先前排，远程可选后排";
            if (settingsSummary != null) SetScroll(settingsSummary, BattleStatistics());
        }
        string BattleStatistics() => $"seed={battle.Rng.Seed}  随机抽样{battle.Rng.Draws}  行动{battle.ActionSerial}\n计算伤害{battle.TotalCalculatedDamage} / 护盾吸收{battle.TotalShieldAbsorbed}\n实际扣血{battle.TotalHpDamage} / 过量{battle.TotalOverkill}\n暴击{battle.Criticals} / 格挡{battle.Blocks} / 闪避{battle.Dodges}\n\n按目标汇总\n{battle.DamageSummary()}";
        void OpenSettings()
        {
            if (showSettings) return; showSettings = true;
            var shade = ModalShade("Settings Overlay"); settingsPanel = shade.gameObject;
            var panel = CenterBox(shade, "Settings Panel", 1040, 760, new Color(.04f, .075f, .12f));
            Label(panel, "战斗设置与统计", 30, 22, 650, 46, 30, gold);
            Button(panel, "返回战斗", 810, 22, 200, 48, CloseSettings, null, 21);
            Label(panel, "界面打开期间暂停战斗。速度只改变自然跑条等待时间。", 30, 88, 970, 32, 20, muted);
            Label(panel, "等待速度", 30, 142, 150, 35, 22);
            var speed = Label(panel, clockScale.ToString("F1") + "×", 265, 145, 120, 35, 23, gold);
            Button(panel, "−", 190, 137, 58, 45, () => { clockScale = Mathf.Max(.5f, clockScale - .5f); speed.text = clockScale.ToString("F1") + "×"; });
            Button(panel, "＋", 390, 137, 58, 45, () => { clockScale = Mathf.Min(20, clockScale + .5f); speed.text = clockScale.ToString("F1") + "×"; });
            Button(panel, "同种子重试", 30, 215, 300, 55, () => Retry(false));
            Button(panel, "更换种子重试", 350, 215, 300, 55, () => Retry(true));
            Button(panel, "更换武器", 670, 215, 340, 55, () => { RememberComposition(); showSettings = false; ShowSelection(); });
            Text exportNotice = null;
            Button(panel, "导出配置/日志", 30, 290, 300, 52, () => { ExportLog(); exportNotice.text = message; });
            Button(panel, "自由重铸", 350, 290, 300, 52, () => { CloseSettings(); OpenTraitEditor(); });
            Button(panel, battlePaused ? "结束暂停" : "保持暂停", 670, 290, 340, 52, () => { battlePaused = !battlePaused; CloseSettings(); });
            exportNotice = Label(panel, "", 30, 350, 980, 44, 17, gold);
            settingsSummary = ScrollText(panel, 30, 400, 980, 330, 21); SetScroll(settingsSummary, BattleStatistics());
        }
        void CloseSettings() { if (settingsPanel != null) { settingsPanel.SetActive(false); DisposeView(settingsPanel); } settingsSummary = null; showSettings = false; dirty = true; }
        void OpenPreview()
        {
            if(PresentationBusy) return;
            if (showPreview) return; showPreview = true;
            var shade = ModalShade("Preview Overlay"); previewPanel = shade.gameObject;
            var panel = CenterBox(shade, "Preview Panel", 1200, 830, new Color(.04f, .075f, .12f));
            Label(panel, "出招预览 · 计算示例", 25, 20, 800, 45, 30, gold);
            Button(panel, "返回战斗", 970, 20, 200, 47, ClosePreview);
            previewText = ScrollText(panel, 25, 85, 1145, 660, 20); SetScroll(previewText, battle.Preview(sequence, targetId));
            var execute = Button(panel, "确认此排谱", 890, 765, 280, 48, () => { ClosePreview(); Confirm(); }, new Color(.25f, .4f, .3f), 22);
            execute.interactable = CanEditComposition && sequence.Count > 0 && battle.Validate(battle.Player, sequence, targetId) == null;
            Label(panel, "随机转火与暴击不保证发生；详细逐段示例可滚动查看。", 25, 773, 850, 35, 19, muted);
        }
        void ClosePreview() { if (previewPanel != null) { previewPanel.SetActive(false); DisposeView(previewPanel); } previewText = null; showPreview = false; dirty = true; }
        void ShowLog()
        {
            if (showAllLogs) return; showAllLogs = true;
            var shade = ModalShade("Log Overlay");
            var panel = CenterBox(shade, "Log Panel", 1640, 930, new Color(.035f, .065f, .1f));
            Label(panel, "详细战斗日志与规则边界", 30, 20, 1000, 45, 30, gold);
            Button(panel, "返回战斗", 1410, 20, 200, 47, () => { shade.gameObject.SetActive(false); DisposeView(shade.gameObject); showAllLogs = false; dirty = true; });
            Text exportNotice = null;
            Button(panel, "导出全部日志", 1195, 20, 200, 47, () => { ExportLog(); exportNotice.text = message; });
            logText = ScrollText(panel, 25, 85, 1050, 815, 19); SetScroll(logText, "按目标汇总\n" + battle.DamageSummary() + "\n\n" + string.Join("\n", battle.Log), true);
            var ruleText = ScrollText(panel, 1090, 85, 520, 815, 19); SetScroll(ruleText, "待定/测试项\n\n" + string.Join("\n\n", catalog.pending));
            exportNotice = Label(panel, "", 25, 903, 1580, 24, 16, gold);
        }
    }
}
