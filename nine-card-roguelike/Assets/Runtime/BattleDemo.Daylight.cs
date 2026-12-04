using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Qiling
{
    public partial class BattleDemo
    {
        bool UsesDaylight => Storybook?.daylight == true;
        static readonly Color DaylightInk = new Color(.19f, .17f, .075f);
        static readonly Color DaylightOlive = new Color(.36f, .39f, .12f);
        readonly Dictionary<RectTransform, (Vector2 position, Vector2 size)> daylightRects = new();
        readonly Dictionary<Image, (Sprite sprite, Image.Type type, Color color)> daylightImages = new();
        readonly Dictionary<Text, (Color color, int size, TextAnchor alignment, int bestFitMax, Font font, FontStyle style)> daylightLabels = new();
        readonly Dictionary<Button, ColorBlock> daylightButtons = new();
        readonly List<(UnitView view, float progress, int index)> daylightAvatars = new();
        readonly List<GameObject> daylightHidden = new();

        void FitDaylight(RectTransform rect, float x, float top, float width, float height)
        {
            daylightRects.TryAdd(rect, (rect.anchoredPosition, rect.sizeDelta));
            rect.anchoredPosition = new Vector2(x, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        void DaylightImage(Image image, Sprite sprite, Color color)
        {
            daylightImages.TryAdd(image, (image.sprite, image.type, image.color));
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.color = color;
        }

        void DaylightLabel(Text label, Color color, int size, TextAnchor alignment)
        {
            daylightLabels.TryAdd(label, (label.color, label.fontSize, label.alignment, label.resizeTextMaxSize, label.font, label.fontStyle));
            if (size >= 20)
            {
                if (Storybook.daylightFont != null) label.font = Storybook.daylightFont;
                label.fontStyle = FontStyle.Bold;
            }
            label.color = color;
            label.fontSize = size;
            label.alignment = alignment;
            if (label.resizeTextForBestFit) label.resizeTextMaxSize = size;
        }

        void HideInDaylight(GameObject item)
        {
            if (!item.activeSelf) return;
            daylightHidden.Add(item);
            item.SetActive(false);
        }

        void RestoreDaylightLayout()
        {
            foreach (var (node, value) in daylightRects)
                if (node != null) { node.anchoredPosition = value.position; node.sizeDelta = value.size; }
            foreach (var (image, value) in daylightImages)
                if (image != null) { image.sprite = value.sprite; image.type = value.type; image.color = value.color; }
            foreach (var (label, value) in daylightLabels)
                if (label != null)
                {
                    label.color = value.color;
                    label.fontSize = value.size;
                    label.alignment = value.alignment;
                    label.resizeTextMaxSize = value.bestFitMax;
                    label.font = value.font;
                    label.fontStyle = value.style;
                }
            foreach (var node in daylightHidden)
                if (node != null) node.SetActive(true);
            foreach (var (button, colors) in daylightButtons)
                if (button != null) button.colors = colors;
            daylightRects.Clear();
            daylightImages.Clear();
            daylightLabels.Clear();
            daylightHidden.Clear();
            daylightButtons.Clear();
        }

        void StyleDaylightHeader(RectTransform header, Text title, Text subtitle, Text railTitle, RectTransform rail,
            Button reforge, Button settings, Button pause)
        {
            FitDaylight(header, 30, 8, 350, 156);
            DaylightImage(header.GetComponent<Image>(), Storybook.signpost, Color.white);
            header.GetComponent<Image>().raycastTarget = false;
            FitDaylight(title.rectTransform, 103, 28, 239, 55);
            DaylightLabel(title, DaylightInk, 39, TextAnchor.MiddleLeft);
            subtitle.text = "第一关 · " + catalog.encounters[selectedEncounter].title;
            FitDaylight(subtitle.rectTransform, 89, 93, 248, 46);
            DaylightLabel(subtitle, DaylightInk, 24, TextAnchor.MiddleLeft);
            FitDaylight(rail, 412, 48, 1060, 61);
            DaylightImage(rail.GetComponent<Image>(), Storybook.railPlate, Color.white);
            railTitle.text = "行动轴";
            FitDaylight(railTitle.rectTransform, 463, 16, 164, 43);
            railTitle.transform.SetAsLastSibling();
            DaylightLabel(railTitle, DaylightInk, 29, TextAnchor.MiddleLeft);
            StyleDaylightButton(settings, 1582, 29, 156, 66);
            StyleDaylightButton(pause, 1752, 29, 140, 66);
            HideInDaylight(reforge.gameObject);
        }

        void StyleDaylightButton(Button button, float x, float top, float w, float h, bool confirm = false)
        {
            FitDaylight((RectTransform)button.transform, x, top, w, h);
            DaylightImage(button.image, confirm ? Storybook.confirmPlate : Storybook.utilityPlate, Color.white);
            var colors = button.colors;
            daylightButtons.TryAdd(button, colors);
            colors.highlightedColor = new Color(1, .98f, .90f);
            colors.pressedColor = new Color(.91f, .83f, .68f);
            colors.disabledColor = confirm ? new Color(.84f, .80f, .71f, .88f) : new Color(.85f, .84f, .70f, .78f);
            button.colors = colors;
            var label = button.GetComponentInChildren<Text>();
            FitDaylight(label.rectTransform, 5, 1, w - 10, h - 3);
            DaylightLabel(label, confirm ? new Color(1, .91f, .64f) : DaylightInk, confirm ? 31 : h >= 55 ? 26 : 18, TextAnchor.MiddleCenter);
        }

        void StyleDaylightControls(Button log, Button preview, Button clear)
        {
            StyleDaylightButton(confirmButton, 1684, 893, 222, 98, true);
            StyleDaylightButton(preview, 1723, 835, 148, 43);
            StyleDaylightButton(clear, 1738, 1001, 121, 38);
            StyleDaylightButton(log, 12, 1034, 138, 32);
            DaylightLabel(log.GetComponentInChildren<Text>(), DaylightInk, 14, TextAnchor.MiddleCenter);
            FitDaylight(turnLabel.rectTransform, 425, 706, 1070, 28);
            DaylightLabel(turnLabel, DaylightOlive, 17, TextAnchor.MiddleCenter);
            FitDaylight(notice.rectTransform, 232, 1050, 1410, 24);
            DaylightLabel(notice, DaylightInk, 15, TextAnchor.MiddleCenter);
        }

        void StyleDaylightSequenceHeading()
        {
            sequenceHeading.text = "出招";
            FitDaylight(sequenceHeading.rectTransform, 205, 742, 209, 65);
            DaylightLabel(sequenceHeading, DaylightInk, 31, TextAnchor.MiddleCenter);
        }

        void StyleDaylightSlot(RectTransform slot, Text label, int index)
        {
            FitDaylight(slot, 435 + index * 215, 739, 200, 66);
            DaylightImage(slot.GetComponent<Image>(), Storybook.slotPlate, Color.white);
            foreach (Transform child in slot)
                if (child.name.StartsWith("Border ")) HideInDaylight(child.gameObject);
            FitDaylight(label.rectTransform, 9, 1, 182, 38);
            DaylightLabel(label, DaylightOlive, 22, TextAnchor.MiddleCenter);
            var buttons = slot.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
                StyleDaylightButton(buttons[i], 32 + i * 48, 40, 40, 22);
        }

        void StyleDaylightUnit(UnitView view, RectTransform health, RectTransform track, Image portrait, bool player)
        {
            FitDaylight(view.below, 0, 0, 244, 88);
            DaylightImage(view.below.GetComponent<Image>(), null, Color.clear);
            HideInDaylight(view.name.gameObject);
            FitDaylight(health, 0, 0, 244, 64);
            FitDaylight(track, 1, 33, 242, 27);
            DaylightImage(track.GetComponent<Image>(), Storybook.healthPlate, Color.white);
            FitDaylight(view.hp.rectTransform, 10, 40, 224, 13);
            DaylightImage(view.hp, null, new Color(.86f, .205f, .108f));
            FitDaylight(view.life.rectTransform, 0, -3, 244, 35);
            DaylightLabel(view.life, DaylightInk, 28, TextAnchor.MiddleCenter);
            FitDaylight(view.state.rectTransform, 0, 61, 244, 24);
            DaylightLabel(view.state, DaylightInk, 17, TextAnchor.MiddleCenter);
            FitDaylight(view.statusIcons, 97, 77, 170, 24);
            FitDaylight(view.above, 0, 0, 222, 49);
            DaylightImage(view.above.GetComponent<Image>(), Storybook.intentPlate, Color.white);
            FitDaylight(view.intent.rectTransform, 15, 1, 192, 47);
            DaylightLabel(view.intent, DaylightInk, 20, TextAnchor.MiddleCenter);
            if (player)
            {
                DaylightImage(view.above.GetComponent<Image>(), null, Color.clear);
                HideInDaylight(view.intent.gameObject);
            }
            FitDaylight(view.avatar, 0, 0, 65, 65);
            FitDaylight(portrait.rectTransform, 0, 0, 65, 65);
            DaylightImage(portrait, portrait.sprite, Color.white);
        }

        void PlaceDaylightUnit(UnitView view, float x, Vector2 foot, Vector2 head)
        {
            view.below.anchoredPosition = new Vector2(x - 122, -Mathf.Clamp(foot.y + 14, 474, 623));
            view.above.anchoredPosition = new Vector2(x - 111, -Mathf.Clamp(head.y - 52, 152, 400));
            view.body.anchoredPosition = new Vector2(x - 120, -Mathf.Clamp(head.y - 8, 150, 405));
        }

        void PlaceDaylightAvatars()
        {
            daylightAvatars.Clear();
            for (int i = 0; i < unitViews.Count; i++)
            {
                var view = unitViews[i];
                if (view.avatar.gameObject.activeSelf)
                    daylightAvatars.Add((view, Mathf.Clamp01((float)DisplayUnit(battle.Units[i]).progress / 100), i));
            }
            daylightAvatars.Sort((a, b) => a.progress == b.progress ? a.index.CompareTo(b.index) : a.progress.CompareTo(b.progress));
            var rail = ActionRail;
            float start = rail.anchoredPosition.x + 32;
            float end = rail.anchoredPosition.x + rail.rect.width - 32;
            const float separation = 53;
            float previous = start - separation;
            for (int i = 0; i < daylightAvatars.Count; i++)
            {
                var avatar = daylightAvatars[i];
                float center = Mathf.Min(end - (daylightAvatars.Count - i - 1) * separation,
                    Mathf.Max(previous + separation, Mathf.Lerp(start, end, avatar.progress)));
                avatar.view.avatar.anchoredPosition = new Vector2(center - avatar.view.avatar.rect.width / 2, -45);
                previous = center;
            }
        }

        void StyleDaylightCard(RectTransform face, RectTransform hit, Text title, Text kind, Image art, Text traits, HandCardInteraction interaction, int index)
        {
            float x = 182 + index * 167;
            FitDaylight(face, x, 941, 161, 226);
            FitDaylight(hit, x, 941, index == 0 || index == 8 ? 180 : 167, 342);
            FitDaylight(art.rectTransform, 10, 11, 141, 113);
            art.preserveAspect = false;
            FitDaylight(title.rectTransform, 5, 129, 151, 34);
            FitDaylight(kind.rectTransform, 5, 166, 151, 26);
            FitDaylight(traits.rectTransform, 7, 193, 147, 25);
            DaylightLabel(title, DaylightInk, 24, TextAnchor.MiddleCenter);
            DaylightLabel(kind, DaylightInk, 17, TextAnchor.MiddleCenter);
            DaylightLabel(traits, new Color(.40f, .276f, .133f), 14, TextAnchor.MiddleCenter);
            interaction.Initialize(face.anchoredPosition, (4 - index) * .22f);
        }
    }
}
