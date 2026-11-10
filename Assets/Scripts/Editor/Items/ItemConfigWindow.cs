using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Zelda.Editor.Catalogs;
using Zelda.Editor.Skills;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Editor.Items
{
    /// <summary>编辑共享物品的模块组合与独立武器定义，不创建运行时物品或修改场景。</summary>
    public sealed class ItemConfigWindow : EditorWindow
    {
        private const string StylePath = "Assets/Scripts/Editor/Items/ItemConfigWindow.uss";
        [SerializeField] private ItemConfigDraft draft;
        [SerializeField] private bool weaponMode, loaded, newDocument;
        [SerializeField] private bool previewEnabled = true;
        [SerializeField] private GameObject previewModel;
        [SerializeField] private string filePath = "", loadedText = "", savedJson = "", savedKey = "", search = "";
        private Dictionary<string, ItemConfigData> items = new(StringComparer.Ordinal);
        private Dictionary<string, WeaponDefinitionData> weapons = new(StringComparer.Ordinal);
        private Dictionary<string, SkillGraphConfigData> graphs = new(StringComparer.Ordinal);
        private List<string> visibleKeys = new();
        private string libraryError = "";
        private bool refreshingList;
        private ListView libraryList;
        private ScrollView inspector, validationScroll;
        private HelpBox validation;
        private Label heading;
        private ToolbarToggle itemTab, weaponTab;
        private ToolbarToggle previewToggle;
        private TwoPaneSplitView previewSplit;
        private IMGUIContainer previewViewport;
        private Label previewStatus;
        private ItemConfigPreview preview;
        private bool? previewVisible;
        private string Key { get => draft.Key; set => draft.Key = value; }
        private string Group => weaponMode ? "Weapons" : "Items";

        [MenuItem("Tools/Zelda/Item 配置")]
        public static void OpenWindow() => GetWindow<ItemConfigWindow>().Show();

        public static void OpenItem(string itemKey)
        {
            var window = GetWindow<ItemConfigWindow>();
            if (window.ConfirmSwitch()) { window.LoadLibrary(); window.LoadDocument(false, itemKey); }
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Item 配置");
            minSize = new Vector2(640, 360);
            saveChangesMessage = "Item 配置有未保存的修改。";
            if (draft == null)
            {
                draft = CreateInstance<ItemConfigDraft>();
                draft.hideFlags = HideFlags.HideAndDontSave;
                loaded = false;
            }
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.projectChanged += OnProjectChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            LoadLibrary();
            if (!loaded)
            {
                string first = items.Keys.OrderBy(value => value, StringComparer.Ordinal).FirstOrDefault();
                if (first == null) NewDocument(false, false); else LoadDocument(false, first);
            }
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.projectChanged -= OnProjectChanged;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            ClosePreview();
        }

        private void OnDestroy()
        {
            if (draft == null) return;
            Undo.ClearUndo(draft);
            DestroyImmediate(draft);
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.AddToClassList("item-config-window");
            rootVisualElement.AddToClassList("editor-button-controls");
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Scripts/Editor/Styles/EditorButtons.uss"));
            rootVisualElement.Add(CreateToolbar());
            var columns = new TwoPaneSplitView(0, 210, TwoPaneSplitViewOrientation.Horizontal)
                { viewDataKey = "item-config-columns" };
            columns.AddToClassList("item-config-columns");
            var library = new VisualElement(); library.AddToClassList("item-config-library");
            var filter = new ToolbarSearchField(); filter.SetValueWithoutNotify(search);
            filter.AddToClassList("item-config-search");
            filter.RegisterValueChangedCallback(evt => { search = evt.newValue; RefreshList(); });
            library.Add(filter);
            libraryList = new ListView { fixedItemHeight = 42, selectionType = SelectionType.Single };
            libraryList.AddToClassList("item-config-list"); libraryList.AddToClassList("editor-button-list");
            libraryList.makeItem = () =>
            {
                var row = new VisualElement();
                var content = new VisualElement(); content.AddToClassList("editor-button-item");
                content.Add(new Label());
                var key = new Label(); key.AddToClassList("item-config-key"); content.Add(key);
                row.Add(content); return row;
            };
            libraryList.bindItem = (element, index) =>
            {
                string key = visibleKeys[index];
                string name = weaponMode ? weapons[key].DisplayName : items[key].DisplayName;
                ((Label)element[0][0]).text = DisplayName(name, key);
                ((Label)element[0][1]).text = key;
                element.tooltip = key;
            };
            libraryList.selectionChanged += selection =>
            {
                if (refreshingList) return;
                string key = selection.OfType<string>().FirstOrDefault();
                if (key == null || key == Key) return;
                if (ConfirmSwitch()) LoadDocument(weaponMode, key); else RefreshList();
            };
            library.Add(libraryList); columns.Add(library);
            previewSplit = new TwoPaneSplitView(1, 240, TwoPaneSplitViewOrientation.Vertical)
                { viewDataKey = "item-config-preview-split" };
            previewSplit.AddToClassList("item-config-details");
            inspector = new ScrollView { viewDataKey = "item-config-inspector" };
            inspector.AddToClassList("item-config-inspector"); previewSplit.Add(inspector);
            previewSplit.Add(CreatePreviewPane()); previewVisible = null;
            previewSplit.RegisterCallback<GeometryChangedEvent>(_ => SetPreviewVisible(previewEnabled));
            columns.Add(previewSplit);
            rootVisualElement.Add(columns);
            validationScroll = new ScrollView(); validationScroll.AddToClassList("item-config-validation-scroll");
            validation = new HelpBox("", HelpBoxMessageType.Error); validation.AddToClassList("item-config-validation");
            validationScroll.Add(validation); rootVisualElement.Add(validationScroll);
            RefreshPanel();
        }

        private Toolbar CreateToolbar()
        {
            var toolbar = new Toolbar(); toolbar.AddToClassList("item-config-toolbar");
            heading = new Label(); heading.AddToClassList("item-config-title"); toolbar.Add(heading);
            itemTab = new ToolbarToggle { text = "物品" };
            weaponTab = new ToolbarToggle { text = "武器定义" };
            itemTab.RegisterValueChangedCallback(_ => SwitchMode(false));
            weaponTab.RegisterValueChangedCallback(_ => SwitchMode(true));
            toolbar.Add(itemTab); toolbar.Add(weaponTab);
            previewToggle = new ToolbarToggle { text = "预览", value = previewEnabled };
            previewToggle.RegisterValueChangedCallback(evt =>
            {
                previewEnabled = evt.newValue;
                if (!previewEnabled) ClosePreview();
                RefreshPreview();
            }); toolbar.Add(previewToggle);
            toolbar.Add(new ToolbarButton(() => NewDocument(weaponMode)) { text = "新建" });
            toolbar.Add(new ToolbarButton(() => SaveDocument()) { text = "保存" });
            var more = new ToolbarMenu { text = "更多" };
            more.menu.AppendAction("重新载入", _ => ReloadDocument());
            more.menu.AppendAction("复制为新配置", _ => DuplicateDocument());
            more.menu.AppendAction("复制 JSON", _ => EditorGUIUtility.systemCopyBuffer = ConfigJson(true));
            more.menu.AppendAction("显示文件位置", _ => EditorUtility.RevealInFinder(filePath),
                _ => string.IsNullOrEmpty(filePath) ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
            toolbar.Add(more); return toolbar;
        }

        private VisualElement CreatePreviewPane()
        {
            var pane = new VisualElement(); pane.AddToClassList("item-config-preview");
            var model = new ObjectField("预览模型覆盖")
            {
                objectType = typeof(GameObject), allowSceneObjects = false, value = previewModel,
                tooltip = "仅用于当前窗口，不写入配置。留空时使用武器定义的装备预制体。"
            };
            model.AddToClassList("item-config-preview-field");
            model.RegisterValueChangedCallback(evt => { previewModel = evt.newValue as GameObject; RefreshPreview(); }); pane.Add(model);
            var controls = new Toolbar();
            controls.Add(new ToolbarButton(() => { preview?.FrameModel(); previewViewport.MarkDirtyRepaint(); })
                { text = "框选", tooltip = "框选模型并重置预览视角。" });
            previewStatus = new Label(); previewStatus.AddToClassList("item-config-preview-status"); controls.Add(previewStatus);
            pane.Add(controls);
            previewViewport = new IMGUIContainer(() => preview?.Draw(previewViewport.contentRect))
                { tooltip = "拖动旋转 · 中键平移 · 滚轮缩放。预览不会修改场景或运行时物品。" };
            previewViewport.AddToClassList("item-config-preview-viewport"); pane.Add(previewViewport); return pane;
        }

        private void RefreshPanel()
        {
            if (inspector == null) return;
            RefreshList(); inspector.Clear();
            var key = new TextField("Key") { value = Key, isDelayed = true, tooltip = "配置键对应文件名，保存后保持稳定。" };
            key.SetEnabled(string.IsNullOrEmpty(filePath));
            key.RegisterValueChangedCallback(evt => Edit("修改物品配置键", () => Key = evt.newValue, false)); inspector.Add(key);
            AddText("显示名称", weaponMode ? draft.Weapon.DisplayName : draft.Item.DisplayName, value =>
            {
                if (weaponMode) draft.Weapon.DisplayName = value; else draft.Item.DisplayName = value;
            });
            if (weaponMode) CreateWeaponFields(); else CreateItemFields();
            RefreshStatus();
        }

        private void CreateItemFields()
        {
            var toolbar = new Toolbar();
            var title = new Label("模块"); title.AddToClassList("item-config-title"); toolbar.Add(title);
            var add = new ToolbarMenu { text = "添加模块" };
            foreach (string type in new[] { "Pickup", "Weapon" })
            {
                string moduleType = type;
                add.menu.AppendAction(ModuleName(type), _ => Edit("添加物品模块", () =>
                    draft.Item.Modules.Add(new ItemModuleData { Type = moduleType })),
                    _ => draft.Item.Modules.Any(module => module.Type == moduleType)
                        ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
            }
            toolbar.Add(add); inspector.Add(toolbar);
            AddNote("模块声明物品能力；列表顺序不改变拾取或装备的结算顺序。");
            for (int i = 0; i < draft.Item.Modules.Count; i++)
            {
                int index = i;
                var module = draft.Item.Modules[i];
                var box = new VisualElement(); box.AddToClassList("item-config-module");
                var row = new VisualElement(); row.AddToClassList("item-config-module-heading");
                row.Add(new Label(ModuleName(module.Type)));
                row.Add(new Button(() => Edit("移除物品模块", () => draft.Item.Modules.RemoveAt(index))) { text = "移除" });
                box.Add(row);
                if (module.Type == "Weapon")
                {
                    box.Add(Choice("武器 Key", module.WeaponKey, weapons.Keys,
                        value => Edit("修改物品武器引用", () => module.WeaponKey = value)));
                    var open = new Button(() =>
                    {
                        if (weapons.ContainsKey(module.WeaponKey ?? "") && ConfirmSwitch()) LoadDocument(true, module.WeaponKey);
                    }) { text = "编辑武器定义" };
                    open.SetEnabled(weapons.ContainsKey(module.WeaponKey ?? "")); box.Add(open);
                }
                else if (module.Type == "Pickup")
                {
                    var audio = new TextField("拾取音效 Key")
                    {
                        value = module.AudioKey, isDelayed = true,
                        tooltip = "成功取得物品后播放的表现音效 Key；留空表示无声。默认原版物品提示使用 item.pickup。"
                    };
                    audio.RegisterValueChangedCallback(evt => Edit("修改拾取音效", () => module.AudioKey = evt.newValue, false));
                    box.Add(audio);
                    var note = new Label("允许通过拾取交互获得；候选选择、距离和遮挡由拾取系统处理。");
                    note.AddToClassList("item-config-note"); box.Add(note);
                }
                inspector.Add(box);
            }
        }

        private void CreateWeaponFields()
        {
            var kind = new EnumField("武器类型", draft.Weapon.Kind);
            kind.RegisterValueChangedCallback(evt => Edit("修改武器类型", () => draft.Weapon.Kind = (WeaponKind)evt.newValue, false));
            inspector.Add(kind);
            string prefabPath = AssetDatabase.GUIDToAssetPath(draft.Weapon.PrefabKey ?? "");
            var prefab = new ObjectField("装备预制体")
            {
                objectType = typeof(GameObject), allowSceneObjects = false,
                value = string.IsNullOrEmpty(prefabPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath)
            };
            prefab.RegisterValueChangedCallback(evt =>
            {
                string path = AssetDatabase.GetAssetPath(evt.newValue);
                Edit("修改武器预制体", () => draft.Weapon.PrefabKey = string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path));
            }); inspector.Add(prefab);
            AddText("Prefab GUID", draft.Weapon.PrefabKey, value => draft.Weapon.PrefabKey = value, true);
            inspector.Add(Choice("连携图", draft.Weapon.SkillGraphKey, graphs.Keys,
                value => Edit("修改武器连携图", () => draft.Weapon.SkillGraphKey = value, false)));
            var rate = new DoubleField("蓄力消耗倍率")
                { value = Fix64.FromRaw(draft.Weapon.ChargeStaminaRateRaw).ToDouble(), isDelayed = true };
            rate.RegisterValueChangedCallback(evt =>
            {
                try
                {
                    long raw = Fix64.FromDecimal((decimal)evt.newValue).RawValue;
                    Edit("修改武器蓄力消耗倍率", () => draft.Weapon.ChargeStaminaRateRaw = raw, false);
                }
                catch (Exception error) { rate.SetValueWithoutNotify(evt.previousValue); ShowError(error.Message); }
            }); inspector.Add(rate);
            AddNote("预制体以 GUID 保存，连携图决定武器动作。此处维护武器定义，物品通过武器 Key 引用它。");
        }

        private void AddText(string label, string value, Action<string> assign, bool refresh = false)
        {
            var field = new TextField(label) { value = value ?? "", isDelayed = true };
            field.RegisterValueChangedCallback(evt => Edit("修改" + label, () => assign(evt.newValue), refresh));
            inspector.Add(field);
        }

        private void AddNote(string text)
        {
            var note = new Label(text); note.AddToClassList("item-config-note"); inspector.Add(note);
        }

        private static PopupField<string> Choice(string label, string value, IEnumerable<string> source, Action<string> assign)
        {
            var values = source.Append(value ?? "").Append("").Distinct(StringComparer.Ordinal)
                .OrderBy(key => key, StringComparer.Ordinal).ToList();
            var field = new PopupField<string>(label, values, values.IndexOf(value ?? ""))
            {
                formatSelectedValueCallback = key => string.IsNullOrEmpty(key) ? "未选择" : key,
                formatListItemCallback = key => string.IsNullOrEmpty(key) ? "未选择" : key
            };
            field.RegisterValueChangedCallback(evt => assign(evt.newValue)); return field;
        }

        private void Edit(string name, Action change, bool refresh = true)
        {
            Undo.RecordObject(draft, name); change();
            if (refresh) RefreshPanel(); else RefreshStatus();
        }

        private void RefreshList()
        {
            if (libraryList == null) return;
            IEnumerable<string> keys = weaponMode ? weapons.Keys : items.Keys;
            visibleKeys = keys.Where(key =>
                key.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || (weaponMode ? weapons[key].DisplayName : items[key].DisplayName)?.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(key => key, StringComparer.Ordinal).ToList();
            refreshingList = true;
            libraryList.itemsSource = visibleKeys; libraryList.Rebuild();
            int index = visibleKeys.IndexOf(Key);
            libraryList.SetSelectionWithoutNotify(index < 0 ? Array.Empty<int>() : new[] { index });
            refreshingList = false;
        }

        private void RefreshStatus()
        {
            hasUnsavedChanges = newDocument || ConfigJson() != savedJson || Key != savedKey;
            if (heading == null) return;
            string name = weaponMode ? draft.Weapon.DisplayName : draft.Item.DisplayName;
            heading.text = DisplayName(name, Key) + (hasUnsavedChanges ? " *" : ""); heading.tooltip = filePath;
            itemTab.SetValueWithoutNotify(!weaponMode); weaponTab.SetValueWithoutNotify(weaponMode);
            ShowError(ValidateDocument());
            RefreshPreview();
        }

        private string ValidateDocument()
        {
            try
            {
                if (!string.IsNullOrEmpty(libraryError)) return libraryError;
                if (!string.IsNullOrEmpty(filePath))
                {
                    if (!File.Exists(filePath)) return "配置文件已被外部删除，草稿已保留；请重新载入或复制为新配置。";
                    if (File.ReadAllText(filePath) != loadedText) return "文件已被外部修改，草稿已保留；请重新载入或复制为新配置。";
                }
                SkillConfigFiles.ValidateKey(Key);
                var allItems = new Dictionary<string, ItemConfigData>(items, StringComparer.Ordinal);
                var allWeapons = new Dictionary<string, WeaponDefinitionData>(weapons, StringComparer.Ordinal);
                if (weaponMode) allWeapons[Key] = draft.Weapon; else allItems[Key] = draft.Item;
                var library = ItemConfigFiles.BuildLibrary(allItems, allWeapons);
                ItemConfigFiles.ValidateActorItems(SkillConfigFiles.LoadActors().Values, library);
                return "";
            }
            catch (Exception error) { return error.Message; }
        }

        private void ShowError(string text)
        {
            if (validation == null) return;
            validation.text = text; validation.tooltip = text;
            validationScroll.EnableInClassList("item-config-hidden", string.IsNullOrEmpty(text));
        }

        private void LoadLibrary()
        {
            try
            {
                var nextItems = ItemConfigFiles.LoadItems(); var nextWeapons = ItemConfigFiles.LoadWeapons();
                var nextGraphs = SkillConfigFiles.LoadGraphs();
                items = nextItems; weapons = nextWeapons; graphs = nextGraphs; libraryError = "";
            }
            catch (Exception error) { libraryError = "读取物品库失败：" + error.Message; }
        }

        private void SwitchMode(bool nextWeaponMode)
        {
            if (weaponMode == nextWeaponMode || !ConfirmSwitch()) { RefreshStatus(); return; }
            LoadLibrary();
            IEnumerable<string> keys = nextWeaponMode ? weapons.Keys : items.Keys;
            string first = keys.OrderBy(value => value, StringComparer.Ordinal).FirstOrDefault();
            if (first == null) NewDocument(nextWeaponMode, false); else LoadDocument(nextWeaponMode, first);
        }

        private void LoadDocument(bool isWeapon, string key)
        {
            try
            {
                SkillConfigFiles.ValidateKey(key);
                string path = Path.Combine(isWeapon ? ItemConfigFiles.WeaponsDirectory : ItemConfigFiles.ItemsDirectory, key + ".json");
                string text = File.ReadAllText(path);
                var item = isWeapon ? null : JsonUtility.FromJson<ItemConfigData>(text);
                var weapon = isWeapon ? JsonUtility.FromJson<WeaponDefinitionData>(text) : null;
                if (isWeapon ? weapon == null : item?.Modules == null || item.Modules.Any(module => module == null))
                    throw new InvalidDataException("配置缺少完整的物品模块列表或武器定义。");
                ClosePreview();
                Undo.ClearUndo(draft); weaponMode = isWeapon; Key = key; filePath = path; loadedText = text;
                if (isWeapon) draft.Weapon = weapon; else draft.Item = item;
                loaded = true; SaveBaseline(); RefreshPanel();
            }
            catch (Exception error) { RefreshList(); ShowError("打开失败：" + error.Message); }
        }

        private void NewDocument(bool isWeapon, bool confirm = true)
        {
            if (confirm && !ConfirmSwitch()) return;
            ClosePreview();
            Undo.ClearUndo(draft); weaponMode = isWeapon; filePath = ""; loadedText = "";
            Key = UniqueKey(isWeapon ? "new_weapon" : "new_item", isWeapon ? weapons.Keys : items.Keys);
            if (isWeapon) draft.Weapon = new WeaponDefinitionData { DisplayName = "新武器" };
            else draft.Item = new ItemConfigData { DisplayName = "新物品" };
            loaded = true; SaveBaseline(true); RefreshPanel();
        }

        private void DuplicateDocument()
        {
            ClosePreview();
            Undo.ClearUndo(draft);
            Key = UniqueKey(Key + "_copy", weaponMode ? weapons.Keys : items.Keys);
            filePath = ""; loadedText = "";
            SaveBaseline(true);
            RefreshPanel();
        }

        private bool SaveDocument()
        {
            try
            {
                LoadLibrary();
                string error = ValidateDocument();
                if (!string.IsNullOrEmpty(error)) throw new InvalidDataException(error);
                string directory = weaponMode ? ItemConfigFiles.WeaponsDirectory : ItemConfigFiles.ItemsDirectory;
                string path = Path.Combine(directory, Key + ".json");
                if (string.IsNullOrEmpty(filePath) && File.Exists(path)) throw new IOException("此配置键已经存在，请使用其他 Key。");
                string text = ConfigJson(true) + "\n";
                Directory.CreateDirectory(directory); File.WriteAllText(path, text);
                filePath = path; loadedText = text; SaveBaseline();
                AssetDatabase.ImportAsset(ConfigBuildProcessor.AssetDirectory + "/" + Group + "/" + Key + ".json");
                LoadLibrary(); RefreshPanel(); return true;
            }
            catch (Exception error) { ShowError("保存失败：" + error.Message); return false; }
        }

        private bool ConfirmSwitch()
        {
            if (!hasUnsavedChanges) return true;
            int choice = EditorUtility.DisplayDialogComplex("未保存的 Item 配置", "是否保存当前配置？", "保存", "不保存", "取消");
            return choice == 1 || (choice == 0 && SaveDocument());
        }

        private void ReloadDocument()
        {
            if (!ConfirmSwitch()) return;
            LoadLibrary();
            if (!string.IsNullOrEmpty(filePath)) LoadDocument(weaponMode, Key); else NewDocument(weaponMode, false);
        }

        private void SaveBaseline(bool needsSave = false)
        {
            savedJson = ConfigJson(); savedKey = Key; newDocument = needsSave; hasUnsavedChanges = needsSave;
        }
        private string ConfigJson(bool pretty = false) => weaponMode ? JsonUtility.ToJson(draft.Weapon, pretty) : JsonUtility.ToJson(draft.Item, pretty);
        private static string DisplayName(string name, string key) => string.IsNullOrWhiteSpace(name) ? key : name;
        private static string ModuleName(string type) => type == "Pickup" ? "可拾取" : type == "Weapon" ? "武器" : type;

        private static string UniqueKey(string seed, IEnumerable<string> source)
        {
            var keys = new HashSet<string>(source, StringComparer.Ordinal);
            string value = seed; int suffix = 1;
            while (keys.Contains(value)) value = seed + "_" + suffix++;
            return value;
        }

        private void RefreshPreview(bool force = false)
        {
            if (previewViewport == null) return;
            SetPreviewVisible(previewEnabled);
            previewToggle?.SetValueWithoutNotify(previewEnabled);
            if (!previewEnabled || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                ClosePreview();
                if (previewStatus != null) previewStatus.text = "Play 期间暂停物品预览。";
                return;
            }
            try
            {
                GameObject asset = previewModel;
                if (asset == null)
                {
                    string guid = weaponMode ? draft.Weapon.PrefabKey : "";
                    if (!weaponMode)
                    {
                        string weaponKey = draft.Item.Modules.FirstOrDefault(module => module.Type == "Weapon")?.WeaponKey;
                        if (weaponKey != null && weapons.TryGetValue(weaponKey, out var weapon)) guid = weapon.PrefabKey;
                    }
                    string path = AssetDatabase.GUIDToAssetPath(guid ?? "");
                    asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
                preview ??= new ItemConfigPreview(); preview.Refresh(asset, force);
                previewStatus.text = asset == null ? "无可预览模型；可在上方指定窗口预览模型。" : preview.Status;
                previewStatus.tooltip = previewStatus.text; previewViewport.MarkDirtyRepaint();
            }
            catch (Exception error)
            {
                ClosePreview(); previewStatus.text = "预览失败：" + error.Message; previewStatus.tooltip = previewStatus.text;
            }
        }

        private void SetPreviewVisible(bool visible)
        {
            if (previewSplit?.fixedPane == null || previewVisible == visible) return;
            previewVisible = visible;
            if (visible) previewSplit.UnCollapse(); else previewSplit.CollapseChild(1);
        }

        private void ClosePreview() { preview?.Dispose(); preview = null; }
        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) ClosePreview();
            if (state == PlayModeStateChange.EnteredEditMode) RefreshPreview();
        }
        private void OnProjectChanged() { LoadLibrary(); RefreshList(); RefreshStatus(); RefreshPreview(true); }
        private void OnUndoRedo() => RefreshPanel();
        public override void SaveChanges() { if (SaveDocument()) base.SaveChanges(); }
        public override void DiscardChanges()
        {
            Undo.ClearUndo(draft); Key = savedKey; newDocument = false;
            if (weaponMode) draft.Weapon = JsonUtility.FromJson<WeaponDefinitionData>(savedJson);
            else draft.Item = JsonUtility.FromJson<ItemConfigData>(savedJson);
            RefreshPanel(); base.DiscardChanges();
        }
    }
}
