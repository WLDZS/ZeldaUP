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
        private const string Controls = "Assets/GameAsset/UI/Mobile/Textures/";
        private static readonly Color Ink = new Color32(255, 250, 230, 255);
        private static readonly Color Backing = new Color32(35, 40, 35, 194);
        private static readonly Color Paper = new Color32(248, 244, 232, 255);
        private static readonly Color Print = new Color32(43, 54, 45, 255);
        private static readonly Color Sage = new Color32(58, 86, 66, 255);

        [MenuItem("Tools/Zelda/Battle Royale/Build HUD Prefab")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请在编辑态生成大逃杀HUD。");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) throw new InvalidOperationException("大逃杀HUD缺少现有LobbySans字体。");
            var buttonSurface = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/GameAsset/UI/Menu/RoundedFill.png");
            if (buttonSurface == null) throw new InvalidOperationException("大逃杀HUD缺少按钮圆角底图 RoundedFill。");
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
                canvas.sortingOrder = 115;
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
                Set(fields, "emptySupplySprite", AssetDatabase.LoadAssetAtPath<Sprite>(Controls + "PocketSupply.png"));
                Set(fields, "emptyThrowableSprite", AssetDatabase.LoadAssetAtPath<Sprite>(Controls + "PocketThrow.png"));
                RectTransform safe = Rect("SafeArea", go.transform);
                Stretch(safe);
                Set(fields, "safeArea", safe);

                RectTransform battle = Rect("Battle", safe);
                Stretch(battle);
                Set(fields, "battlePanel", battle.gameObject);
                RectTransform stats = Place(Rect("MatchStatus", battle), Vector2.one,
                    new Vector2(-48, -42), new Vector2(326, 146));
                var fade = stats.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                fade.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/GameAsset/UI/Menu/TitleShade.png");
                fade.uvRect = new Rect(0, .72f, 1, -.7f);
                fade.raycastTarget = false;
                TMP_Text alive = Text("Alive", stats, font, "存活 10 / 10", 30, TextAlignmentOptions.MidlineLeft);
                Place(alive.rectTransform, Vector2.up, new Vector2(22, -10), new Vector2(195, 50));
                Set(fields, "aliveText", alive);
                TMP_Text time = Text("Time", stats, font, "00:00", 25, TextAlignmentOptions.MidlineRight);
                Place(time.rectTransform, Vector2.one, new Vector2(-22, -10), new Vector2(88, 50));
                Set(fields, "timeText", time);
                RectTransform rule = Rect("Divider", stats);
                rule.anchorMin = Vector2.up; rule.anchorMax = Vector2.one;
                rule.offsetMin = new Vector2(22, -65); rule.offsetMax = new Vector2(-22, -63);
                Surface(rule, new Color32(221, 214, 182, 115));
                TMP_Text circle = Text("Circle", stats, font, "等待比赛开始", 21, TextAlignmentOptions.MidlineLeft);
                Shadow(circle);
                Stretch(circle.rectTransform);
                circle.rectTransform.offsetMin = new Vector2(22, 8);
                circle.rectTransform.offsetMax = new Vector2(-14, -68);
                Set(fields, "circleText", circle);

                RectTransform phase = Place(Rect("Phase", battle), new Vector2(.5f, 1f), new Vector2(0f, -115f), new Vector2(560f, 72f));
                TMP_Text phaseText = Text("Text", phase, font, "等待比赛开始", 30f, TextAlignmentOptions.Center);
                Stretch((RectTransform)phaseText.transform);
                Shadow(phaseText);
                Set(fields, "phaseText", phaseText);

                RectTransform inventory = Rect("Inventory", battle);
                Stretch(inventory);
                Set(fields, "inventoryPanel", inventory.gameObject);
                TMP_Text actionText = Text("ItemAction", inventory, font, string.Empty, 25, TextAlignmentOptions.Center);
                Place(actionText.rectTransform, new Vector2(.5f, 0), new Vector2(0, 142), new Vector2(550, 60));
                Shadow(actionText);
                Set(fields, "itemActionText", actionText);
                RectTransform weapon = Place(Rect("Weapon", inventory), Vector2.up, new Vector2(308, -43), new Vector2(244, 54));
                var weaponMark = Rect("Icon", weapon).gameObject.AddComponent<UnityEngine.UI.Image>();
                weaponMark.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Controls + "AttackSolid.png");
                weaponMark.raycastTarget = false;
                Place(weaponMark.rectTransform, Vector2.up, new Vector2(0, -8), new Vector2(39, 39));
                TMP_Text weaponName = Text("Label", weapon, font, "空手", 23, TextAlignmentOptions.MidlineLeft);
                Stretch(weaponName.rectTransform);
                weaponName.rectTransform.offsetMin = new Vector2(46, 0);
                Shadow(weaponName);
                Set(fields, "weaponText", weaponName);
                QuickSlot(inventory, font, fields, false);
                QuickSlot(inventory, font, fields, true);

                RectTransform spectator = Panel("Spectator", safe, new Vector2(.5f, 0f), new Vector2(0, 46), new Vector2(640, 172));
                Set(fields, "spectatorPanel", spectator.gameObject);
                Set(fields, "placementText", Label("Placement", spectator, font, "本局第 9 名", 23f, 32f));
                TMP_Text targetText = Label("Target", spectator, font, "正在观战：玩家", 22f, 32f);
                targetText.textWrappingMode = TextWrappingModes.NoWrap;
                targetText.overflowMode = TextOverflowModes.Ellipsis;
                Set(fields, "spectatorText", targetText);
                RectTransform spectatorActions = Row("Actions", spectator, 58f);
                Set(fields, "previousButton", Button("Previous", spectatorActions, font, "上一位", buttonSurface));
                Set(fields, "nextButton", Button("Next", spectatorActions, font, "下一位", buttonSurface));
                Set(fields, "spectatorReturnButton", Button("Return", spectatorActions, font, "返回房间", buttonSurface));

                RectTransform result = Rect("Result", safe);
                Stretch(result);
                var shade = result.gameObject.AddComponent<UnityEngine.UI.Image>();
                shade.color = new Color32(32, 33, 28, 180);
                shade.raycastTarget = true;
                Set(fields, "resultPanel", result.gameObject);
                RectTransform card = Panel("Scores", result, new Vector2(.5f, .5f), Vector2.zero, new Vector2(856f, 774f));
                card.GetComponent<UnityEngine.UI.Image>().color = Paper;
                var scoreLayout = card.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                scoreLayout.padding = new RectOffset(42, 42, 28, 20);
                scoreLayout.spacing = 5;
                scoreLayout.childAlignment = TextAnchor.MiddleCenter;
                TMP_Text title = Label("Title", card, font, "比赛结束", 48, 68);
                title.color = Print;
                Set(fields, "resultTitle", title);
                TMP_Text summary = Label("Summary", card, font, string.Empty, 24, 48);
                summary.color = Sage;
                Set(fields, "resultSummary", summary);
                TMP_Text header = Label("Header", card, font, "名次    玩家", 18, 38);
                ScoreColumns(header, font, "击杀<pos=30%>有效伤害<pos=68%>存活时间", 18);
                Set(fields, "resultHeader", header.gameObject);
                SerializedProperty rows = fields.FindProperty("resultRows");
                SerializedProperty metrics = fields.FindProperty("resultStats");
                rows.arraySize = metrics.arraySize = 10;
                for (int i = 0; i < 10; i++)
                {
                    TMP_Text row = Label("Player" + (i + 1), card, font, string.Empty, 22, 38);
                    row.textWrappingMode = TextWrappingModes.NoWrap;
                    row.overflowMode = TextOverflowModes.Ellipsis;
                    metrics.GetArrayElementAtIndex(i).objectReferenceValue = ScoreColumns(row, font, string.Empty, 21);
                    rows.GetArrayElementAtIndex(i).objectReferenceValue = row;
                }
                var returnButton = Button("ReturnToRoom", card, font, "返回房间", buttonSurface);
                returnButton.GetComponent<UnityEngine.UI.Image>().color = Sage;
                Set(fields, "resultReturnButton", returnButton);
                TMP_Text returnStatus = Label("ReturnFeedback", card, font, string.Empty, 18, 34);
                returnStatus.color = Sage;
                Set(fields, "returnFeedback", returnStatus);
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

        private static TMP_Text ScoreColumns(TMP_Text name, TMP_FontAsset font, string value, float size)
        {
            name.color = Print;
            name.margin = new Vector4(0, 0, 368, 0);
            TMP_Text stats = Text("Stats", name.transform, font, value, size, TextAlignmentOptions.MidlineLeft);
            stats.color = Print;
            stats.richText = true;
            stats.textWrappingMode = TextWrappingModes.NoWrap;
            stats.rectTransform.anchorMin = new Vector2(1, 0);
            stats.rectTransform.anchorMax = Vector2.one;
            stats.rectTransform.offsetMin = new Vector2(-360, 0);
            stats.rectTransform.offsetMax = Vector2.zero;
            RectTransform divider = Rect("Divider", name.transform);
            divider.anchorMin = Vector2.zero; divider.anchorMax = Vector2.right;
            divider.offsetMin = Vector2.zero; divider.offsetMax = Vector2.up;
            Surface(divider, new Color32(204, 200, 181, 210));
            return stats;
        }

        private static void Shadow(TMP_Text text)
        {
            var shadow = text.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color32(28, 33, 27, 195);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void Surface(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static Sprite LoadIcon(string name)
        {
            string path = IconFolder + name + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("大逃杀HUD缺少已导入的Sprite，请先执行BattleRoyaleItemImporter.Build：" + path);
            return sprite;
        }

        private static void QuickSlot(RectTransform inventory, TMP_FontAsset font, SerializedObject fields, bool throwing)
        {
            RectTransform slot = Rect(throwing ? "Throwable" : "Supply", inventory);
            slot.anchorMin = slot.anchorMax = Vector2.right;
            slot.pivot = new Vector2(.5f, .5f);
            slot.sizeDelta = new Vector2(124, 124);
            slot.anchoredPosition = new Vector2(throwing ? -387 : -555, 114);
            var ring = slot.gameObject.AddComponent<UnityEngine.UI.Image>();
            ring.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Controls + "OutlineRing.png");
            UnityEngine.UI.Button button = throwing ? slot.gameObject.AddComponent<MobilePressButton>()
                : slot.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = ring;
            var colors = UnityEngine.UI.ColorBlock.defaultColorBlock;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = new Color(1, 1, 1, .65f);
            colors.pressedColor = Color.white;
            colors.disabledColor = new Color(1, 1, 1, .23f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            Set(fields, throwing ? "throwButton" : "supplyButton", button);
            var icon = Rect("Icon", slot).gameObject.AddComponent<UnityEngine.UI.Image>();
            Place(icon.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(69, 69));
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            Set(fields, throwing ? "throwableIcon" : "supplyIcon", icon);
            TMP_Text label = Text("Label", slot, font, string.Empty, 21, TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, 0);
            label.rectTransform.pivot = new Vector2(.5f, 1);
            label.rectTransform.anchoredPosition = new Vector2(0, 3);
            label.rectTransform.sizeDelta = new Vector2(164, 50);
            label.enableAutoSizing = true;
            label.fontSizeMin = 17; label.fontSizeMax = 21;
            Shadow(label);
            Set(fields, throwing ? "throwableText" : "supplyText", label);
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

        private static UnityEngine.UI.Button Button(string name, Transform parent, TMP_FontAsset font, string value, Sprite surface)
        {
            RectTransform rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = surface;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = new Color32(74, 85, 73, 246);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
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
