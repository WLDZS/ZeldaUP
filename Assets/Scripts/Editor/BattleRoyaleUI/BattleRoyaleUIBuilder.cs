using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Zelda.Editor.BattleRoyaleUI
{
    /// <summary>仅生成独立HUD预制体；由资源会话显式执行并放入新对战场景。</summary>
    public static class BattleRoyaleUIBuilder
    {
        public const string PrefabPath = "Assets/GameAsset/UI/BattleRoyale/BattleRoyaleHUD.prefab";
        private const string FontPath = "Assets/GameAsset/UI/Lobby/Fonts/LobbySans SDF.asset";
        private const string IconFolder = "Assets/GameAsset/Items/BattleRoyale/Icons/";
        private static readonly Color Ink = new Color(.96f, .98f, .97f, .95f);
        private static readonly Color Backing = new Color(.04f, .1f, .1f, .64f);

        [MenuItem("Tools/Zelda/Battle Royale/Build HUD Prefab")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请在编辑态生成大逃杀HUD。");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) throw new InvalidOperationException("大逃杀HUD缺少现有LobbySans字体。");
            Sprite meat = LoadIcon("Item_Roast_01");
            Sprite stamina = LoadIcon("Item_Roast_04");
            Sprite smoke = LoadIcon("SmokeFruit");
            Sprite bomb = LoadIcon("BombFruit");
            EnsureFolder("Assets/GameAsset/UI/BattleRoyale");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("BattleRoyaleHUD", typeof(RectTransform), typeof(Canvas),
                    typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                go.SetActive(false);
                go.layer = 5;
                Canvas canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 105;
                var scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = .5f;
                var view = go.AddComponent<BattleRoyaleHud>();
                var fields = new SerializedObject(view);
                Set(fields, "healthSupplySprite", meat);
                Set(fields, "staminaSupplySprite", stamina);
                Set(fields, "smokeSprite", smoke);
                Set(fields, "bombSprite", bomb);
                RectTransform safe = Rect("SafeArea", go.transform);
                Stretch(safe);
                Set(fields, "safeArea", safe);

                RectTransform battle = Rect("Battle", safe);
                Stretch(battle);
                Set(fields, "battlePanel", battle.gameObject);
                RectTransform stats = Panel("MatchStatus", battle, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(290f, 160f));
                Set(fields, "aliveText", Label("Alive", stats, font, "存活 10 / 10", 29f, 42f));
                Set(fields, "timeText", Label("Time", stats, font, "比赛时间 00:00", 22f, 32f));
                Set(fields, "circleText", Label("Circle", stats, font, "安全区等待中", 21f, 56f));

                RectTransform phase = Place(Rect("Phase", battle), new Vector2(.5f, 1f), new Vector2(0f, -115f), new Vector2(560f, 72f));
                TMP_Text phaseText = Text("Text", phase, font, "等待比赛开始", 30f, TextAlignmentOptions.Center);
                Stretch((RectTransform)phaseText.transform);
                Set(fields, "phaseText", phaseText);

                RectTransform inventory = Panel("Inventory", battle, new Vector2(.5f, 0f), new Vector2(0f, 48f), new Vector2(530f, 120f));
                Set(fields, "inventoryPanel", inventory.gameObject);
                var inventoryGroup = inventory.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                inventoryGroup.padding = new RectOffset(12, 12, 8, 8);
                inventoryGroup.spacing = 3f;
                RectTransform slots = Rect("Slots", inventory);
                var slotsLayout = slots.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                slotsLayout.spacing = 12f;
                slotsLayout.childControlWidth = slotsLayout.childControlHeight = true;
                slotsLayout.childForceExpandWidth = true;
                slotsLayout.childForceExpandHeight = false;
                var slotsSize = slots.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                slotsSize.preferredHeight = 70f;
                Set(fields, "weaponText", Slot("Weapon", slots, font, "武器\n空手", out _));
                Set(fields, "supplyText", Slot("Supply", slots, font, "补给 [Q]\n空", out UnityEngine.UI.Button supply));
                Set(fields, "supplyButton", supply);
                Set(fields, "throwableText", Slot("Throwable", slots, font, "按住投掷 [F]\n空", out UnityEngine.UI.Button throwable));
                Set(fields, "throwButton", throwable);
                Set(fields, "supplyIcon", ItemIcon(supply));
                Set(fields, "throwableIcon", ItemIcon(throwable));
                Set(fields, "itemActionText", Label("ItemAction", inventory, font, string.Empty, 18f, 24f));

                RectTransform spectator = Panel("Spectator", safe, new Vector2(.5f, 0f), new Vector2(0f, 190f), new Vector2(600f, 150f));
                Set(fields, "spectatorPanel", spectator.gameObject);
                Set(fields, "placementText", Label("Placement", spectator, font, "本局第 9 名", 23f, 32f));
                TMP_Text targetText = Label("Target", spectator, font, "正在观战：玩家", 22f, 32f);
                targetText.textWrappingMode = TextWrappingModes.NoWrap;
                targetText.overflowMode = TextOverflowModes.Ellipsis;
                Set(fields, "spectatorText", targetText);
                RectTransform spectatorActions = Row("Actions", spectator, 58f);
                Set(fields, "previousButton", Button("Previous", spectatorActions, font, "上一位"));
                Set(fields, "nextButton", Button("Next", spectatorActions, font, "下一位"));
                Set(fields, "spectatorReturnButton", Button("Return", spectatorActions, font, "返回房间"));

                RectTransform result = Rect("Result", safe);
                Stretch(result);
                var shade = result.gameObject.AddComponent<UnityEngine.UI.Image>();
                shade.color = new Color(.015f, .04f, .04f, .88f);
                shade.raycastTarget = true;
                Set(fields, "resultPanel", result.gameObject);
                RectTransform card = Panel("Scores", result, new Vector2(.5f, .5f), Vector2.zero, new Vector2(700f, 780f));
                card.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
                var scoreLayout = card.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                scoreLayout.padding = new RectOffset(24, 24, 20, 20);
                scoreLayout.spacing = 6f;
                Set(fields, "resultTitle", Label("Title", card, font, "比赛结束", 40f, 52f));
                Set(fields, "resultSummary", Label("Summary", card, font, "权威成绩确认后显示", 23f, 50f));
                Label("Header", card, font, "名次 / 玩家 / 击杀 / 有效伤害 / 存活时间", 19f, 28f);
                SerializedProperty rows = fields.FindProperty("resultRows");
                rows.arraySize = 10;
                for (int i = 0; i < 10; i++)
                {
                    TMP_Text row = Label("Player" + (i + 1), card, font, string.Empty, 22f, 32f);
                    row.textWrappingMode = TextWrappingModes.NoWrap;
                    row.overflowMode = TextOverflowModes.Ellipsis;
                    rows.GetArrayElementAtIndex(i).objectReferenceValue = row;
                }
                Set(fields, "resultReturnButton", Button("ReturnToRoom", card, font, "返回房间"));
                Set(fields, "returnFeedback", Label("ReturnFeedback", card, font, string.Empty, 19f, 40f));
                battle.gameObject.SetActive(false);
                spectator.gameObject.SetActive(false);
                result.gameObject.SetActive(false);
                fields.ApplyModifiedPropertiesWithoutUndo();
                go.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void Set(SerializedObject fields, string name, UnityEngine.Object value)
            => fields.FindProperty(name).objectReferenceValue = value;

        private static Sprite LoadIcon(string name)
        {
            string path = IconFolder + name + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("大逃杀HUD缺少已导入的Sprite，请先执行BattleRoyaleItemImporter.Build：" + path);
            return sprite;
        }

        private static UnityEngine.UI.Image ItemIcon(UnityEngine.UI.Button button)
        {
            RectTransform rect = Place(Rect("Icon", button.transform), new Vector2(0f, .5f),
                new Vector2(6f, 0f), new Vector2(48f, 48f));
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            label.fontSize = 19f;
            ((RectTransform)label.transform).offsetMin = new Vector2(58f, 0f);
            ((RectTransform)label.transform).offsetMax = new Vector2(-4f, 0f);
            return image;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = Place(Rect(name, parent), anchor, position, size);
            var backing = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            backing.color = Backing;
            backing.raycastTarget = false;
            var layout = rect.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 10, 10);
            layout.spacing = 2f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        private static RectTransform Row(string name, Transform parent, float height)
        {
            RectTransform rect = Rect(name, parent);
            var size = rect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            size.preferredHeight = height;
            var layout = rect.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string value, float fontSize, float height)
        {
            TMP_Text label = Text(name, parent, font, value, fontSize, TextAlignmentOptions.MidlineLeft);
            var size = label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            size.preferredHeight = height;
            return label;
        }

        private static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, string value, float fontSize, TextAlignmentOptions alignment)
        {
            RectTransform rect = Rect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = value;
            label.fontSize = fontSize;
            label.color = Ink;
            label.alignment = alignment;
            label.richText = false;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        private static TMP_Text Slot(string name, Transform parent, TMP_FontAsset font, string value, out UnityEngine.UI.Button button)
        {
            button = Button(name, parent, font, value);
            button.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 70f;
            if (name == "Weapon")
            {
                button.interactable = false;
                button.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            }
            return button.GetComponentInChildren<TMP_Text>();
        }

        private static UnityEngine.UI.Button Button(string name, Transform parent, TMP_FontAsset font, string value)
        {
            RectTransform rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(.86f, .94f, .9f, .06f);
            image.raycastTarget = true;
            var button = name == "Throwable" ? rect.gameObject.AddComponent<MobilePressButton>()
                : rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            var size = rect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            size.preferredHeight = 56f;
            size.flexibleWidth = 1f;
            button.targetGraphic = image;
            var colors = UnityEngine.UI.ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.75f, .93f, .88f, 1f);
            colors.disabledColor = new Color(.6f, .65f, .63f, .6f);
            colors.fadeDuration = .12f;
            button.colors = colors;
            TMP_Text label = Text("Label", rect, font, value, 21f, TextAlignmentOptions.Center);
            Stretch((RectTransform)label.transform);
            return button;
        }

        private static void EnsureFolder(string path)
        {
            string[] segments = path.Split('/');
            string parent = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = parent + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, segments[i]);
                parent = next;
            }
        }
    }
}
