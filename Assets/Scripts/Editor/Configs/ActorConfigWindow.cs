using Zelda.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Zelda.Editor.Skills;
using Zelda.Editor.Items;
using Zelda.Editor.Physics;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Editor.Configs
{
    public sealed class ActorConfigWindow : EditorWindow
    {
        private static string DefaultFolder => Zelda.Editor.Catalogs.ConfigBuildProcessor.ConfigDirectory + "/Actors";
        private const string StylePath = "Assets/Scripts/Editor/Configs/ActorConfigWindow.uss";

        private enum ActorGroup { Characters, OneHanded, TwoHanded, Spears, Items, SceneObjects, Other }

        private sealed class ActorEntry
        {
            public readonly string Path, Name, Tooltip;
            public readonly ActorGroup Group;

            public ActorEntry(string path, string name, ActorGroup group, string error = "")
            {
                Path = path;
                Name = name;
                Group = group;
                Tooltip = string.IsNullOrEmpty(error) ? path : path + "\n" + error;
            }
        }

        private sealed class ComponentOption
        {
            public readonly string Type;
            public readonly string Label;
            public readonly string Description;
            public readonly ActorCompGroup Group;
            public readonly string[] Dependencies;
            public readonly MemberInfo[] Members;
            private readonly Type componentType;
            private MonoScript script;

            public MonoScript Script => script != null ? script : script = AssetDatabase.FindAssets($"t:MonoScript {componentType.Name}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<MonoScript>)
                .FirstOrDefault(value => value != null && value.GetClass() == componentType);

            public ComponentOption(Type componentType, ActorCompAttribute metadata)
            {
                this.componentType = componentType;
                Type = componentType.Name;
                Label = metadata.Label;
                Description = metadata.Description;
                Group = metadata.Group;
                Dependencies = metadata.Dependencies.Select(type => type.Name).ToArray();
                var fields = componentType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(field => !field.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
                    .OrderBy(field => field.MetadataToken);
                var properties = componentType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                    .Where(property => property.GetMethod != null && property.GetMethod.IsPublic
                        && property.GetIndexParameters().Length == 0)
                    .OrderBy(property => property.MetadataToken);
                Members = fields.Cast<MemberInfo>().Concat(properties).ToArray();
            }
        }

        // 每次脚本重载后建立一次缓存；不在界面刷新时反射扫描。
        // 添加菜单按簇分类；簇顺序由枚举决定，配置列表仅决定同簇组件的顺序。
        [NoAutoStaticsCleanup]
        private static readonly ComponentOption[] Options = TypeCache.GetTypesWithAttribute<ActorCompAttribute>()
            .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
                && typeof(IActorComp).IsAssignableFrom(type))
            .Select(type => new ComponentOption(type, type.GetCustomAttribute<ActorCompAttribute>(false)))
            .OrderBy(option => option.Type, StringComparer.Ordinal)
            .ToArray();

        [NoAutoStaticsCleanup]
        private static readonly ActorCompGroup[] Groups = (ActorCompGroup[])Enum.GetValues(typeof(ActorCompGroup));

        [SerializeField] private ActorConfig _config = new();
        [SerializeField] private string _filePath = "";
        [SerializeField] private int _selectedComponent;
        [SerializeField] private string _search = "";
        private string _savedJson = "";
        private List<ActorEntry> actorEntries = new();
        private readonly RootProc root = new RootProc();

        private Label configTitle;
        private ToolbarMenu actorType;
        private ToolbarButton saveButton, removeButton;
        private readonly Dictionary<ActorGroup, ListView> actorLists = new();
        private bool refreshingActors;
        private readonly Dictionary<ActorCompGroup, ListView> componentLists = new();
        private bool refreshingComponents;
        private VisualElement inspector;
        private VisualElement dependencies;
        private HelpBox validationMessage;
        private ToolbarToggle previewToggle;
        private ActorConfigPreview preview;
        private TwoPaneSplitView previewSplit;
        private IMGUIContainer previewViewport;
        private Label previewStatus;
        [SerializeField] private bool previewEnabled = true;
        private bool? previewVisible;

        internal ActorConfig Config => _config;
        internal string ConfigPath => _filePath;
        internal string ConfigName => string.IsNullOrEmpty(_filePath) ? "新建 Actor" : Path.GetFileNameWithoutExtension(_filePath);
        internal string SelectedComponentType => _selectedComponent >= 0 ? _config.Components[_selectedComponent].Type : "";

        [MenuItem("Tools/Zelda/Actor 配置")]
        public static void OpenWindow() => GetWindow<ActorConfigWindow>().Show();

        private void OnEnable()
        {
            titleContent = new GUIContent("Actor 配置");
            minSize = new Vector2(720, 360);
            saveChangesMessage = "Actor 配置有未保存的修改。";
            if (!hasUnsavedChanges && string.IsNullOrEmpty(_savedJson)) _savedJson = JsonUtility.ToJson(_config);
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            ClosePreview();
        }
        private void OnDestroy() => root.Dispose();

        public void CreateGUI()
        {
            var content = rootVisualElement;
            content.Clear();
            content.AddToClassList("actor-config-window");
            content.AddToClassList("editor-button-controls");
            content.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            content.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Scripts/Editor/Styles/EditorButtons.uss"));
            content.Add(CreateToolbar());
            var columns = new TwoPaneSplitView(0, 180, TwoPaneSplitViewOrientation.Horizontal)
                { viewDataKey = "actor-config-columns" };
            columns.AddToClassList("actor-config-split");
            columns.Add(CreateActorPane());
            var details = new TwoPaneSplitView(0, 250, TwoPaneSplitViewOrientation.Horizontal)
                { viewDataKey = "actor-config-details" };
            details.AddToClassList("actor-config-split");
            details.Add(CreateComponentPane());
            previewSplit = new TwoPaneSplitView(1, 240, TwoPaneSplitViewOrientation.Vertical)
                { viewDataKey = "actor-config-preview-split" };
            previewSplit.AddToClassList("actor-config-split");
            previewSplit.AddToClassList("actor-config-inspector");
            previewSplit.Add(CreateInspectorPane());
            previewSplit.Add(CreatePreviewPane());
            previewVisible = null;
            previewSplit.RegisterCallback<GeometryChangedEvent>(_ => SetPreviewVisible(preview != null));
            details.Add(previewSplit);
            columns.Add(details);
            content.Add(columns);
            validationMessage = new HelpBox("", HelpBoxMessageType.Error) { name = "validation" };
            validationMessage.AddToClassList("actor-config-validation");
            content.Add(validationMessage);
            RefreshLibrary();
            RefreshPanel();
        }

        private Toolbar CreateToolbar()
        {
            var toolbar = new Toolbar();
            configTitle = new Label();
            configTitle.AddToClassList("actor-config-title");
            toolbar.Add(configTitle);
            actorType = new ToolbarMenu { name = "actorType" };
            foreach (string name in root.Actors.Creators.Keys)
                actorType.menu.AppendAction(name, _ =>
                {
                    Undo.RecordObject(this, "修改 Actor 类型");
                    _config.ClassName = name;
                    Changed();
                }, _ => _config.ClassName == name ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            toolbar.Add(actorType);
            previewToggle = new ToolbarToggle { text = "预览", name = "modelPreview", tooltip = "在面板中显示模型与碰撞体" };
            previewToggle.RegisterValueChangedCallback(evt =>
            {
                previewEnabled = evt.newValue;
                if (evt.newValue) RefreshPreview(open: true);
                else ClosePreview();
            });
            toolbar.Add(previewToggle);
            saveButton = new ToolbarButton(() => TrySave(false)) { text = "保存", name = "save" };
            toolbar.Add(saveButton);
            var more = new ToolbarMenu { text = "更多", name = "more" };
            more.menu.AppendAction("另存为…", _ => TrySave(true));
            more.menu.AppendAction("复制 JSON", _ => EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(_config, true));
            more.menu.AppendAction("显示文件位置", _ => EditorUtility.RevealInFinder(_filePath),
                _ => string.IsNullOrEmpty(_filePath) ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
            toolbar.Add(more);
            return toolbar;
        }

        private VisualElement CreateActorPane()
        {
            var pane = CreatePane("Actor", "actor-config-actors");
            var header = (Toolbar)pane[0];
            header.Add(new ToolbarSpacer { flex = true });
            header.Add(new ToolbarButton(RefreshLibrary) { text = "刷新", tooltip = "刷新配置列表" });
            var search = new ToolbarSearchField { name = "configSearch" };
            search.SetValueWithoutNotify(_search);
            search.RegisterValueChangedCallback(evt => { _search = evt.newValue; RefreshLibrary(); });
            search.AddToClassList("actor-config-search");
            pane.Add(search);
            var scroll = new ScrollView { name = "configs", viewDataKey = "actor-config-library-scroll" };
            scroll.AddToClassList("actor-config-list");
            actorLists.Clear();
            foreach (ActorGroup group in Enum.GetValues(typeof(ActorGroup)))
            {
                var foldout = new Foldout
                {
                    text = GroupLabel(group), value = true,
                    viewDataKey = "actor-config-library-group-" + group
                };
                foldout.AddToClassList("actor-config-component-group");
                var list = new ListView
                {
                    name = "configs-" + group, fixedItemHeight = 32,
                    selectionType = SelectionType.Single
                };
                list.AddToClassList("actor-config-group-list");
                list.AddToClassList("editor-button-list");
                list.makeItem = CreateListItem;
                list.bindItem = (element, index) =>
                {
                    var entry = ((List<ActorEntry>)list.itemsSource)[index];
                    ((Label)element[0]).text = entry.Name;
                    element.tooltip = entry.Tooltip;
                };
                list.selectionChanged += items =>
                {
                    if (refreshingActors) return;
                    string path = items.OfType<ActorEntry>().FirstOrDefault()?.Path;
                    if (path == null || path == _filePath) return;
                    if (ConfirmSwitch()) LoadConfig(path);
                    else SelectConfigFile();
                };
                actorLists.Add(group, list);
                foldout.Add(list);
                scroll.Add(foldout);
            }
            pane.Add(scroll);
            var footer = new Toolbar();
            footer.Add(new ToolbarButton(NewConfig) { text = "新建", name = "new" });
            footer.Add(new ToolbarButton(OpenConfig) { text = "打开…", name = "open" });
            pane.Add(footer);
            return pane;
        }

        private VisualElement CreateComponentPane()
        {
            var pane = CreatePane("组件", "actor-config-components");
            var scroll = new ScrollView { name = "components", viewDataKey = "actor-config-component-scroll" };
            scroll.AddToClassList("actor-config-component-scroll");
            componentLists.Clear();
            foreach (ActorCompGroup group in Groups)
            {
                var foldout = new Foldout
                {
                    text = GroupLabel(group), value = true,
                    viewDataKey = "actor-config-component-group-" + group
                };
                foldout.AddToClassList("actor-config-component-group");
                var list = new ListView
                {
                    name = "components-" + group, fixedItemHeight = 32,
                    selectionType = SelectionType.Single, reorderable = true,
                    reorderMode = ListViewReorderMode.Simple
                };
                list.AddToClassList("actor-config-group-list");
                list.AddToClassList("editor-button-list");
                list.makeItem = CreateListItem;
                list.bindItem = (element, index) =>
                {
                    int configIndex = ((List<int>)list.itemsSource)[index];
                    var option = Options.First(o => o.Type == _config.Components[configIndex].Type);
                    ((Label)element[0]).text = $"{configIndex}: {option.Label}";
                    element.tooltip = option.Description + "\n" + option.Type;
                };
                list.selectionChanged += _ =>
                {
                    if (refreshingComponents) return;
                    _selectedComponent = list.selectedIndex < 0 ? -1 : ((List<int>)list.itemsSource)[list.selectedIndex];
                    foreach (var other in componentLists.Values)
                        if (other != list) other.SetSelectionWithoutNotify(Array.Empty<int>());
                    UpdateComponentActions();
                    RefreshInspector();
                    if (SelectedComponentType == nameof(PrefabComp) || PhysicsConfigGUI.IsPhysics(SelectedComponentType)
                        || SelectedComponentType == nameof(HurtboxComp))
                        RefreshPreview(open: true);
                    else previewViewport?.MarkDirtyRepaint();
                };
                list.itemIndexChanged += (from, to) => MoveComponent(group, from, to);
                componentLists.Add(group, list);
                foldout.Add(list);
                scroll.Add(foldout);
            }
            pane.Add(scroll);
            var footer = new Toolbar();
            removeButton = new ToolbarButton(RemoveComponent) { text = "−", tooltip = "移除组件", name = "remove" };
            footer.Add(removeButton);
            footer.Add(new ToolbarSpacer { flex = true });
            var add = new ToolbarMenu { text = "添加", name = "addComponent" };
            foreach (ActorCompGroup group in Groups)
                foreach (ComponentOption option in Options.Where(option => option.Group == group))
                    add.menu.AppendAction(GroupLabel(group) + "/" + option.Label, _ => AddComponent(option),
                        _ => _config.Components.Any(c => c.Type == option.Type) ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
            footer.Add(add);
            pane.Add(footer);
            return pane;
        }

        private static string GroupLabel(ActorCompGroup group) => group switch
        {
            ActorCompGroup.Basic => "基础数据",
            ActorCompGroup.InputAndAction => "输入与动作",
            ActorCompGroup.Skills => "技能执行",
            ActorCompGroup.MovementAndPhysics => "移动与物理",
            ActorCompGroup.Combat => "战斗交互",
            _ => group.ToString()
        };

        private static string GroupLabel(ActorGroup group) => group switch
        {
            ActorGroup.Characters => "角色",
            ActorGroup.OneHanded => "单手武器",
            ActorGroup.TwoHanded => "双手武器",
            ActorGroup.Spears => "长枪",
            ActorGroup.Items => "其他物品",
            ActorGroup.SceneObjects => "场景物件",
            _ => "其他 Actor"
        };

        private List<int> ComponentIndices(ActorCompGroup group) => Enumerable.Range(0, _config.Components.Count)
            .Where(index => Options.First(option => option.Type == _config.Components[index].Type).Group == group).ToList();

        private void RefreshComponentLists()
        {
            refreshingComponents = true;
            try
            {
                foreach (var entry in componentLists)
                {
                    var indices = ComponentIndices(entry.Key);
                    var list = entry.Value;
                    list.itemsSource = indices;
                    // 每簇完整展开内容，由外层 ScrollView 统一滚动。
                    list.style.height = indices.Count * list.fixedItemHeight;
                    list.Rebuild();
                    int selected = indices.IndexOf(_selectedComponent);
                    list.SetSelectionWithoutNotify(selected < 0 ? Array.Empty<int>() : new[] { selected });
                    var foldout = list.GetFirstAncestorOfType<Foldout>();
                    foldout.text = GroupLabel(entry.Key) + "（" + indices.Count + "）";
                    foldout.EnableInClassList("actor-config-hidden", indices.Count == 0);
                }
            }
            finally { refreshingComponents = false; }
        }

        private VisualElement CreateInspectorPane()
        {
            var pane = CreatePane("组件参数", "actor-config-inspector");
            var scroll = new ScrollView { name = "parameters", viewDataKey = "actor-config-inspector-scroll" };
            scroll.AddToClassList("actor-config-parameters");
            inspector = new VisualElement(); inspector.AddToClassList("actor-config-fields");
            scroll.Add(inspector);
            dependencies = new VisualElement { name = "dependencies" };
            dependencies.AddToClassList("actor-config-dependencies");
            scroll.Add(dependencies);
            pane.Add(scroll);
            return pane;
        }

        private VisualElement CreatePreviewPane()
        {
            var pane = CreatePane("预览", "actor-config-preview");
            var toolbar = (Toolbar)pane[0];
            toolbar.Add(new ToolbarSpacer { flex = true });
            toolbar.Add(new ToolbarButton(() => { preview?.FrameModel(); previewViewport.MarkDirtyRepaint(); })
                { text = "框选", tooltip = "框选模型与碰撞体，重置视角" });
            previewViewport = new IMGUIContainer(() =>
            {
                preview?.Draw(previewViewport.contentRect);
                if (previewStatus != null) previewStatus.text = preview?.Status ?? "";
            })
            {
                name = "actorPreview",
                tooltip = "拖动旋转 · 中键平移 · 滚轮缩放。选中碰撞体时左键拖手柄，Alt + 左键旋转视角。"
            };
            previewViewport.AddToClassList("actor-config-preview-viewport"); pane.Add(previewViewport);
            previewStatus = new Label(); previewStatus.AddToClassList("actor-config-preview-status"); pane.Add(previewStatus);
            return pane;
        }

        private static VisualElement CreateListItem()
        {
            var item = new VisualElement();
            var label = new Label();
            label.AddToClassList("editor-button-item");
            item.Add(label);
            return item;
        }

        private static VisualElement CreatePane(string title, string className)
        {
            var pane = new VisualElement();
            pane.AddToClassList("actor-config-pane"); pane.AddToClassList(className);
            var toolbar = new Toolbar(); toolbar.Add(new Label(title)); pane.Add(toolbar);
            return pane;
        }

        private void RefreshInspector()
        {
            inspector.Clear(); dependencies.Clear();
            if (_selectedComponent < 0)
            {
                inspector.Add(new Label("选择一个组件"));
                return;
            }
            CompConfig component = _config.Components[_selectedComponent];
            ComponentOption option = Options.First(o => o.Type == component.Type);
            AddSection(inspector, option.Label).tooltip = option.Type;
            if (!string.IsNullOrEmpty(option.Description))
            {
                var description = new Label(option.Description);
                description.AddToClassList("actor-config-description"); inspector.Add(description);
            }
            if (component.Type == nameof(MoveComp)) AddMovementConfig(component);
            else if (component.Type == nameof(PlayerComp)) AddPlayerConfig(component);
            else if (component.Type == nameof(PlayerSkillComp)) AddPlayerSkillConfig(component);
            else if (component.Type == nameof(PrefabComp)) AddPrefabConfig(component);
            else if (component.Type == nameof(SkillComp))
                inspector.Add(new HelpBox("角色不绑定固定连携图；装备武器时加载武器配置中的连携图，卸装后移除。", HelpBoxMessageType.Info));
            else if (component.Type == nameof(ItemComp)) AddItemConfig(component);
            else if (component.Type == nameof(InventoryComp)) AddInventoryConfig(component);
            else if (component.Type == nameof(CombatStateComp)) AddCombatStateConfig(component);
            else if (component.Type == nameof(HurtboxComp)) AddHurtboxConfig(component);
            else if (PhysicsConfigGUI.IsPhysics(component.Type)) AddPhysicsConfig(component);
            AddRuntimeMembers(option);
            AddSection(dependencies, "依赖组件");
            if (option.Dependencies.Length == 0) dependencies.Add(new Label("无"));
            foreach (string dependency in option.Dependencies)
            {
                ComponentOption dependencyOption = Options.FirstOrDefault(o => o.Type == dependency);
                bool added = _config.Components.Any(c => c.Type == dependency);
                var row = new VisualElement(); row.AddToClassList("actor-config-dependency");
                var reference = new ObjectField(dependencyOption?.Label ?? dependency)
                {
                    objectType = typeof(MonoScript), allowSceneObjects = false,
                    value = dependencyOption?.Script, tooltip = dependency
                };
                reference.SetEnabled(false);
                row.Add(reference);
                var status = new Label(added ? "已添加" : "缺失"); status.AddToClassList("actor-config-dependency-status"); row.Add(status);
                dependencies.Add(row);
            }
        }

        private void AddHurtboxConfig(CompConfig component)
        {
            var config = component.Hurtbox ?? new HurtboxConfig();
            void Edit(Action<HurtboxConfig> change)
            {
                var copy = JsonUtility.FromJson<HurtboxConfig>(JsonUtility.ToJson(component.Hurtbox ?? new HurtboxConfig()));
                change(copy); Undo.RecordObject(this, "修改受击体"); component.Hurtbox = copy;
            }
            var shapes = PhysicsConfigFiles.LoadShapes();
            string prefabKey = _config.Components.FirstOrDefault(c => c.Type == nameof(PrefabComp))?.Prefab?.PrefabKey ?? "";
            string path = AssetDatabase.GUIDToAssetPath(prefabKey);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var anchors = new List<string> { "" };
            if (prefab != null) anchors.AddRange(prefab.GetComponentsInChildren<Transform>(true).Where(t => t != prefab.transform).Select(t => AnimationUtility.CalculateTransformPath(t, prefab.transform)));
            for (int i = 0; i < config.Bodies.Count; i++)
            {
                int index = i; var body = config.Bodies[i];
                var fold = new Foldout { text = string.IsNullOrEmpty(body.Name) ? "受击体 " + (i + 1) : body.Name, value = true };
                inspector.Add(fold);
                AddField(fold, new TextField("名称") { isDelayed = true }, body.Name, v => Edit(c => c.Bodies[index].Name = v));
                var keys = new List<string> { "" }; keys.AddRange(shapes.Keys.OrderBy(x => x, StringComparer.Ordinal));
                if (!keys.Contains(body.ShapeKey)) keys.Add(body.ShapeKey);
                AddField(fold, new PopupField<string>("形状", keys, keys.IndexOf(body.ShapeKey)), body.ShapeKey, v => Edit(c => c.Bodies[index].ShapeKey = v));
                fold.Add(new Button(() => PhysicsShapeEditorWindow.Open(body.ShapeKey)) { text = "编辑形状库" });
                var paths = new List<string>(anchors); if (!paths.Contains(body.AnchorPath)) paths.Add(body.AnchorPath);
                AddField(fold, new PopupField<string>("骨骼挂点", paths, paths.IndexOf(body.AnchorPath)), body.AnchorPath, v => Edit(c => c.Bodies[index].AnchorPath = v));
                AddField(fold, new Toggle("跟随位置"), body.FollowPosition, v => Edit(c => c.Bodies[index].FollowPosition = v));
                AddField(fold, new Toggle("跟随旋转"), body.FollowRotation, v => Edit(c => c.Bodies[index].FollowRotation = v));
                AddField(fold, PhysicsLayerSettings.CreateMaskField("所属交互层", body.Categories), unchecked((int)body.Categories), v => Edit(c => c.Bodies[index].Categories = unchecked((uint)v)));
                AddField(fold, new Toggle("启用"), body.Enabled, v => Edit(c => c.Bodies[index].Enabled = v));
                fold.Add(new Button(() => { Edit(c => c.Bodies.RemoveAt(index)); Changed(true); RefreshInspector(); }) { text = "移除受击体" });
            }
            inspector.Add(new Button(() => { Edit(c => c.Bodies.Add(new HurtboxBindingData())); Changed(true); RefreshInspector(); }) { text = "添加受击体" });
        }

        private void AddCombatStateConfig(CompConfig component)
        {
            var config = component.CombatState ?? new CombatStateConfig();
            var choices = new List<string> { "" };
            choices.AddRange(SkillConfigFiles.LoadSkills().Keys.OrderBy(key => key, StringComparer.Ordinal));

            void Edit(Action<CombatStateConfig> apply)
            {
                var copy = JsonUtility.FromJson<CombatStateConfig>(JsonUtility.ToJson(component.CombatState ?? new CombatStateConfig()));
                apply(copy); copy.Validate();
                Undo.RecordObject(this, "修改战斗状态配置");
                component.CombatState = copy;
            }
            void AddSkill(string label, string selected, Action<CombatStateConfig, string> apply, string tooltip = "")
            {
                var skillChoices = new List<string>(choices);
                if (!skillChoices.Contains(selected)) skillChoices.Add(selected);
                AddField(inspector, new PopupField<string>(label, skillChoices, skillChoices.IndexOf(selected)) { tooltip = tooltip },
                    selected, value => Edit(copy => apply(copy, value)));
            }

            AddSection(inspector, "生命与体力");
            AddDouble(inspector, "最大生命", config.MaxHealthRaw, raw => Edit(value => value.MaxHealthRaw = raw));
            AddDouble(inspector, "最大体力", config.MaxStaminaRaw, raw => Edit(value => value.MaxStaminaRaw = raw),
                "设为零时不提供可消耗体力。");
            AddDouble(inspector, "体力恢复（点/秒）", config.StaminaRecoveryPerSecondRaw,
                raw => Edit(value => value.StaminaRecoveryPerSecondRaw = raw));
            AddField(inspector, new IntegerField("恢复等待（Tick）") { isDelayed = true,
                tooltip = "最近一次消耗体力后，等待多少Tick开始恢复；每秒64Tick。" },
                config.StaminaRecoveryDelayTicks, value => Edit(copy => copy.StaminaRecoveryDelayTicks = value));
            AddField(inspector, new IntegerField("耗尽恢复等待（Tick）") { isDelayed = true },
                config.StaminaEmptyRecoveryDelayTicks, value => Edit(copy => copy.StaminaEmptyRecoveryDelayTicks = value));
            AddSection(inspector, "受击反应");
            AddSkill("普通受击技能", config.HitSkillKey, (value, selected) => value.HitSkillKey = selected,
                "独立于武器连携图执行，空手时也可受击。");
            AddSkill("击飞技能", config.LaunchSkillKey, (value, selected) => value.LaunchSkillKey = selected,
                "选择等待接地完成的技能；为空时使用普通受击。");
            AddSkill("起身技能", config.GetUpSkillKey, (value, selected) => value.GetUpSkillKey = selected,
                "击飞接地后执行的独立起身技能。");
            AddField(inspector, new Toggle("面向攻击来源"), config.FaceSource,
                value => Edit(copy => copy.FaceSource = value));
        }

        private void AddMovementConfig(CompConfig component)
        {
            AddDouble(inspector, "移动速度（米/秒）", (component.Movement ?? new MoveConfig()).SpeedRaw, raw =>
            {
                if (raw < 0) throw new ArgumentOutOfRangeException(nameof(raw), "移动速度不能小于零。");
                Undo.RecordObject(this, "修改移动速度");
                component.Movement = new MoveConfig { SpeedRaw = raw };
            });
        }

        private void AddPlayerConfig(CompConfig component)
        {
            var movement = (component.Player ?? new PlayerConfig()).Movement;
            void Edit(Action<PlayerMoveConfig> change)
            {
                var copy = (component.Player ?? new PlayerConfig()).Movement.Clone();
                change(copy); copy.Validate();
                Undo.RecordObject(this, "修改玩家移动参数");
                component.Player ??= new PlayerConfig(); component.Player.Movement = copy;
            }
            AddSection(inspector, "走跑速度（米/秒）");
            AddDouble(inspector, "行走速度", movement.WalkSpeedRaw, raw => Edit(value => value.WalkSpeedRaw = raw));
            AddDouble(inspector, "跑步速度", movement.RunSpeedRaw, raw => Edit(value => value.RunSpeedRaw = raw));
            AddSection(inspector, "体力消耗（点/秒）");
            AddDouble(inspector, "跑步消耗", movement.RunStaminaPerSecondRaw,
                raw => Edit(value => value.RunStaminaPerSecondRaw = raw), "目标速度超过行走上限时消耗；走路免费，耗尽后限制为走路。");
            AddDouble(inspector, "跑跳消耗", movement.RunJumpStaminaPerSecondRaw,
                raw => Edit(value => value.RunJumpStaminaPerSecondRaw = raw), "跑步起跳后在空中持续消耗，普通跳跃免费。");
            AddSection(inspector, "速度响应（米/秒²）");
            AddDouble(inspector, "加速度", movement.AccelerationRaw, raw => Edit(value => value.AccelerationRaw = raw));
            AddDouble(inspector, "减速度", movement.BrakingRaw, raw => Edit(value => value.BrakingRaw = raw));
            AddDouble(inspector, "反向加速度", movement.ReversalAccelerationRaw, raw => Edit(value => value.ReversalAccelerationRaw = raw));
            AddSection(inspector, "跳跃与下落");
            AddDouble(inspector, "跳跃高度（米）", movement.JumpHeightRaw, raw => Edit(value => value.JumpHeightRaw = raw));
            AddDouble(inspector, "重力（米/秒²）", movement.GravityRaw, raw => Edit(value => value.GravityRaw = raw));
            AddDouble(inspector, "最大下落速度（米/秒）", movement.TerminalFallSpeedRaw, raw => Edit(value => value.TerminalFallSpeedRaw = raw));
        }

        private void AddPlayerSkillConfig(CompConfig component)
        {
            var config = component.PlayerSkills ?? new PlayerSkillConfig();
            void Edit(Action<PlayerSkillConfig> change)
            {
                var copy = JsonUtility.FromJson<PlayerSkillConfig>(JsonUtility.ToJson(component.PlayerSkills ?? new PlayerSkillConfig()));
                change(copy);
                copy.Validate();
                Undo.RecordObject(this, "修改玩家动作条件");
                component.PlayerSkills = copy;
            }
            AddDouble(inspector, "自动收刀速度（米/秒）", config.AutoSheathSpeedRaw,
                raw => Edit(value => value.AutoSheathSpeedRaw = raw), "移动速度达到此值时触发自动收刀，并用于选择跑步攻击。");
            AddDouble(inspector, "移动请求阈值", config.MoveInputThresholdRaw,
                raw => Edit(value => value.MoveInputThresholdRaw = raw), "移动输入幅度超过此值时，满足动作图中的移动请求条件。");
            AddSection(inspector, "接地预测");
            AddDouble(inspector, "预测时间（秒）", config.LandingPredictionTimeRaw,
                raw => Edit(value => value.LandingPredictionTimeRaw = raw), "沿当前速度和重力预测轨迹；时间或半径为0时关闭。");
            AddDouble(inspector, "预测半径（米）", config.LandingPredictionRadiusRaw,
                raw => Edit(value => value.LandingPredictionRadiusRaw = raw), "从角色根位置扫掠球体，复用角色控制器的阻挡层，不检测传感器。");
        }

        private void AddPrefabConfig(CompConfig component)
        {
            string key = component.Prefab?.PrefabKey ?? "";
            string path = AssetDatabase.GUIDToAssetPath(key);
            var prefab = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
            AddField(inspector, new ObjectField("预制体") { objectType = typeof(GameObject), allowSceneObjects = false },
                (UnityEngine.Object)prefab, value =>
                {
                    var selected = (GameObject)value;
                    if (selected != null && !PrefabUtility.IsPartOfPrefabAsset(selected))
                        throw new ArgumentException("请选择 Project 窗口中的预制体资源。");
                    Undo.RecordObject(this, "修改预制体");
                    component.Prefab = new PrefabConfig { PrefabKey = selected == null ? ""
                        : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(selected)) };
                }, rebuildInspector: true);
            if (!string.IsNullOrEmpty(key) && prefab == null)
                inspector.Add(new HelpBox("预制体资源未找到，请重新选择。", HelpBoxMessageType.Warning));
        }

        private void AddItemConfig(CompConfig component)
        {
            var items = ItemConfigFiles.LoadItems();
            string selected = component.Item?.ItemKey ?? "";
            var choices = new List<string> { "" };
            choices.AddRange(items.Keys.OrderBy(key => key, StringComparer.Ordinal));
            if (!choices.Contains(selected)) choices.Add(selected);
            string Format(string key)
            {
                if (string.IsNullOrEmpty(key)) return "未选择";
                if (!items.TryGetValue(key, out var item)) return key + "（未找到）";
                return string.IsNullOrEmpty(item.DisplayName) ? key : key + " · " + item.DisplayName;
            }
            AddSection(inspector, "地面物品");
            AddField(inspector, new PopupField<string>("物品 Key", choices, choices.IndexOf(selected), Format, Format),
                selected, value =>
                {
                    Undo.RecordObject(this, "修改物品引用");
                    component.Item = new ItemComponentConfig { ItemKey = value };
                }, rebuildInspector: true);
            var open = new Button(() => ItemConfigWindow.OpenItem(component.Item.ItemKey)) { text = "打开物品配置" };
            open.SetEnabled(!string.IsNullOrEmpty(selected) && items.ContainsKey(selected));
            inspector.Add(open);
            if (!string.IsNullOrEmpty(selected) && !items.ContainsKey(selected))
                inspector.Add(new HelpBox("物品定义不存在，请重新选择或创建。", HelpBoxMessageType.Warning));
        }

        private void AddInventoryConfig(CompConfig component)
        {
            var config = component.Inventory ?? new InventoryConfig();
            void Edit(Action<InventoryConfig> apply)
            {
                var copy = JsonUtility.FromJson<InventoryConfig>(JsonUtility.ToJson(component.Inventory ?? new InventoryConfig()));
                apply(copy); copy.Validate();
                Undo.RecordObject(this, "修改物品拾取配置");
                component.Inventory = copy;
            }
            AddSection(inspector, "拾取范围");
            AddDouble(inspector, "水平距离（米）", config.ReachRaw, raw => Edit(copy => copy.ReachRaw = raw));
            AddDouble(inspector, "高度差（米）", config.VerticalReachRaw, raw => Edit(copy => copy.VerticalReachRaw = raw));
        }

        private void AddPhysicsConfig(CompConfig component)
        {
            if (component.Type == nameof(BoxColliderComp))
            {
                var box = component.BoxCollider ?? new BoxColliderConfig();
                void Edit(Action<BoxColliderConfig> change)
                {
                    var copy = (component.BoxCollider ?? new BoxColliderConfig()).Clone();
                    change(copy); copy.Validate();
                    Undo.RecordObject(this, "修改盒碰撞体"); component.BoxCollider = copy;
                }
                AddField(inspector, new Toggle("启用碰撞"), box.Enabled, value => Edit(copy => copy.Enabled = value));
                AddField(inspector, PhysicsLayerSettings.CreateMaskField("所属交互层", box.Categories),
                    unchecked((int)box.Categories), value => Edit(copy => copy.Categories = unchecked((uint)value)));
                AddField(inspector, new Vector3Field("中心（米）"), PhysicsConfigGUI.Vector(box.CenterXRaw, box.CenterYRaw, box.CenterZRaw),
                    value => Edit(copy => SetVector(value, ref copy.CenterXRaw, ref copy.CenterYRaw, ref copy.CenterZRaw)));
                AddField(inspector, new Vector3Field("尺寸（米）"), PhysicsConfigGUI.Vector(box.SizeXRaw, box.SizeYRaw, box.SizeZRaw),
                    value => Edit(copy => SetVector(value, ref copy.SizeXRaw, ref copy.SizeYRaw, ref copy.SizeZRaw)));
                var rotation = new Quaternion((float)Value(box.RotationXRaw), (float)Value(box.RotationYRaw),
                    (float)Value(box.RotationZRaw), (float)Value(box.RotationWRaw));
                AddField(inspector, new Vector3Field("旋转（度）"), rotation.eulerAngles,
                    value => Edit(copy => PhysicsConfigGUI.SetRotation(copy, Quaternion.Euler(value))));
            }
            else if (component.Type == nameof(CapsuleColliderComp))
            {
                var capsule = component.CapsuleCollider ?? new CapsuleColliderConfig();
                void Edit(Action<CapsuleColliderConfig> change)
                {
                    var copy = (component.CapsuleCollider ?? new CapsuleColliderConfig()).Clone();
                    change(copy); copy.Validate();
                    Undo.RecordObject(this, "修改胶囊碰撞体"); component.CapsuleCollider = copy;
                }
                AddField(inspector, PhysicsLayerSettings.CreateMaskField("所属交互层", capsule.Categories),
                    unchecked((int)capsule.Categories), value => Edit(copy => copy.Categories = unchecked((uint)value)));
                AddField(inspector, new Vector3Field("中心（米）"), PhysicsConfigGUI.Vector(capsule.CenterXRaw, capsule.CenterYRaw, capsule.CenterZRaw),
                    value => Edit(copy => SetVector(value, ref copy.CenterXRaw, ref copy.CenterYRaw, ref copy.CenterZRaw)));
                AddDouble(inspector, "半径（米）", capsule.RadiusRaw, raw => Edit(copy => copy.RadiusRaw = raw));
                AddDouble(inspector, "总高度（米）", capsule.HeightRaw, raw => Edit(copy => copy.HeightRaw = raw));
            }
            else
            {
                var controller = component.CharacterController ?? new CharacterControllerConfig();
                void Edit(Action<CharacterControllerConfig> change)
                {
                    var copy = (component.CharacterController ?? new CharacterControllerConfig()).Clone();
                    change(copy); copy.Validate();
                    Undo.RecordObject(this, "修改角色控制器"); component.CharacterController = copy;
                }
                AddDouble(inspector, "接触余量（米）", controller.SkinWidthRaw, raw => Edit(copy => copy.SkinWidthRaw = raw));
                AddDouble(inspector, "台阶高度（米）", controller.StepOffsetRaw, raw => Edit(copy => copy.StepOffsetRaw = raw));
                float slope = (float)(Math.Acos(Math.Clamp(Value(controller.SlopeLimitCosRaw), 0, 1)) * 180 / Math.PI);
                AddField(inspector, new Slider("坡度上限（度）", 0, 89) { showInputField = true }, slope,
                    value => Edit(copy => copy.SlopeLimitCosRaw = PhysicsConfigGUI.Raw(Math.Cos(value * Math.PI / 180))));
                AddDouble(inspector, "贴地距离（米）", controller.GroundProbeDistanceRaw, raw => Edit(copy => copy.GroundProbeDistanceRaw = raw));
                AddField(inspector, PhysicsLayerSettings.CreateMaskField("阻挡交互层", controller.CollisionMask),
                    unchecked((int)controller.CollisionMask), value => Edit(copy => copy.CollisionMask = unchecked((uint)value)));
            }
        }

        private static double Value(long raw) => Fix64.FromRaw(raw).ToDouble();

        private static void SetVector(Vector3 edited, ref long x, ref long y, ref long z)
        {
            Vector3 previous = PhysicsConfigGUI.Vector(x, y, z);
            if (edited.x != previous.x) x = PhysicsConfigGUI.Raw(edited.x);
            if (edited.y != previous.y) y = PhysicsConfigGUI.Raw(edited.y);
            if (edited.z != previous.z) z = PhysicsConfigGUI.Raw(edited.z);
        }

        private void AddDouble(VisualElement parent, string label, long raw, Action<long> apply, string tooltip = "")
        {
            AddField(parent, new DoubleField(label) { isDelayed = true, formatString = "0.########", tooltip = tooltip },
                Value(raw), value => apply(PhysicsConfigGUI.Raw(value)));
        }

        private void AddField<T>(VisualElement parent, BaseField<T> field, T value, Action<T> apply, bool rebuildInspector = false)
        {
            field.name = field.label;
            field.AddToClassList(BaseField<T>.alignedFieldUssClassName);
            field.SetValueWithoutNotify(value);
            if (field is Vector3Field vector)
                foreach (FloatField coordinate in vector.Query<FloatField>().ToList()) coordinate.isDelayed = true;
            field.RegisterValueChangedCallback(evt =>
            {
                try { apply(evt.newValue); Changed(rebuildInspector); }
                catch (Exception error) when (error is ArgumentException || error is OverflowException)
                {
                    field.SetValueWithoutNotify(evt.previousValue);
                    ShowError(error.Message);
                }
            });
            parent.Add(field);
        }

        private static Label AddSection(VisualElement parent, string text)
        {
            var label = new Label(text); label.AddToClassList("actor-config-section"); parent.Add(label); return label;
        }

        private void AddRuntimeMembers(ComponentOption option)
        {
            if (option.Type == nameof(PrefabComp)) return;
            AddSection(inspector, "运行时状态");
            if (option.Members.Length == 0) inspector.Add(new Label("此组件没有可显示的字段或属性。"));
            foreach (MemberInfo member in option.Members)
            {
                if (option.Type == nameof(MoveComp) && member.Name == nameof(MoveComp.Speed)) continue;
                if (option.Type == nameof(PlayerComp) && (member.Name == nameof(PlayerComp.WalkSpeed)
                    || member.Name == nameof(PlayerComp.RunSpeed) || member.Name == nameof(PlayerComp.Acceleration)
                    || member.Name == nameof(PlayerComp.Braking) || member.Name == nameof(PlayerComp.ReversalAcceleration))) continue;
                Type valueType = member is FieldInfo field ? field.FieldType : ((PropertyInfo)member).PropertyType;
                var display = new TextField(ObjectNames.NicifyVariableName(member.Name))
                {
                    value = valueType.Name, isReadOnly = true,
                    tooltip = $"{member.Name}\n{valueType.FullName}\n" + (valueType.IsValueType || valueType == typeof(string) ? "运行时状态" : "运行时绑定")
                };
                display.AddToClassList(BaseField<string>.alignedFieldUssClassName);
                display.SetEnabled(false); inspector.Add(display);
            }
        }

        private void RefreshLibrary()
        {
            var paths = Directory.Exists(DefaultFolder)
                ? Directory.GetFiles(DefaultFolder, "*.json").Select(Path.GetFullPath).ToList() : new List<string>();
            if (!string.IsNullOrEmpty(_filePath) && File.Exists(_filePath) && !paths.Contains(_filePath)) paths.Add(_filePath);
            var items = ReadLibraryMetadata<ItemConfigData>(ItemConfigFiles.ItemsDirectory);
            actorEntries = paths.OrderBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase)
                .Select(path => ReadActorEntry(path, items)).ToList();
            refreshingActors = true;
            try
            {
                foreach (var pair in actorLists)
                {
                    var entries = actorEntries.Where(entry => entry.Group == pair.Key
                        && (entry.Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0
                            || Path.GetFileNameWithoutExtension(entry.Path).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
                    var list = pair.Value;
                    list.itemsSource = entries;
                    list.style.height = entries.Count * list.fixedItemHeight;
                    list.Rebuild();
                    var foldout = list.GetFirstAncestorOfType<Foldout>();
                    foldout.text = GroupLabel(pair.Key) + "（" + entries.Count + "）";
                    foldout.EnableInClassList("actor-config-hidden", entries.Count == 0);
                }
                SelectConfigFile();
            }
            finally { refreshingActors = false; }
            RefreshConfigTitle();
        }

        private static Dictionary<string, T> ReadLibraryMetadata<T>(string directory) where T : class
        {
            var entries = new Dictionary<string, T>(StringComparer.Ordinal);
            if (!Directory.Exists(directory)) return entries;
            foreach (string path in Directory.GetFiles(directory, "*.json"))
            {
                try
                {
                    var entry = JsonUtility.FromJson<T>(File.ReadAllText(path));
                    if (entry != null) entries.Add(Path.GetFileNameWithoutExtension(path), entry);
                }
                catch (Exception error) when (error is IOException || error is ArgumentException) { }
            }
            return entries;
        }

        private static ActorEntry ReadActorEntry(string path, Dictionary<string, ItemConfigData> items)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            try
            {
                var config = JsonUtility.FromJson<ActorConfig>(File.ReadAllText(path));
                if (config?.Components == null) return new ActorEntry(path, name, ActorGroup.Other);
                var itemComponent = config.Components.FirstOrDefault(component => component?.Type == nameof(ItemComp));
                if (itemComponent != null)
                {
                    var group = ActorGroup.Items;
                    if (items.TryGetValue(itemComponent.Item?.ItemKey ?? "", out var item))
                    {
                        if (!string.IsNullOrWhiteSpace(item.DisplayName)) name = item.DisplayName;
                        var weapon = item.Modules?.FirstOrDefault(module => module?.Type == "Weapon")?.Weapon;
                        if (weapon != null)
                        {
                            group = weapon.Kind switch
                            {
                                WeaponKind.OneHanded => ActorGroup.OneHanded,
                                WeaponKind.TwoHanded => ActorGroup.TwoHanded,
                                WeaponKind.Spear => ActorGroup.Spears,
                                _ => ActorGroup.Items
                            };
                        }
                    }
                    return new ActorEntry(path, name, group);
                }
                if (config.Components.Any(component => component?.Type == nameof(PlayerComp)
                    || component?.Type == nameof(CharacterControllerComp)))
                    return new ActorEntry(path, name, ActorGroup.Characters);
                return new ActorEntry(path, name, config.Components.Any(component => component?.Type == nameof(BoxColliderComp))
                    ? ActorGroup.SceneObjects : ActorGroup.Other);
            }
            catch (Exception error) when (error is IOException || error is ArgumentException)
            {
                return new ActorEntry(path, name, ActorGroup.Other, "配置读取失败：" + error.Message);
            }
        }

        private void SelectConfigFile()
        {
            foreach (var list in actorLists.Values)
            {
                int index = ((List<ActorEntry>)list.itemsSource).FindIndex(entry => entry.Path == _filePath);
                list.SetSelectionWithoutNotify(index < 0 ? Array.Empty<int>() : new[] { index });
            }
        }

        private void RefreshConfigTitle()
        {
            if (configTitle == null) return;
            string name = actorEntries.FirstOrDefault(entry => entry.Path == _filePath)?.Name ?? ConfigName;
            configTitle.text = name + (hasUnsavedChanges ? " *" : "");
            configTitle.tooltip = _filePath;
        }

        private void RefreshPanel(bool rebuildInspector = true)
        {
            _selectedComponent = _config.Components.Count == 0 ? -1 : Mathf.Clamp(_selectedComponent, 0, _config.Components.Count - 1);
            if (configTitle == null) return;
            RefreshConfigTitle();
            actorType.text = "Actor 类型：" + _config.ClassName;
            saveButton.SetEnabled(hasUnsavedChanges || string.IsNullOrEmpty(_filePath));
            ShowError(Validate(_config));
            if (rebuildInspector)
            {
                RefreshComponentLists();
                RefreshInspector();
            }
            UpdateComponentActions();
            RefreshPreview();
        }

        private void UpdateComponentActions()
        {
            removeButton.SetEnabled(_selectedComponent >= 0);
        }

        private void AddComponent(ComponentOption option)
        {
            Undo.RecordObject(this, "添加组件");
            _config.Components.Add(new CompConfig
            {
                Type = option.Type,
                Movement = option.Type == nameof(MoveComp) ? new MoveConfig() : null,
                Player = option.Type == nameof(PlayerComp) ? new PlayerConfig() : null,
                Prefab = option.Type == nameof(PrefabComp) ? new PrefabConfig() : null,
                BoxCollider = option.Type == nameof(BoxColliderComp) ? new BoxColliderConfig() : null,
                CapsuleCollider = option.Type == nameof(CapsuleColliderComp) ? new CapsuleColliderConfig() : null,
                CharacterController = option.Type == nameof(CharacterControllerComp) ? new CharacterControllerConfig() : null,
                CombatState = option.Type == nameof(CombatStateComp) ? new CombatStateConfig() : null,
                Item = option.Type == nameof(ItemComp) ? new ItemComponentConfig() : null,
                Inventory = option.Type == nameof(InventoryComp) ? new InventoryConfig() : null
            });
            _selectedComponent = _config.Components.Count - 1; Changed(true);
            componentLists[option.Group].GetFirstAncestorOfType<Foldout>().value = true;
            RefreshPreview(open: true);
        }

        private void MoveComponent(ActorCompGroup group, int from, int to)
        {
            if (from == to) return;
            var indices = ComponentIndices(group);
            var components = indices.Select(index => _config.Components[index]).ToList();
            Undo.RecordObject(this, "调整组件顺序");
            CompConfig component = components[from];
            components.RemoveAt(from);
            components.Insert(to, component);
            for (int i = 0; i < indices.Count; i++) _config.Components[indices[i]] = components[i];
            _selectedComponent = indices[to]; Changed(true);
        }

        private void RemoveComponent()
        {
            Undo.RecordObject(this, "移除组件");
            _config.Components.RemoveAt(_selectedComponent); Changed(true);
        }

        private void Changed(bool rebuildInspector = false)
        {
            hasUnsavedChanges = JsonUtility.ToJson(_config) != _savedJson; RefreshPanel(rebuildInspector);
        }

        private void OnUndoRedo() { Changed(true); RefreshLibrary(); }
        private void OnProjectChange()
        {
            RefreshLibrary();
            if (inspector != null) RefreshPanel();
            if (preview != null) { preview.Refresh(reloadModel: true); previewViewport?.MarkDirtyRepaint(); }
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) ClosePreview();
            else if (state == PlayModeStateChange.EnteredEditMode) RefreshPreview();
        }

        private void RefreshPreview(bool open = false)
        {
            bool available = !EditorApplication.isPlayingOrWillChangePlaymode && _config.Components.Any(component =>
                component.Type == nameof(BoxColliderComp) || component.Type == nameof(CapsuleColliderComp)
                || component.Type == nameof(PrefabComp) && !string.IsNullOrEmpty(component.Prefab?.PrefabKey))
                && string.IsNullOrEmpty(Validate(_config));
            previewToggle?.SetEnabled(available);
            if (open) previewEnabled = true;
            if (!available || !previewEnabled) { ClosePreview(); return; }
            preview ??= new ActorConfigPreview(this);
            preview.Refresh();
            SetPreviewVisible(true);
            previewViewport?.MarkDirtyRepaint();
            previewToggle?.SetValueWithoutNotify(true);
        }

        private void ClosePreview()
        {
            preview?.Dispose(); preview = null;
            SetPreviewVisible(false);
            previewToggle?.SetValueWithoutNotify(false);
        }

        private void SetPreviewVisible(bool visible)
        {
            if (previewSplit?.fixedPane == null || previewVisible == visible) return;
            previewVisible = visible;
            if (visible) previewSplit.UnCollapse(); else previewSplit.CollapseChild(1);
        }

        internal void ApplyPreviewConfig(ActorConfig value)
        {
            value.ValidatePhysics();
            Undo.RecordObject(this, "调整预览碰撞体");
            _config = value;
            Changed(true);
        }

        private void NewConfig()
        {
            if (!ConfirmSwitch()) return;
            Undo.ClearUndo(this);
            _config = new ActorConfig(); _filePath = ""; _selectedComponent = -1;
            _savedJson = JsonUtility.ToJson(_config); hasUnsavedChanges = false;
            RefreshPanel(); RefreshLibrary();
        }

        private void OpenConfig()
        {
            if (!ConfirmSwitch()) return;
            string path = EditorUtility.OpenFilePanel("打开 Actor 配置", DefaultFolder, "json");
            if (!string.IsNullOrEmpty(path)) LoadConfig(path);
        }

        private void LoadConfig(string path)
        {
            try
            {
                var config = JsonUtility.FromJson<ActorConfig>(File.ReadAllText(path));
                string error = ValidateStructure(config);
                if (!string.IsNullOrEmpty(error)) throw new InvalidDataException(error);
                Undo.ClearUndo(this);
                _config = config; _filePath = Path.GetFullPath(path); _selectedComponent = 0;
                _savedJson = JsonUtility.ToJson(_config); hasUnsavedChanges = false;
                RefreshPanel(); RefreshLibrary();
                RefreshPreview(open: true);
            }
            catch (Exception error) { ShowError("打开失败：" + error.Message); SelectConfigFile(); }
        }

        private bool TrySave(bool saveAs)
        {
            string error = Validate(_config);
            if (!string.IsNullOrEmpty(error)) { ShowError(error); return false; }
            string path = _filePath;
            if (saveAs || string.IsNullOrEmpty(path))
                path = EditorUtility.SaveFilePanel("保存 Actor 配置", string.IsNullOrEmpty(path) ? DefaultFolder : Path.GetDirectoryName(path),
                    string.IsNullOrEmpty(path) ? "Player" : Path.GetFileNameWithoutExtension(path), "json");
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                File.WriteAllText(path, JsonUtility.ToJson(_config, true) + "\n");
                _filePath = Path.GetFullPath(path); _savedJson = JsonUtility.ToJson(_config); hasUnsavedChanges = false;
                AssetDatabase.Refresh(); RefreshPanel(); RefreshLibrary(); return true;
            }
            catch (Exception exception) { ShowError("保存失败：" + exception.Message); return false; }
        }

        public override void SaveChanges() { if (TrySave(false)) base.SaveChanges(); }

        private bool ConfirmSwitch()
        {
            if (!hasUnsavedChanges) return true;
            int choice = EditorUtility.DisplayDialogComplex("保存修改？", saveChangesMessage, "保存", "取消", "放弃修改");
            return choice == 2 || (choice == 0 && TrySave(false));
        }

        private void ShowError(string message)
        {
            if (validationMessage == null) return;
            validationMessage.text = message;
            validationMessage.EnableInClassList("actor-config-hidden", string.IsNullOrEmpty(message));
        }

        private static string ValidateStructure(ActorConfig config)
        {
            if (config?.Components == null) return "JSON 缺少 Components 组件列表。";
            if (string.IsNullOrWhiteSpace(config.ClassName)) return "Actor 类型不能为空。";
            var seen = new HashSet<string>();
            foreach (CompConfig component in config.Components)
            {
                ComponentOption option = Options.FirstOrDefault(o => o.Type == component?.Type);
                if (option == null) return "配置中包含无法识别的组件类型。";
                if (!seen.Add(component.Type)) return $"组件重复：{component.Type}";
            }
            return "";
        }

        private string Validate(ActorConfig config)
        {
            string error = ValidateStructure(config);
            if (!string.IsNullOrEmpty(error)) return error;
            if (!root.Actors.Creators.ContainsKey(config.ClassName)) return $"Actor 类型尚未注册：{config.ClassName}";
            try { config.ValidatePhysics(); }
            catch (Exception exception) when (exception is ArgumentException || exception is OverflowException) { return exception.Message; }
            foreach (CompConfig component in config.Components)
            {
                ComponentOption option = Options.First(o => o.Type == component.Type);
                if (component.Type == nameof(HurtboxComp))
                {
                    var shapes = PhysicsConfigFiles.LoadShapes();
                    var names = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var body in component.Hurtbox?.Bodies ?? new List<HurtboxBindingData>())
                    {
                        if (body == null || string.IsNullOrWhiteSpace(body.Name) || !names.Add(body.Name)) return "受击体名称不能为空或重复。";
                        if (!shapes.TryGetValue(body.ShapeKey ?? "", out var shape)) return "受击形状不存在：" + body.ShapeKey;
                        try { _ = shape.ToShape(); } catch (Exception e) when (e is ArgumentException || e is OverflowException) { return e.Message; }
                    }
                }
                if (component.Type == nameof(MoveComp) && component.Movement?.SpeedRaw < 0)
                    return "移动速度不能小于零。";
                if (component.Type == nameof(PlayerComp))
                {
                    try { (component.Player ?? new PlayerConfig()).Movement.Validate(); }
                    catch (ArgumentException exception) { return exception.Message; }
                }
                if (component.Type == nameof(CombatStateComp))
                {
                    var combat = component.CombatState ?? new CombatStateConfig();
                    try { combat.Validate(); }
                    catch (ArgumentException exception) { return exception.Message; }
                    foreach (string skillKey in new[] { combat.HitSkillKey, combat.LaunchSkillKey, combat.GetUpSkillKey })
                    {
                        if (string.IsNullOrEmpty(skillKey)) continue;
                        try { SkillConfigFiles.ValidateKey(skillKey); }
                        catch (ArgumentException exception) { return exception.Message; }
                        if (!File.Exists(Path.Combine(SkillConfigFiles.SkillsDirectory, skillKey + ".json")))
                            return $"受击技能不存在：{skillKey}";
                    }
                }
                if (component.Type == nameof(ItemComp))
                {
                    string itemKey = component.Item?.ItemKey ?? "";
                    try { SkillConfigFiles.ValidateKey(itemKey); }
                    catch (ArgumentException exception) { return exception.Message; }
                    if (!File.Exists(Path.Combine(ItemConfigFiles.ItemsDirectory, itemKey + ".json")))
                        return $"物品定义不存在：{itemKey}";
                }
                if (component.Type == nameof(InventoryComp))
                {
                    try { (component.Inventory ?? new InventoryConfig()).Validate(); }
                    catch (ArgumentException exception) { return exception.Message; }
                }
                foreach (string dependency in option.Dependencies)
                {
                    if (!config.Components.Any(c => c.Type == dependency))
                        return $"{option.Label}需要{Options.FirstOrDefault(o => o.Type == dependency)?.Label ?? dependency}组件，请先添加。";
                }
            }
            return "";
        }
    }
}
