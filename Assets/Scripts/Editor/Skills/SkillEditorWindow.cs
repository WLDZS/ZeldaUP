using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Unity.Scripting.LifecycleManagement;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;
using Zelda.Editor.Configs;
using Zelda.Editor.Items;
using Zelda.Editor.Physics;
using GraphLayout = Zelda.Editor.Skills.SkillEditorDraft.GraphLayout;

namespace Zelda.Editor.Skills
{
    /// <summary>编辑共享技能定义；草稿、撤销和画布布局不会写入运行时 Skill 实例。</summary>
    public sealed class SkillEditorWindow : EditorWindow
    {
        private const string EditorDirectory = "Assets/Scripts/Editor/Skills/";
        [NoAutoStaticsCleanup]
        internal static readonly SkillModuleGroup[] ModuleGroups = (SkillModuleGroup[])Enum.GetValues(typeof(SkillModuleGroup));
        private enum LibraryCategory { All, Character = 1, OneHanded = 2, TwoHanded = 4, Spear = 8, Unclassified = 16 }
        [SerializeField] private bool graphMode, loaded;
        [SerializeField] private string filePath = "", search = "";
        [SerializeField] private LibraryCategory libraryCategory;
        [SerializeField] private string savedJson = "", savedLayout = "", loadedText = "";
        [SerializeField] private SkillEditorDraft draft;
        private string key { get => draft.Key; set => draft.Key = value; }
        private SkillConfigData skill { get => draft.Skill; set => draft.Skill = value; }
        private SkillGraphConfigData graph { get => draft.Graph; set => draft.Graph = value; }
        private GraphLayout layout { get => draft.Layout; set => draft.Layout = value; }
        [SerializeField] private int selectedModule = -1, selectedTransition = -1;
        [SerializeField] private string selectedNode = "", lastSkillKey = "", lastGraphKey = "";
        private Dictionary<string, SkillConfigData> skills = new(StringComparer.Ordinal);
        private Dictionary<string, SkillGraphConfigData> graphs = new(StringComparer.Ordinal);
        private Dictionary<string, HitDetectorData> detectors = new(StringComparer.Ordinal);
        private Dictionary<string, LibraryCategory> skillCategories = new(StringComparer.Ordinal), graphCategories = new(StringComparer.Ordinal);
        private List<string> visibleSkills = new(), visibleGraphs = new();
        private CharacterAnimSet[] animationSets = Array.Empty<CharacterAnimSet>();
        private string libraryError = "";
        private bool refreshingLists;
        private ListView skillList, graphList;
        private DropdownField categoryFilter;
        private Label libraryCount;
        private readonly List<(ListView View, int[] Indices)> moduleLists = new();
        private readonly HashSet<SkillModuleGroup> collapsedModuleGroups = new();
        private VisualElement workspace;
        private ScrollView inspector;
        private HelpBox validation;
        private Label configTitle, configKey, timing;
        private ToolbarToggle skillTab, graphTab;
        private SkillTimelineView timeline;
        private SkillGraphView graphView;
        [SerializeField] private int previewTick;
        [SerializeField] private SkillPreviewProfile previewProfile;
        [SerializeField] private bool showHurtboxes;
        [SerializeField] private bool previewSound = true;
        [SerializeField] private string previewHurtbox = "";
        [SerializeField] private HitDetectorEditorWindow detectorEditor;
        private SkillHitPreview skillPreview;
        private IMGUIContainer previewViewport;
        [NonSerialized] private HitDetectorData detectorDraft;
        [NonSerialized] private string detectorDraftKey;
        private Label previewStatus;
        private IntegerField previewTickField;
        private Button previewPlayButton;
        private bool previewPlaying;
        private double previewTime, previewRemainder;
        private int PreviewDuration => SkillAudioWindow.PreviewDuration(skill);

        [MenuItem("Tools/Zelda/Skill 配置")]
        public static void OpenWindow() => GetWindow<SkillEditorWindow>().Show();

        public static void OpenGraph(string graphKey)
        {
            var window = GetWindow<SkillEditorWindow>();
            if (window.ConfirmSwitch()) window.LoadDocument(true, graphKey);
            window.Show();
        }

        private void OnEnable()
        {
            if (draft == null)
            {
                draft = CreateInstance<SkillEditorDraft>(); draft.hideFlags = HideFlags.HideAndDontSave; loaded = false;
            }
            titleContent = new GUIContent("Skill 配置");
            minSize = new Vector2(900, 520);
            saveChangesMessage = "Skill 配置有未保存的修改。";
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.update += UpdatePreviewClock;
            EditorApplication.projectChanged += OnProjectChanged;
            EditorApplication.playModeStateChanged += OnPreviewPlayModeChanged;
            RestorePreviewProfile();
            LoadLibrary();
            detectorDraft = null;
            detectorDraftKey = null;
            if (detectorEditor != null)
            {
                detectorEditor.Saved += OnDetectorsSaved;
                detectorEditor.Changed += OnDetectorChanged;
                detectorEditor.PreviewTargetChanged += OnPreviewTargetChanged;
                OnDetectorChanged(detectorEditor.SelectedKey, detectorEditor.PreviewData);
            }
            ReconcileDocument();
            SelectSkillPreviewProfile();
            if (workspace != null) RefreshDocument();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.update -= UpdatePreviewClock;
            EditorApplication.projectChanged -= OnProjectChanged;
            EditorApplication.playModeStateChanged -= OnPreviewPlayModeChanged;
            if (detectorEditor != null)
            {
                detectorEditor.Saved -= OnDetectorsSaved;
                detectorEditor.Changed -= OnDetectorChanged;
                detectorEditor.PreviewTargetChanged -= OnPreviewTargetChanged;
            }
            CloseSkillPreview();
        }
        private void OnDestroy()
        {
            if (draft == null) return;
            Undo.ClearUndo(draft); DestroyImmediate(draft);
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.AddToClassList("skill-editor");
            rootVisualElement.AddToClassList("editor-button-controls");
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Scripts/Editor/Styles/EditorButtons.uss"));
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(EditorDirectory + "SkillEditorWindow.uss"));
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(EditorDirectory + "SkillGraphView.uss"));
            rootVisualElement.Add(CreateToolbar());
            var librarySplit = new TwoPaneSplitView(0, 210, TwoPaneSplitViewOrientation.Horizontal) { viewDataKey = "skill-library-split" };
            librarySplit.AddToClassList("skill-split");
            librarySplit.Add(CreateLibraryPane());
            var detailsSplit = new TwoPaneSplitView(1, 300, TwoPaneSplitViewOrientation.Horizontal) { viewDataKey = "skill-details-split" };
            detailsSplit.AddToClassList("skill-split");
            workspace = new VisualElement(); workspace.AddToClassList("skill-workspace");
            inspector = new ScrollView { viewDataKey = "skill-inspector-scroll" }; inspector.AddToClassList("skill-inspector");
            detailsSplit.Add(workspace); detailsSplit.Add(inspector);
            librarySplit.Add(detailsSplit); rootVisualElement.Add(librarySplit);
            validation = new HelpBox("", HelpBoxMessageType.Error); validation.AddToClassList("skill-validation");
            rootVisualElement.Add(validation);
            RefreshLists(); RefreshDocument();
        }

        private Toolbar CreateToolbar()
        {
            var toolbar = new Toolbar();
            toolbar.AddToClassList("skill-topbar");
            var identity = new VisualElement(); identity.AddToClassList("skill-identity");
            configTitle = new Label(); configTitle.AddToClassList("skill-title"); identity.Add(configTitle);
            configKey = new Label(); configKey.AddToClassList("skill-subtitle"); identity.Add(configKey); toolbar.Add(identity);
            skillTab = new ToolbarToggle { text = "技能内容" };
            graphTab = new ToolbarToggle { text = "连携图" };
            skillTab.RegisterValueChangedCallback(_ => SwitchMode(false));
            graphTab.RegisterValueChangedCallback(_ => SwitchMode(true));
            toolbar.Add(skillTab); toolbar.Add(graphTab);
            var save = new ToolbarButton(() => SaveDocument()) { text = "保存" };
            toolbar.Add(save);
            toolbar.Add(new ToolbarButton(() => OpenDetector("")) { text = "检测器库" });
            toolbar.Add(new ToolbarButton(() =>
            {
                if (!SaveDocument()) return;
                try { ShowNotification(new GUIContent(SkillHitTrackBaker.Bake(previewProfile))); }
                catch (Exception error) { ShowError("烘焙失败：" + error.Message); }
            }) { text = "烘焙判定轨迹", tooltip = "保存当前文档，烘焙命中检测器与受击体挂点轨迹。" });
            var more = new ToolbarMenu { text = "更多" };
            more.menu.AppendAction("重新载入", _ => ReloadDocument());
            more.menu.AppendAction("复制为新配置", _ => DuplicateDocument());
            more.menu.AppendAction("复制 JSON", _ => EditorGUIUtility.systemCopyBuffer = ConfigJson(true));
            more.menu.AppendAction("显示文件位置", _ => EditorUtility.RevealInFinder(filePath),
                _ => string.IsNullOrEmpty(filePath) ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
            toolbar.Add(more);
            return toolbar;
        }

        private VisualElement CreateLibraryPane()
        {
            var pane = new VisualElement(); pane.AddToClassList("skill-library");
            var filter = new ToolbarSearchField(); filter.SetValueWithoutNotify(search);
            filter.AddToClassList("skill-search"); filter.tooltip = "搜索名称或 Key";
            filter.RegisterValueChangedCallback(evt => { search = evt.newValue; RefreshLists(); }); pane.Add(filter);
            var categories = ((LibraryCategory[])Enum.GetValues(typeof(LibraryCategory))).ToList();
            var choices = categories.Select(CategoryName).ToList();
            categoryFilter = new DropdownField(choices, categories.IndexOf(libraryCategory))
            {
                name = "skill-library-category",
                tooltip = "按已保存的武器图与角色受击引用分类，与名称/Key搜索同时生效。新建且未被引用的配置归入“未分类”；筛选不切换当前文档或修改草稿。"
            };
            categoryFilter.AddToClassList("skill-category-filter");
            categoryFilter.RegisterValueChangedCallback(evt =>
            {
                libraryCategory = categories[choices.IndexOf(evt.newValue)];
                RefreshLists();
            });
            pane.Add(categoryFilter);
            libraryCount = new Label { name = "libraryCount" }; libraryCount.AddToClassList("skill-library-count"); pane.Add(libraryCount);
            pane.Add(LibraryHeading("技能库", "将技能拖入连携图创建节点；双击打开技能。", "新建技能；保存后未被引用时归入“未分类”。", () => NewDocument(false)));
            skillList = new ListView { fixedItemHeight = 40, selectionType = SelectionType.Single };
            skillList.AddToClassList("skill-library-list");
            skillList.AddToClassList("skill-library-skills");
            skillList.AddToClassList("editor-button-list");
            skillList.makeItem = () =>
            {
                var item = new VisualElement();
                var content = new VisualElement(); content.AddToClassList("skill-library-item"); content.AddToClassList("editor-button-item");
                content.Add(new Label()); content.Add(new Label { name = "key" }); item.Add(content);
                item.AddManipulator(new SkillLibraryDrag());
                return item;
            };
            skillList.bindItem = (element, index) =>
            {
                string skillKey = visibleSkills[index]; element.userData = skillKey;
                ((Label)element[0][0]).text = DisplayName(skills[skillKey].DisplayName, skillKey);
                ((Label)element[0][1]).text = skillKey; element.tooltip = skillKey;
            };
            skillList.selectionChanged += values =>
            {
                if (refreshingLists) return;
                string value = values.OfType<string>().FirstOrDefault();
                if (value == null) return;
                if (graphMode) lastSkillKey = value;
                else if (value != key)
                {
                    if (ConfirmSwitch()) LoadDocument(false, value);
                    else RefreshLists();
                }
            };
            skillList.itemsChosen += values =>
            {
                string value = values.OfType<string>().FirstOrDefault();
                if (value != null && (graphMode || value != key) && ConfirmSwitch()) LoadDocument(false, value);
            };
            pane.Add(skillList);
            pane.Add(LibraryHeading("连携图", "选择并编辑连携图。", "新建连携图；保存后未被武器定义引用时归入“未分类”。", () => NewDocument(true)));
            graphList = new ListView { fixedItemHeight = 32, selectionType = SelectionType.Single };
            graphList.AddToClassList("skill-library-list");
            graphList.AddToClassList("editor-button-list");
            graphList.makeItem = CreateLabelListItem;
            graphList.bindItem = (element, index) =>
            {
                string graphKey = visibleGraphs[index];
                ((Label)element[0]).text = DisplayName(graphs[graphKey].DisplayName, graphKey); element.tooltip = graphKey;
            };
            graphList.selectionChanged += values =>
            {
                if (refreshingLists) return;
                string value = values.OfType<string>().FirstOrDefault();
                if (value != null && (!graphMode || value != key))
                {
                    if (ConfirmSwitch()) LoadDocument(true, value);
                    else RefreshLists();
                }
            };
            pane.Add(graphList);
            return pane;
        }

        private static VisualElement CreateLabelListItem()
        {
            var item = new VisualElement();
            var label = new Label(); label.AddToClassList("editor-button-item"); item.Add(label);
            return item;
        }

        private static VisualElement LibraryHeading(string text, string tooltip, string createLabel, Action create)
        {
            var row = new VisualElement(); row.AddToClassList("skill-library-heading");
            var label = Heading(text); label.tooltip = tooltip; row.Add(label);
            var add = new Button(create) { text = "+", tooltip = createLabel };
            add.AddToClassList("skill-add"); row.Add(add); return row;
        }

        private void RefreshDocument()
        {
            StopPreviewClock();
            if (workspace == null) return;
            workspace.Clear(); timeline = null; graphView = null; moduleLists.Clear();
            if (graphMode) CloseSkillPreview();
            if (graphMode) CreateGraphWorkspace(); else CreateSkillWorkspace();
            RefreshInspector(); RefreshHeader();
            if (detectorEditor != null) detectorEditor.SetContext(graphMode ? "" : key, graphMode ? null : skill, previewTick);
            RefreshSkillPreview();
        }

        private void CreateSkillWorkspace()
        {
            skillPreview ??= new SkillHitPreview();
            var split = new TwoPaneSplitView(0, 300, TwoPaneSplitViewOrientation.Vertical) { viewDataKey = "skill-preview-split" };
            split.AddToClassList("skill-split");
            var previewPane = new VisualElement(); previewPane.AddToClassList("skill-preview-pane");
            var content = new VisualElement(); content.AddToClassList("skill-content-pane");
            split.Add(previewPane); split.Add(content); workspace.Add(split);
            var target = new VisualElement(); target.AddToClassList("skill-preview-target");
            var profile = new ObjectField("预览配置") { objectType = typeof(SkillPreviewProfile), allowSceneObjects = false, value = previewProfile };
            profile.RegisterValueChangedCallback(evt =>
            {
                previewProfile = evt.newValue as SkillPreviewProfile;
                RememberPreviewProfile();
                if (detectorEditor != null) detectorEditor.SetPreviewTarget(previewProfile);
                RefreshDocument();
            });
            target.Add(profile);
            previewPane.Add(target);
            var controls = new Toolbar();
            controls.AddToClassList("skill-workbar");
            previewPlayButton = new ToolbarButton(() =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (previewPlaying)
                {
                    UpdatePreviewClock();
                    previewPlaying = false;
                    skillPreview.PauseAudio();
                }
                else
                {
                    if (previewTick >= PreviewDuration) SetPreviewTick(0);
                    previewPlaying = true; previewTime = EditorApplication.timeSinceStartup;
                    if (previewSound) skillPreview.BeginAudio();
                }
                previewPlayButton.text = previewPlaying ? "Ⅱ" : "▶";
            }) { text = previewPlaying ? "Ⅱ" : "▶", tooltip = "播放 / 暂停（仅编辑模式可播放）" };
            controls.Add(previewPlayButton);
            controls.Add(new ToolbarButton(() => SetPreviewTick(previewTick - 1)) { text = "‹", tooltip = "上一 Tick" });
            controls.Add(new ToolbarButton(() => SetPreviewTick(previewTick + 1)) { text = "›", tooltip = "下一 Tick" });
            controls.Add(new ToolbarButton(() => { skillPreview.FrameModel(); previewViewport.MarkDirtyRepaint(); }) { text = "框选", tooltip = "框选模型，重置预览视角" });
            var sound = new ToolbarToggle { name = "skill-preview-sound", text = "音效", value = previewSound, tooltip = "播放时按技能时间轴以近距离音量试听音效与语音；拖动时间轴或逐帧查看保持静音。" };
            sound.RegisterValueChangedCallback(evt =>
            {
                previewSound = evt.newValue;
                if (!previewSound) skillPreview.StopAudio();
                else if (previewPlaying) skillPreview.BeginAudio();
            });
            controls.Add(sound);
            var hurtboxes = new ToolbarToggle { text = "受击范围", value = showHurtboxes, tooltip = "显示当前角色受击体。无技能时使用固定参考姿态；技能按主绑定采样，上身动作使用固定参考底层，不还原走跑混合。" };
            hurtboxes.RegisterValueChangedCallback(evt => { showHurtboxes = evt.newValue; RefreshSkillPreview(); });
            controls.Add(hurtboxes);
            var hurtboxMenu = new ToolbarMenu { text = string.IsNullOrEmpty(previewHurtbox) ? "全部受击体" : previewHurtbox };
            hurtboxMenu.menu.AppendAction("全部受击体", _ => { previewHurtbox = ""; hurtboxMenu.text = "全部受击体"; RefreshSkillPreview(); });
            if (previewProfile != null && previewProfile.ActorConfig != null)
            {
                var actor = JsonUtility.FromJson<ActorConfig>(previewProfile.ActorConfig.text);
                foreach (var body in actor.Components.Where(c => c.Type == nameof(HurtboxComp)).SelectMany(c => c.Hurtbox.Bodies))
                {
                    string name = body.Name;
                    hurtboxMenu.menu.AppendAction(name, _ => { previewHurtbox = name; hurtboxMenu.text = name; RefreshSkillPreview(); });
                }
            }
            controls.Add(hurtboxMenu);
            previewStatus = new Label { tooltip = "主状态预览使用技能的主动画绑定；MovingState 移动变体和运行时走跑混合不参与此时间轴。" };
            previewStatus.AddToClassList("skill-preview-status"); controls.Add(previewStatus);
            previewPane.Add(controls);
            previewViewport = new IMGUIContainer(() => skillPreview?.Draw(previewViewport.contentRect))
            {
                tooltip = "拖动旋转 · 中键平移 · 滚轮缩放。位移按技能 Move 配置预览，不包含地形碰撞与输入转向。"
            };
            previewViewport.AddToClassList("skill-preview-viewport"); previewPane.Add(previewViewport);
            var toolbar = new Toolbar();
            toolbar.AddToClassList("skill-workbar");
            var label = new Label("模块"); label.AddToClassList("skill-workbar-title"); toolbar.Add(label);
            var add = new ToolbarMenu { text = "添加模块" };
            foreach (string type in new[] { "Animation", "Vfx", "Audio", "Weapon", "Hit", "Move" })
            {
                string moduleType = type;
                var group = new SkillModuleData { Type = type }.GetGroup();
                add.menu.AppendAction(ModuleGroupName(group) + "/" + ModuleName(type), _ => AddModule(moduleType));
            }
            toolbar.Add(add);
            toolbar.Add(new ToolbarButton(RemoveModule) { text = "移除", tooltip = "移除选中的模块。" });
            content.Add(toolbar);
            selectedModule = skill.Modules.Count == 0 ? -1 : Mathf.Clamp(selectedModule, 0, skill.Modules.Count - 1);
            var scroll = new ScrollView(); scroll.AddToClassList("skill-timeline-scroll"); content.Add(scroll);
            CreateModuleGroups(scroll);
            var timelineHeader = new VisualElement(); timelineHeader.AddToClassList("skill-timeline-heading");
            timelineHeader.Add(Heading("时间轴"));
            timing = new Label(); timing.AddToClassList("skill-timing"); timelineHeader.Add(timing); scroll.Add(timelineHeader);
            previewTick = Mathf.Clamp(previewTick, 0, PreviewDuration);
            var playhead = new IntegerField("预览 Tick") { value = previewTick };
            previewTickField = playhead;
            playhead.RegisterValueChangedCallback(evt => SetPreviewTick(evt.newValue));
            timelineHeader.Add(playhead);
            timeline = new SkillTimelineView(); timeline.Bind(skill, selectedModule);
            timeline.SetPlayhead(previewTick);
            timeline.TickSelected += tick => { playhead.SetValueWithoutNotify(tick); SetPreviewTick(tick); };
            timeline.ModuleSelected += SelectModule;
            timeline.WindowChanged += (index, start, end) => Edit("调整技能窗口", () =>
            {
                skill.Modules[index].StartTick = start; skill.Modules[index].EndTick = end;
            });
            scroll.Add(timeline);
        }

        private void CreateModuleGroups(VisualElement parent)
        {
            foreach (SkillModuleGroup group in ModuleGroups)
            {
                int[] indices = Enumerable.Range(0, skill.Modules.Count).Where(index => skill.Modules[index].GetGroup() == group).ToArray();
                if (indices.Length == 0) continue;
                var items = indices.Select(index => skill.Modules[index]).ToList();
                var foldout = new Foldout
                {
                    text = $"{ModuleGroupName(group)}（{indices.Length}）", value = !collapsedModuleGroups.Contains(group),
                    viewDataKey = "skill-module-group-" + group, tooltip = "簇按固定顺序执行，只能调整簇内模块顺序。"
                };
                foldout.AddToClassList("skill-module-group");
                foldout.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) collapsedModuleGroups.Remove(group); else collapsedModuleGroups.Add(group);
                });
                var list = new ListView(items, 32, CreateLabelListItem, (element, index) =>
                {
                    var module = items[index];
                    ((Label)element[0]).text = $"{index + 1}. {ModuleName(module.Type)}    [{module.StartTick}, {module.EndTick}) Tick";
                })
                {
                    name = "module-list-" + group, selectionType = SelectionType.Single,
                    reorderable = true, reorderMode = ListViewReorderMode.Simple
                };
                list.AddToClassList("skill-module-list"); list.AddToClassList("editor-button-list");
                list.style.height = items.Count * 32;
                list.selectionChanged += selection =>
                {
                    var module = selection.OfType<SkillModuleData>().FirstOrDefault();
                    if (module != null) SelectModule(skill.Modules.IndexOf(module));
                };
                list.itemIndexChanged += (from, to) => MoveModule(indices, items, from, to);
                int selected = Array.IndexOf(indices, selectedModule);
                list.SetSelectionWithoutNotify(selected < 0 ? Array.Empty<int>() : new[] { selected });
                moduleLists.Add((list, indices));
                foldout.Add(list); parent.Add(foldout);
            }
        }

        private void MoveModule(int[] indices, IReadOnlyList<SkillModuleData> reordered, int from, int to)
        {
            selectedModule = indices[from];
            Undo.RecordObject(this, "调整同簇模块顺序");
            Edit("调整同簇模块顺序", () =>
            {
                for (int i = 0; i < indices.Length; i++) skill.Modules[indices[i]] = reordered[i];
                selectedModule = indices[to];
            });
        }

        private void CreateGraphWorkspace()
        {
            var toolbar = new Toolbar();
            toolbar.AddToClassList("skill-workbar");
            var label = new Label("连携图"); label.AddToClassList("skill-workbar-title"); toolbar.Add(label);
            toolbar.Add(new ToolbarButton(() => AddNode("", new Vector2(40, 50 + graph.Nodes.Count * 100))) { text = "+ 空闲节点" });
            toolbar.Add(new ToolbarButton(ArrangeGraph) { text = "整理链条", tooltip = "按入口分支分行排列节点，可撤销" });
            toolbar.Add(new ToolbarButton(() => graphView.FrameAll()) { text = "框选全部" });
            toolbar.Add(new ToolbarButton(RemoveSelection) { text = "移除", tooltip = "移除选中的节点或连线。" });
            toolbar.Add(new ToolbarButton(() => { selectedNode = ""; selectedTransition = -1; RefreshSelection(); }) { text = "图设置" });
            workspace.Add(toolbar);
            graphView = new SkillGraphView();
            graphView.NodeSelected += value => { selectedNode = value; selectedTransition = -1; RefreshSelection(); };
            graphView.TransitionSelected += (value, index) => { selectedNode = value; selectedTransition = index; RefreshSelection(); };
            graphView.NodesConnected += ConnectNodes;
            graphView.TransitionReconnected += ReconnectTransition;
            graphView.CompletionTargetRequested += ChooseCompletionTarget;
            graphView.CompletionReconnected += SetCompletionTarget;
            graphView.NodeMoved += (nodeKey, position) => Edit("移动技能节点", () =>
            {
                var entry = layout.Nodes.FirstOrDefault(value => value.Key == nodeKey);
                if (entry == null) layout.Nodes.Add(new SkillNodeLayout { Key = nodeKey, Position = position });
                else entry.Position = position;
                selectedNode = nodeKey; selectedTransition = -1;
            });
            graphView.SkillDropped += AddNode;
            graphView.SkillOpened += skillKey => { if (ConfirmSwitch()) LoadDocument(false, skillKey); };
            graphView.Bind(graph, layout.Nodes, selectedNode, selectedTransition);
            workspace.Add(graphView);
            graphView.FrameAll();
        }

        private void ArrangeGraph()
        {
            Edit("整理连携链条", () => layout.Nodes = SkillGraphAutoLayout.Create(graph));
            graphView.FrameAll();
        }

        private void ReconnectTransition(string source, int index, string target)
        {
            var transition = graph.Nodes.First(node => node.Key == source).Transitions[index];
            if (transition.ToNodeKey == target) return;
            Edit("重连技能节点", () =>
            {
                transition.ToNodeKey = target;
                selectedNode = source; selectedTransition = index;
            });
        }

        private void ChooseCompletionTarget(string source, Rect rect)
        {
            SkillNodeData node = graph.Nodes.First(value => value.Key == source);
            selectedNode = source; selectedTransition = -1; RefreshSelection();
            var choices = graph.Nodes.Where(value => value != null).Select(value => value.Key ?? "")
                .Append(node.OnCompletedNodeKey ?? "").Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToList();
            new KeyDropdown("完成后前往", choices, target => SetCompletionTarget(source, target), NodeName).Show(rect);
        }

        private void SetCompletionTarget(string source, string target)
        {
            SkillNodeData node = graph.Nodes.First(value => value.Key == source);
            if (node.OnCompletedNodeKey == target) return;
            Edit("修改完成目标", () => { node.OnCompletedNodeKey = target; selectedNode = source; selectedTransition = -1; });
        }

        private void RefreshInspector()
        {
            inspector.Clear();
            if (!graphMode)
            {
                AddDefinitionFields();
                AddInt("时长（Tick）", skill.DurationTicks, value => skill.DurationTicks = value, refreshWorkspace: true);
                var waitForGrounded = new Toggle("结束后等待接地")
                {
                    value = skill.WaitForGrounded,
                    tooltip = "时间轴结束后保持末姿态，接地后再进入完成目标。"
                };
                waitForGrounded.RegisterValueChangedCallback(evt => Edit("修改接地等待", () => skill.WaitForGrounded = evt.newValue, refresh: false));
                inspector.Add(waitForGrounded);
                AddNonNegative("蓄力体力/秒", skill.ChargeStaminaPerSecondRaw, value => skill.ChargeStaminaPerSecondRaw = value,
                    "按住攻击且进入输入驱动的位移窗口后持续消耗，乘当前武器的蓄力消耗倍率；0表示无持续费用。");
                AddNonNegative("蓄力首次消耗", skill.ChargeStaminaInitialCostRaw, value => skill.ChargeStaminaInitialCostRaw = value,
                    "本次蓄力首次就绪时扣除，跨准备/等待/满级/保持只扣一次；有首次费用的当Tick不再重复扣每秒费用。");
                var suppressRecovery = new Toggle("阻止体力恢复")
                {
                    value = skill.SuppressStaminaRecovery,
                    tooltip = "武器技能活动期间持续延后体力恢复，用于蓄力结束或疲劳收尾。"
                };
                suppressRecovery.RegisterValueChangedCallback(evt => Edit("修改体力恢复规则", () => skill.SuppressStaminaRecovery = evt.newValue, refresh: false));
                inspector.Add(suppressRecovery);
                if (selectedModule < 0 || selectedModule >= skill.Modules.Count) return;
                var module = skill.Modules[selectedModule];
                Dictionary<string, CueBinding> cueBindings = null;
                if (module.Type == "Hit" || module.Type == "Vfx" || module.Type == "Audio")
                {
                    RefreshSkillPreview();
                    cueBindings = skillPreview?.GetCueBindings(module.StartTick);
                }
                inspector.Add(Heading(ModuleName(module.Type)));
                if (module.Type == "Hit")
                {
                    AddNonNegative("伤害", module.DamageRaw, value => module.DamageRaw = value,
                        "每次有效命中结算的生命伤害；同一命中模块对同一目标只结算一次，设为零时仅施加受击反应。");
                    AddChoice("检测器", module.DetectorKey, detectors.Keys,
                        value => module.DetectorKey = value, "引用可复用的形状与挂点配置；时间窗口在下方设置。");
                    inspector.Add(PhysicsLayerSettings.CreateMaskField("检测目标层", module.TargetMask,
                        value => Edit("修改检测目标层", () => module.TargetMask = value, refresh: false)));
                    var reactions = new List<string> { "普通受击", "击飞" };
                    var reaction = new PopupField<string>("受击类型", reactions, module.Reaction == HitReactionKind.Launch ? 1 : 0);
                    reaction.RegisterValueChangedCallback(evt => Edit("修改受击类型",
                        () => module.Reaction = evt.newValue == reactions[1] ? HitReactionKind.Launch : HitReactionKind.Normal));
                    inspector.Add(reaction);
                    if (module.Reaction == HitReactionKind.Launch)
                    {
                        AddNonNegative("击退速度（米/秒）", module.KnockbackSpeedRaw, value => module.KnockbackSpeedRaw = value, "沿远离攻击来源的水平方向击退。");
                        AddNonNegative("向上速度（米/秒）", module.LaunchSpeedRaw, value => module.LaunchSpeedRaw = value, "击飞开始时的竖直速度。");
                    }
                    var cues = GetPreviewCueLibrary();
                    AddCueChoice("命中特效", module.ImpactVfxKey, cueBindings, false, value => module.ImpactVfxKey = value, optional: true);
                    AddCueChoice("命中音效", module.ImpactAudioKey, cueBindings, true, value => module.ImpactAudioKey = value, optional: true);
                    AddCueLibraryHint(cues);
                    inspector.Add(new Button(() => OpenDetector(module.DetectorKey)) { text = "编辑检测器" });
                }
                if (module.Type == "Animation")
                {
                    AddChoice("动画", module.AnimationKey, animationSets.SelectMany(set => set.SkillAnimations)
                        .Select(binding => binding.Key), value => module.AnimationKey = value);
                    AddInt("循环周期 (Tick)", module.AnimationLoopTicks, value => module.AnimationLoopTicks = value, refreshWorkspace: true,
                        tooltip: "0 为单次；正值表示共享姿态与动画按此周期循环，周期必须由当前窗口完整覆盖。每秒64 Tick。");
                    if (module.AnimationLoopTicks > 0)
                        AddInt("循环起始 Tick", module.AnimationLoopOffsetTicks, value => module.AnimationLoopOffsetTicks = value,
                            tooltip: "从循环中的指定相位开始采样，必须小于循环周期；用于阶段切换时保持动作连续。");
                    var owner = animationSets.FirstOrDefault(set => set.SkillAnimations.Any(binding => binding.Key == module.AnimationKey));
                    if (owner != null)
                        inspector.Add(new Button(() => { Selection.activeObject = owner; EditorGUIUtility.PingObject(owner); }) { text = "查看动画配置" });
                }
                else if (module.Type == "Vfx" || module.Type == "Audio")
                {
                    var cues = GetPreviewCueLibrary();
                    AddCueChoice("资源 Key", module.CueKey, cueBindings, module.Type == "Audio", value =>
                    {
                        module.CueKey = value;
                        CueBinding binding = null;
                        cueBindings?.TryGetValue(value, out binding);
                        if (module.Type == "Vfx" && !module.Loop && binding?.Prefab != null
                            && string.IsNullOrEmpty(binding.TrailStartSocket) && module.StartTick < skill.DurationTicks)
                            module.EndTick = module.StartTick + SkillVfxWindow.DurationTicks(binding, skill.DurationTicks - module.StartTick);
                        else if (module.Type == "Audio" && !module.Loop && module.StartTick < skill.DurationTicks)
                            module.EndTick = module.StartTick + SkillAudioWindow.DurationTicks(
                                previewProfile.Prefab.GetComponentInChildren<ActorCueView>(true), value);
                    });
                    var loop = new Toggle(module.Type == "Vfx" ? "循环发射" : "循环播放")
                    {
                        value = module.Loop,
                        tooltip = module.Type == "Vfx"
                            ? "开启时在条带内循环发射；关闭时按资源播放一次。结束 Tick 清除特效，刀光消退包含在条带内。"
                            : "在条带内单次播放或循环，到结束 Tick 停止。范围可超过动作时长，不改变动作与判定。"
                    };
                    loop.RegisterValueChangedCallback(evt => Edit("修改循环播放", () => module.Loop = evt.newValue));
                    inspector.Add(loop);
                    if (module.Type == "Vfx")
                        inspector.Add(new HelpBox("条带包含特效播放与消退；结束 Tick 起不再显示此特效。", HelpBoxMessageType.Info));
                    else inspector.Add(new HelpBox("条带为声音完整播放范围，可延至动作结束后；结束 Tick 起停止声音。", HelpBoxMessageType.Info));
                    var confirmed = new Toggle("等待权威确认")
                    {
                        value = module.ConfirmedOnly,
                        tooltip = "启用后等待服务器确认再播放；关闭时可随本地预测立即播放。"
                    };
                    confirmed.RegisterValueChangedCallback(evt => Edit("修改播放确认", () => module.ConfirmedOnly = evt.newValue, refresh: false));
                    inspector.Add(confirmed);
                    AddCueLibraryHint(cues);
                }
                else if (module.Type == "Weapon")
                {
                    var drawn = new Toggle("持刀") { value = module.WeaponDrawn, tooltip = "模块开始时切换武器姿态。" };
                    drawn.RegisterValueChangedCallback(evt => Edit("修改武器姿态", () => module.WeaponDrawn = evt.newValue, refresh: false));
                    inspector.Add(drawn);
                }
                else if (module.Type == "Move")
                {
                    var modes = new List<string> { "沿角色朝向", "跟随移动输入", "保持水平惯性" };
                    var mode = new PopupField<string>("水平位移", modes, module.PreserveVelocity ? 2 : module.InputDriven ? 1 : 0);
                    mode.RegisterValueChangedCallback(evt => Edit("修改位移方式", () =>
                    {
                        module.InputDriven = evt.newValue == modes[1];
                        module.PreserveVelocity = evt.newValue == modes[2];
                    }));
                    inspector.Add(mode);
                    if (module.PreserveVelocity)
                    {
                        AddNonNegative("入场速度（米/秒）", module.SpeedRaw, value => module.SpeedRaw = value,
                            "仅在模块开始时调整已有的水平运动；0 保留当前速度。之后保持碰撞求解反馈的惯性。");
                        if (module.SpeedRaw > 0)
                            AddNonNegative("入场最低速度（米/秒）", module.EntrySpeedThresholdRaw, value => module.EntrySpeedThresholdRaw = value,
                                "达到此速度且当前运动不朝身体后方时采用入场速度；否则保留原速度大小。方向沿已有水平惯性。");
                    }
                    else
                    {
                        AddNonNegative("起始速度（米/秒）", module.SpeedRaw, value => module.SpeedRaw = value, "模块开始时的速度；输入模式下为完整单轴速度。");
                        AddNonNegative("结束速度（米/秒）", module.EndSpeedRaw, value => module.EndSpeedRaw = value, "模块结束时的速度；输入模式下为完整单轴速度。");
                    }
                    AddNonNegative("起跳高度（米）", module.JumpHeightRaw, value => module.JumpHeightRaw = value,
                        "模块开始时按角色重力重置竖直起跳速度；0 表示不改变竖直速度。位移仍由角色控制器求解。");
                    if (module.InputDriven)
                    {
                        AddNonNegative("输入死区", module.InputDeadZoneRaw, value => module.InputDeadZoneRaw = value, "不超过此幅度时保持静止。");
                        AddNonNegative("满幅输入", module.InputFullScaleRaw, value => module.InputFullScaleRaw = value, "达到此幅度时使用完整方向混合，必须大于死区且不超过1。");
                    }
                    var turn = new Toggle("允许转向") { value = module.AllowTurn, tooltip = "控制模块生效期间是否允许输入改变朝向。" };
                    turn.RegisterValueChangedCallback(evt => Edit("修改转向", () => module.AllowTurn = evt.newValue, refresh: false));
                    inspector.Add(turn);
                }
                AddInt("开始 Tick", module.StartTick, value => module.StartTick = value, refreshWorkspace: true,
                    tooltip: "包含此 Tick。每秒 64 Tick。");
                AddInt("结束 Tick", module.EndTick, value => module.EndTick = value, refreshWorkspace: true,
                    tooltip: module.Type == "Vfx" ? "完整播放范围的终点，不包含此 Tick。到达时清除粒子和刀光；消退时间也应包含在条带内。"
                        : module.Type == "Audio" ? "声音播放范围的终点，不包含此 Tick。到达时停止片段或循环声音。"
                        : "不包含此 Tick，必须大于开始 Tick。");
                return;
            }
            SkillNodeData node = graph.Nodes.FirstOrDefault(value => value.Key == selectedNode);
            if (node == null)
            {
                AddDefinitionFields();
                AddChoice("入口节点", graph.EntryNodeKey, IdleKeys(), value => graph.EntryNodeKey = value,
                    "入口必须为空闲节点。", NodeName);
            }
            else if (selectedTransition >= 0 && selectedTransition < node.Transitions.Count)
                DrawTransition(node, node.Transitions[selectedTransition]);
            else DrawNode(node);
        }

        private void AddDefinitionFields()
        {
            inspector.Add(Heading(graphMode ? "连携图" : "技能"));
            var keyField = new TextField("Key") { isDelayed = true }; keyField.SetValueWithoutNotify(key);
            keyField.SetEnabled(string.IsNullOrEmpty(filePath));
            keyField.tooltip = "Key 由文件名确定；已保存配置保持稳定，可通过“复制为新配置”创建新 Key。";
            keyField.RegisterValueChangedCallback(evt => Edit("修改配置 Key", () => key = evt.newValue, refresh: false));
            inspector.Add(keyField);
            AddText("显示名称", graphMode ? graph.DisplayName : skill.DisplayName, value =>
            {
                if (graphMode) graph.DisplayName = value; else skill.DisplayName = value;
            });
        }

        private void DrawNode(SkillNodeData node)
        {
            inspector.Add(Heading("节点"));
            var nodeKey = new TextField("节点 Key") { value = node.Key, isReadOnly = true }; inspector.Add(nodeKey);
            AddText("显示名称", node.DisplayName, value => node.DisplayName = value, refresh: true);
            AddChoice("引用技能", node.SkillKey, new[] { "" }.Concat(skills.Keys), value =>
            {
                bool wasIdle = string.IsNullOrEmpty(node.SkillKey);
                node.SkillKey = value;
                node.OnCompletedNodeKey = string.IsNullOrEmpty(value) ? "" : graph.EntryNodeKey;
                if (string.IsNullOrEmpty(value))
                {
                    node.IsHead = node.IsTail = false;
                    foreach (var edge in node.Transitions) { edge.BufferStartTick = 0; edge.TransitionStartTick = 0; }
                }
                else if (wasIdle) node.IsHead = node.IsTail = true;
            }, format: value => skills.TryGetValue(value, out var definition) ? DisplayName(definition.DisplayName, value) : value);
            if (!string.IsNullOrEmpty(node.SkillKey))
            {
                var head = new Toggle("连招头节点") { value = node.IsHead, tooltip = "路由和其他连招只能从头节点进入这条链" };
                head.RegisterValueChangedCallback(evt => Edit("修改连招头节点", () => node.IsHead = evt.newValue)); inspector.Add(head);
                var tail = new Toggle("连招尾节点") { value = node.IsTail, tooltip = "尾节点不能继续进入中段；单节点连招可以同时是头和尾" };
                tail.RegisterValueChangedCallback(evt => Edit("修改连招尾节点", () => node.IsTail = evt.newValue)); inspector.Add(tail);
                AddChoice("完成后前往", node.OnCompletedNodeKey, graph.Nodes.Select(value => value.Key), value => node.OnCompletedNodeKey = value, format: NodeName);
                inspector.Add(new Button(() => { if (ConfirmSwitch()) LoadDocument(false, node.SkillKey); }) { text = "打开引用的技能" });
            }
            inspector.Add(Heading("后续转换"));
            for (int i = 0; i < node.Transitions.Count; i++)
            {
                int index = i; var edge = node.Transitions[i];
                var button = new Button(() => { selectedTransition = index; RefreshSelection(); })
                    { text = $"{(edge.Automatic ? "自动" : edge.Input)} → {NodeName(edge.ToNodeKey)}", tooltip = $"{edge.ToNodeKey} · 顺序 {i + 1}，优先级 {edge.Priority}" };
                button.AddToClassList("skill-transition-row"); inspector.Add(button);
            }
        }

        private void DrawTransition(SkillNodeData node, SkillTransitionData edge)
        {
            inspector.Add(Heading("转换"));
            var source = new Label(NodeName(node.Key) + " → " + NodeName(edge.ToNodeKey)); source.AddToClassList("skill-subtitle"); inspector.Add(source);
            AddChoice("目标节点", edge.ToNodeKey, graph.Nodes.Select(value => value.Key), value => edge.ToNodeKey = value, format: NodeName);
            var automatic = new Toggle("自动转换") { value = edge.Automatic, tooltip = "窗口内条件满足时自动转换，不需要新的输入。" };
            automatic.RegisterValueChangedCallback(evt => Edit("修改转换触发", () => edge.Automatic = evt.newValue));
            inspector.Add(automatic);
            if (!edge.Automatic) AddText("输入标识", edge.Input, value => edge.Input = value, refresh: true);
            bool idle = string.IsNullOrEmpty(node.SkillKey);
            if (!edge.Automatic)
                AddInt("缓冲开始", edge.BufferStartTick, value => edge.BufferStartTick = value, enabled: !idle || edge.BufferStartTick != 0,
                    tooltip: "相对来源技能的 Tick；从此时开始接收缓存输入。");
            AddInt("切换开始", edge.TransitionStartTick, value => edge.TransitionStartTick = value, enabled: !idle || edge.TransitionStartTick != 0,
                tooltip: "相对来源技能的 Tick；不能早于缓冲开始。");
            var unbounded = new Toggle("随技能结束") { value = edge.TransitionEndTick == int.MaxValue,
                tooltip = "启用后不单独限制转换终点，窗口随来源技能结束。" };
            unbounded.RegisterValueChangedCallback(evt => Edit("修改转换上限", () => edge.TransitionEndTick = evt.newValue
                ? int.MaxValue : (!idle && skills.TryGetValue(node.SkillKey, out var data) ? data.DurationTicks : Math.Max(1, edge.TransitionStartTick + 1))));
            inspector.Add(unbounded);
            if (edge.TransitionEndTick != int.MaxValue) AddInt("切换结束", edge.TransitionEndTick, value => edge.TransitionEndTick = value,
                tooltip: "相对来源技能的 Tick，不包含此 Tick。");
            AddText("布尔条件", edge.RequiredBool, value => edge.RequiredBool = value, refresh: true, tooltip: "可留空。设置后需要指定布尔参数满足要求。");
            if (!string.IsNullOrEmpty(edge.RequiredBool))
            {
                var required = new Toggle("要求为 true") { value = edge.RequiredValue };
                required.RegisterValueChangedCallback(evt => Edit("修改布尔条件", () => edge.RequiredValue = evt.newValue, refresh: false));
                inspector.Add(required);
            }
            AddInt("优先级", edge.Priority, value => edge.Priority = value, tooltip: "值越大越先尝试；相同值按配置顺序。");
            var order = new VisualElement(); order.AddToClassList("skill-row");
            var up = new Button(() => MoveTransition(node, -1)) { text = "上移" }; up.SetEnabled(selectedTransition > 0); order.Add(up);
            var down = new Button(() => MoveTransition(node, 1)) { text = "下移" }; down.SetEnabled(selectedTransition + 1 < node.Transitions.Count); order.Add(down);
            inspector.Add(order);
        }

        private void AddText(string label, string value, Action<string> assign, bool refresh = false, string tooltip = "")
        {
            var field = new TextField(label) { isDelayed = true, tooltip = tooltip }; field.SetValueWithoutNotify(value ?? "");
            field.RegisterValueChangedCallback(evt => Edit("修改" + label, () => assign(evt.newValue), refresh)); inspector.Add(field);
        }

        private void AddInt(string label, int value, Action<int> assign, bool refreshWorkspace = false, bool enabled = true, string tooltip = "")
        {
            var field = new IntegerField(label) { isDelayed = true, tooltip = tooltip }; field.SetValueWithoutNotify(value); field.SetEnabled(enabled);
            field.RegisterValueChangedCallback(evt => Edit("修改" + label, () => assign(evt.newValue), refreshWorkspace)); inspector.Add(field);
        }

        private void AddNonNegative(string label, long raw, Action<long> assign, string tooltip)
        {
            var field = new DoubleField(label) { isDelayed = true, formatString = "0.########", tooltip = tooltip };
            field.SetValueWithoutNotify(Fix64.FromRaw(raw).ToDouble());
            field.RegisterValueChangedCallback(evt =>
            {
                try
                {
                    long value = PhysicsConfigGUI.Raw(evt.newValue);
                    if (value < 0) throw new ArgumentOutOfRangeException(label, label + "不能小于零。");
                    Edit("修改" + label, () => assign(value), refresh: false);
                }
                catch (Exception error) when (error is ArgumentException || error is OverflowException)
                {
                    field.SetValueWithoutNotify(evt.previousValue); ShowError(error.Message);
                }
            });
            inspector.Add(field);
        }

        private string NodeName(string nodeKey) => DisplayName(graph.Nodes.FirstOrDefault(node => node.Key == nodeKey)?.DisplayName, nodeKey);

        private void AddChoice(string label, string value, IEnumerable<string> values, Action<string> assign, string tooltip = "", Func<string, string> format = null)
        {
            var choices = values.Append(value ?? "").Distinct(StringComparer.Ordinal).OrderBy(item => item, StringComparer.Ordinal).ToList();
            var row = new VisualElement { tooltip = tooltip }; row.AddToClassList("skill-choice"); row.Add(new Label(label));
            var button = new Button { text = string.IsNullOrEmpty(value) ? "（无） ▾" : (format?.Invoke(value) ?? value) + " ▾", tooltip = value };
            button.clicked += () => new KeyDropdown(label, choices, selected => Edit("修改" + label, () => assign(selected)), format)
                .Show(button.worldBound);
            row.Add(button); inspector.Add(row);
        }

        private CueLibrary GetPreviewCueLibrary() => previewProfile != null && previewProfile.Prefab != null
            ? previewProfile.Prefab.GetComponentInChildren<ActorCueView>(true)?.Library : null;

        private void AddCueChoice(string label, string value, Dictionary<string, CueBinding> bindings, bool audio, Action<string> assign, bool optional = false)
        {
            const string hint = "资源 Key 可直接绑定，也可按武器和移动速度映射到实际资源；列表按模块开始时的预览状态解析，技能配置保存逻辑 Key。";
            if (bindings == null) { AddText(label, value, assign, tooltip: hint); return; }
            var keys = bindings.Where(pair => audio ? pair.Value?.AudioClips?.Any(clip => clip != null) == true
                    : pair.Value?.Prefab != null).Select(pair => pair.Key).ToArray();
            AddChoice(label, value, optional ? keys.Prepend("") : keys, assign, hint);
            if (!string.IsNullOrEmpty(value) && !keys.Contains(value, StringComparer.Ordinal))
                inspector.Add(new HelpBox(label + "在模块开始时的预览武器及速度下没有可用资源，请检查绑定和变体映射。", HelpBoxMessageType.Warning));
        }

        private void AddCueLibraryHint(CueLibrary library)
        {
            if (library == null)
                inspector.Add(new HelpBox("预览模型未绑定提示库；资源 Key 需在角色 View 中绑定。", HelpBoxMessageType.Info));
        }

        private IEnumerable<string> IdleKeys() => graph.Nodes.Where(value => string.IsNullOrEmpty(value.SkillKey)).Select(value => value.Key);
        private static Label Heading(string text) { var label = new Label(text); label.AddToClassList("skill-heading"); return label; }

        private void OpenDetector(string detectorKey)
        {
            if (detectorEditor != null)
            {
                detectorEditor.Saved -= OnDetectorsSaved;
                detectorEditor.Changed -= OnDetectorChanged;
                detectorEditor.PreviewTargetChanged -= OnPreviewTargetChanged;
            }
            detectorEditor = HitDetectorEditorWindow.Open(detectorKey, graphMode ? "" : key, graphMode ? null : skill, previewTick);
            detectorEditor.SetPreviewTarget(previewProfile);
            detectorEditor.Saved += OnDetectorsSaved;
            detectorEditor.Changed += OnDetectorChanged;
            detectorEditor.PreviewTargetChanged += OnPreviewTargetChanged;
            OnDetectorChanged(detectorEditor.SelectedKey, detectorEditor.PreviewData);
        }

        private void OnDetectorsSaved()
        {
            detectorDraft = null; detectorDraftKey = null;
            LoadLibrary(); RefreshInspector(); RefreshHeader(); RefreshSkillPreview();
        }

        private void OnDetectorChanged(string detectorKey, HitDetectorData data)
        {
            detectorDraftKey = detectorKey; detectorDraft = data; RefreshSkillPreview();
        }

        private void OnPreviewTargetChanged(SkillPreviewProfile profile)
        {
            previewProfile = profile; RememberPreviewProfile(); RefreshDocument();
        }

        private string PreviewProfilePreference => "Zelda.SkillPreviewProfile." + Application.dataPath;

        private void RememberPreviewProfile()
        {
            if (previewProfile == null) EditorPrefs.DeleteKey(PreviewProfilePreference);
            else EditorPrefs.SetString(PreviewProfilePreference, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(previewProfile)));
        }

        private void RestorePreviewProfile()
        {
            if (previewProfile == null)
            {
                string path = AssetDatabase.GUIDToAssetPath(EditorPrefs.GetString(PreviewProfilePreference, ""));
                if (!string.IsNullOrEmpty(path)) previewProfile = AssetDatabase.LoadAssetAtPath<SkillPreviewProfile>(path);
                if (previewProfile == null)
                {
                    var profiles = AssetDatabase.FindAssets("t:SkillPreviewProfile")
                        .Select(guid => AssetDatabase.LoadAssetAtPath<SkillPreviewProfile>(AssetDatabase.GUIDToAssetPath(guid)))
                        .Where(profile => !profile.PreviewOnly).ToArray();
                    if (profiles.Length == 1) previewProfile = profiles[0];
                }
            }
            if (previewProfile != null) RememberPreviewProfile();
        }

        private void SelectSkillPreviewProfile()
        {
            if (graphMode || previewProfile?.ActorConfig == null || !skillCategories.TryGetValue(key, out var category)) return;
            WeaponKind? kind = category switch
            {
                LibraryCategory.OneHanded => WeaponKind.OneHanded,
                LibraryCategory.TwoHanded => WeaponKind.TwoHanded,
                LibraryCategory.Spear => WeaponKind.Spear,
                _ => null
            };
            if (!kind.HasValue) return;
            var profiles = AssetDatabase.FindAssets("t:SkillPreviewProfile")
                .Select(guid => AssetDatabase.LoadAssetAtPath<SkillPreviewProfile>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(profile => profile.ActorConfig == previewProfile.ActorConfig && profile.WeaponKind == kind.Value).ToArray();
            if (profiles.Length != 1 || previewProfile == profiles[0]) return;
            previewProfile = profiles[0]; RememberPreviewProfile();
            if (detectorEditor != null) detectorEditor.SetPreviewTarget(previewProfile);
        }

        private void SetPreviewTick(int tick, bool stopPlayback = true)
        {
            if (stopPlayback) StopPreviewClock();
            previewTick = Mathf.Clamp(tick, 0, PreviewDuration);
            previewTickField?.SetValueWithoutNotify(previewTick);
            timeline?.SetPlayhead(previewTick);
            if (detectorEditor != null) detectorEditor.SetTick(previewTick);
            RefreshSkillPreview();
        }

        private (string Key, HitDetectorData Data) PreviewDetector()
        {
            var module = selectedModule >= 0 && selectedModule < skill.Modules.Count && skill.Modules[selectedModule].Type == "Hit"
                ? skill.Modules[selectedModule] : skill.Modules.FirstOrDefault(m => m.Type == "Hit");
            string detectorKey = module?.DetectorKey ?? "";
            if (detectorEditor != null && detectorEditor.SelectedKey == detectorKey
                && detectorKey == detectorDraftKey && detectorDraft != null) return (detectorKey, detectorDraft);
            detectors.TryGetValue(detectorKey, out var data); return (detectorKey, data);
        }

        private void RefreshSkillPreview()
        {
            if (graphMode || skillPreview == null) return;
            var detector = PreviewDetector();
            skillPreview.SetHurtboxes(showHurtboxes, previewHurtbox);
            skillPreview.Refresh(previewProfile, key, skill, detector.Key, detector.Data, previewTick, showEffects: true);
            if (previewStatus != null) previewStatus.text = string.IsNullOrEmpty(skillPreview.Status)
                ? detector.Data == null && skill.Modules.Any(m => m.Type == "Hit") ? "请选择命中检测器"
                    : $"{previewTick} Tick · {(skillPreview.IsHitActive ? "Hit 生效" : "Hit 未生效")}" : skillPreview.Status;
            if (previewStatus != null && string.IsNullOrEmpty(skillPreview.Status)
                && previewTick >= skill.DurationTicks && PreviewDuration > skill.DurationTicks)
                previewStatus.text += " · 音效尾部";
            if (previewStatus != null && string.IsNullOrEmpty(skillPreview.Status)
                && previewProfile?.AnimationSet?.SkillAnimations?.Any(binding => !string.IsNullOrEmpty(binding.MovingState)
                    && skill.Modules.Any(module => module.Type == "Animation" && module.AnimationKey == binding.Key)) == true)
                previewStatus.text += " · 主状态预览";
            previewViewport?.MarkDirtyRepaint();
        }

        private void CloseSkillPreview()
        {
            StopPreviewClock();
            skillPreview?.Dispose(); skillPreview = null;
        }

        private void StopPreviewClock(bool finishAudio = false)
        {
            previewPlaying = false;
            previewRemainder = 0;
            if (finishAudio) skillPreview?.FinishAudio();
            else skillPreview?.StopAudio();
            if (previewPlayButton != null) previewPlayButton.text = "▶";
        }

        private void OnPreviewPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) StopPreviewClock();
        }

        private void UpdatePreviewClock()
        {
            skillPreview?.UpdateAudio();
            if (!previewPlaying || graphMode || skillPreview == null) return;
            double now = EditorApplication.timeSinceStartup;
            previewRemainder += (now - previewTime) * 64; previewTime = now;
            int ticks = (int)previewRemainder;
            if (ticks <= 0) return;
            previewRemainder -= ticks;
            int targetTick = Mathf.Min(previewTick + ticks, PreviewDuration);
            if (previewSound) skillPreview.AdvanceAudio(targetTick);
            SetPreviewTick(targetTick, false);
            if (previewTick >= PreviewDuration) StopPreviewClock(finishAudio: true);
        }
        private static string DisplayName(string name, string fallback) => string.IsNullOrWhiteSpace(name) ? fallback : name;

        private void SelectModule(int index)
        {
            selectedModule = index;
            var selected = index < 0 ? null : skill.Modules[index];
            foreach (var list in moduleLists)
            {
                int local = selected == null ? -1 : list.View.itemsSource.IndexOf(selected);
                list.View.SetSelectionWithoutNotify(local < 0 ? Array.Empty<int>() : new[] { local });
            }
            timeline?.Select(index); RefreshInspector(); RefreshSkillPreview();
        }

        private void RefreshSelection()
        {
            graphView?.Bind(graph, layout.Nodes, selectedNode, selectedTransition); RefreshInspector();
        }

        private void RemoveModule()
        {
            if (selectedModule < 0 || selectedModule >= skill.Modules.Count) return;
            Edit("移除技能模块", () => skill.Modules.RemoveAt(selectedModule));
        }

        internal static string ModuleGroupName(SkillModuleGroup group) => group switch
        {
            SkillModuleGroup.Presentation => "动作表现", SkillModuleGroup.State => "状态控制",
            SkillModuleGroup.HitAndEffect => "命中与效果", SkillModuleGroup.Movement => "位移",
            _ => throw new ArgumentOutOfRangeException(nameof(group))
        };

        internal static string ModuleName(string type) => type == "Animation" ? "动画" : type == "Hit" ? "命中"
            : type == "Vfx" ? "特效" : type == "Audio" ? "音效"
            : type == "Weapon" ? "武器姿态" : type == "Move" ? "移动" : type;

        private void AddModule(string type)
        {
            Edit("添加" + ModuleName(type) + "模块", () =>
            {
                skill.Modules.Add(new SkillModuleData { Type = type, StartTick = 0,
                    EndTick = type == "Weapon" ? 1 : Mathf.Max(1, skill.DurationTicks) });
                selectedModule = skill.Modules.Count - 1;
            });
        }

        private void AddNode(string skillKey, Vector2 position)
        {
            if (!graphMode) return;
            if (!string.IsNullOrEmpty(skillKey) && !skills.ContainsKey(skillKey)) { ShowError("技能不存在：" + skillKey); return; }
            Edit("添加技能节点", () =>
            {
                string nodeKey = UniqueKey(string.IsNullOrEmpty(skillKey) ? "idle" : "node", graph.Nodes.Select(value => value.Key));
                graph.Nodes.Add(new SkillNodeData { Key = nodeKey, SkillKey = skillKey,
                    IsHead = !string.IsNullOrEmpty(skillKey), IsTail = !string.IsNullOrEmpty(skillKey),
                    OnCompletedNodeKey = string.IsNullOrEmpty(skillKey) ? "" : graph.EntryNodeKey });
                layout.Nodes.Add(new SkillNodeLayout { Key = nodeKey, Position = position });
                selectedNode = nodeKey; selectedTransition = -1;
            });
        }

        private void ConnectNodes(string from, string to)
        {
            var node = graph.Nodes.First(value => value.Key == from);
            Edit("连接技能节点", () =>
            {
                node.Transitions.Add(new SkillTransitionData { ToNodeKey = to, Input = "Attack" });
                selectedNode = from; selectedTransition = node.Transitions.Count - 1;
            });
        }

        private void RemoveSelection()
        {
            var node = graph.Nodes.FirstOrDefault(value => value.Key == selectedNode);
            if (node == null) return;
            if (selectedTransition >= 0 && selectedTransition < node.Transitions.Count)
            {
                Edit("移除转换", () => { node.Transitions.RemoveAt(selectedTransition); selectedTransition = -1; }); return;
            }
            if (node.Key == graph.EntryNodeKey || graph.Nodes.Any(value => value.OnCompletedNodeKey == node.Key))
            { ShowError("该节点仍是入口或技能完成目标，请先修改对应引用。"); return; }
            Edit("移除技能节点", () =>
            {
                graph.Nodes.Remove(node); layout.Nodes.RemoveAll(value => value.Key == node.Key);
                foreach (var other in graph.Nodes) other.Transitions.RemoveAll(value => value.ToNodeKey == node.Key);
                selectedNode = ""; selectedTransition = -1;
            });
        }

        private void MoveTransition(SkillNodeData node, int offset)
        {
            int next = selectedTransition + offset;
            if (next < 0 || next >= node.Transitions.Count) return;
            Edit("调整转换顺序", () =>
            {
                var edge = node.Transitions[selectedTransition]; node.Transitions.RemoveAt(selectedTransition);
                node.Transitions.Insert(next, edge); selectedTransition = next;
            });
        }

        private void Edit(string undoName, Action change, bool refresh = true)
        {
            StopPreviewClock();
            Undo.RecordObject(draft, undoName); change();
            if (graphMode && graphView != null)
            {
                graphView.Bind(graph, layout.Nodes, selectedNode, selectedTransition);
                if (refresh) RefreshInspector();
                RefreshHeader();
            }
            else if (refresh) RefreshDocument();
            else
            {
                RefreshHeader(); RefreshSkillPreview();
                if (detectorEditor != null) detectorEditor.SetContext(key, skill, previewTick);
            }
        }

        private string ConfigJson(bool pretty = false) => graphMode ? JsonUtility.ToJson(graph, pretty) : JsonUtility.ToJson(skill, pretty);
        private string LayoutJson() => graphMode ? JsonUtility.ToJson(layout) : "";
        private string LayoutPreference => "Zelda.SkillLayout." + Application.dataPath + "." + key;

        private void RefreshHeader()
        {
            hasUnsavedChanges = ConfigJson() != savedJson || LayoutJson() != savedLayout;
            if (configTitle == null) return;
            string name = DisplayName(graphMode ? graph.DisplayName : skill.DisplayName, key);
            configTitle.text = name + (hasUnsavedChanges ? " *" : ""); configTitle.tooltip = filePath;
            configKey.text = name == key ? "" : key;
            configKey.EnableInClassList("skill-hidden", name == key);
            skillTab.SetValueWithoutNotify(!graphMode); graphTab.SetValueWithoutNotify(graphMode);
            if (!graphMode && timing != null) timing.text = PreviewDuration > skill.DurationTicks
                ? $"动作 {skill.DurationTicks} Tick · 音效至 {PreviewDuration} Tick"
                : $"{skill.DurationTicks} Tick · {skill.DurationTicks / 64d:0.###} 秒";
            ShowError(ValidateDocument());
        }

        private string ValidateDocument()
        {
            try
            {
                if (!string.IsNullOrEmpty(libraryError)) return libraryError;
                if (!string.IsNullOrEmpty(filePath) && !File.Exists(filePath))
                    return "配置文件已被外部删除，当前草稿已保留；请重新载入或复制为新配置。";
                SkillConfigFiles.ValidateKey(key);
                var allSkills = new Dictionary<string, SkillConfigData>(skills, StringComparer.Ordinal);
                var allGraphs = new Dictionary<string, SkillGraphConfigData>(graphs, StringComparer.Ordinal);
                if (graphMode) allGraphs[key] = graph; else allSkills[key] = skill;
                SkillConfigFiles.BuildLibrary(allSkills, allGraphs);
                return "";
            }
            catch (Exception error) { return error.Message; }
        }

        private void ShowError(string error)
        {
            if (validation == null) return;
            validation.text = error; validation.EnableInClassList("skill-hidden", string.IsNullOrEmpty(error));
        }

        private void OnProjectChanged()
        {
            StopPreviewClock();
            if (!LoadLibrary()) return;
            ReconcileDocument();
            RefreshHeader();
        }

        private void ReconcileDocument()
        {
            if (!string.IsNullOrEmpty(libraryError) || (loaded && (hasUnsavedChanges || string.IsNullOrEmpty(filePath)))) return;
            if (loaded && File.Exists(filePath) && File.ReadAllText(filePath) == loadedText) return;
            IEnumerable<string> keys = graphMode ? graphs.Keys : skills.Keys;
            string target = loaded && keys.Contains(key) ? key : keys.OrderBy(value => value, StringComparer.Ordinal).FirstOrDefault();
            if (target == null) NewDocument(graphMode, confirm: false);
            else LoadDocument(graphMode, target);
        }

        private bool LoadLibrary()
        {
            try
            {
                var newSkills = SkillConfigFiles.LoadSkills(); var newGraphs = SkillConfigFiles.LoadGraphs();
                var newDetectors = SkillConfigFiles.LoadDetectors();
                var newActors = SkillConfigFiles.LoadActors();
                var categories = BuildLibraryCategories(newActors.Values, newGraphs);
                animationSets = AssetDatabase.FindAssets("t:CharacterAnimSet")
                    .Select(guid => AssetDatabase.LoadAssetAtPath<CharacterAnimSet>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
                skills = newSkills; graphs = newGraphs; detectors = newDetectors;
                skillCategories = categories.Skills; graphCategories = categories.Graphs; libraryError = "";
                if (!Enum.IsDefined(typeof(LibraryCategory), libraryCategory)) libraryCategory = LibraryCategory.All;
                categoryFilter?.SetValueWithoutNotify(CategoryName(libraryCategory));
                RefreshLists(); return true;
            }
            catch (Exception error)
            {
                libraryError = "读取技能库失败：" + error.Message; ShowError(libraryError); return false;
            }
        }

        private void RefreshLists()
        {
            if (skillList == null) return;
            bool Match(string entryKey, string name) => entryKey.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || (name ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
            visibleSkills = skills.Where(pair => MatchCategory(skillCategories, pair.Key) && Match(pair.Key, pair.Value.DisplayName))
                .Select(pair => pair.Key).OrderBy(value => value, StringComparer.Ordinal).ToList();
            visibleGraphs = graphs.Where(pair => MatchCategory(graphCategories, pair.Key) && Match(pair.Key, pair.Value.DisplayName))
                .Select(pair => pair.Key).OrderBy(value => value, StringComparer.Ordinal).ToList();
            libraryCount.text = $"技能 {visibleSkills.Count}/{skills.Count} · 图 {visibleGraphs.Count}/{graphs.Count}";
            refreshingLists = true;
            try
            {
                skillList.itemsSource = visibleSkills; skillList.Rebuild(); graphList.itemsSource = visibleGraphs; graphList.Rebuild();
                int skillIndex = visibleSkills.IndexOf(graphMode ? lastSkillKey : key), graphIndex = visibleGraphs.IndexOf(graphMode ? key : lastGraphKey);
                skillList.SetSelectionWithoutNotify(skillIndex < 0 ? Array.Empty<int>() : new[] { skillIndex });
                graphList.SetSelectionWithoutNotify(graphIndex < 0 ? Array.Empty<int>() : new[] { graphIndex });
            }
            finally { refreshingLists = false; }
        }

        private static string CategoryName(LibraryCategory category) => category switch
        {
            LibraryCategory.Character => "角色通用",
            LibraryCategory.OneHanded => "单手武器",
            LibraryCategory.TwoHanded => "双手武器",
            LibraryCategory.Spear => "长枪",
            LibraryCategory.Unclassified => "未分类",
            _ => "全部类型"
        };

        private static (Dictionary<string, LibraryCategory> Skills, Dictionary<string, LibraryCategory> Graphs) BuildLibraryCategories(
            IEnumerable<ActorConfig> actors, IDictionary<string, SkillGraphConfigData> graphs)
        {
            var skillCategories = new Dictionary<string, LibraryCategory>(StringComparer.Ordinal);
            var graphCategories = new Dictionary<string, LibraryCategory>(StringComparer.Ordinal);
            void Mark(Dictionary<string, LibraryCategory> entries, string entryKey, LibraryCategory category)
            {
                if (string.IsNullOrEmpty(entryKey) || category == LibraryCategory.All) return;
                entries.TryGetValue(entryKey, out var previous); entries[entryKey] = previous | category;
            }
            foreach (var weapon in ItemConfigFiles.LoadItems().Values.SelectMany(item => item.Modules)
                .Where(module => module.Type == "Weapon").Select(module => module.Weapon))
            {
                var category = weapon.Kind switch
                {
                    WeaponKind.OneHanded => LibraryCategory.OneHanded,
                    WeaponKind.TwoHanded => LibraryCategory.TwoHanded,
                    WeaponKind.Spear => LibraryCategory.Spear,
                    _ => LibraryCategory.All
                };
                Mark(graphCategories, weapon.SkillGraphKey, category);
            }
            foreach (var component in actors.SelectMany(actor => actor.Components))
            {
                if (component.Type == nameof(CombatStateComp))
                {
                    var combat = component.CombatState ?? new CombatStateConfig();
                    foreach (string skillKey in new[] { combat.HitSkillKey, combat.LaunchSkillKey, combat.GetUpSkillKey })
                        Mark(skillCategories, skillKey, LibraryCategory.Character);
                }
            }
            foreach (var entry in graphCategories)
                if (graphs.TryGetValue(entry.Key, out var graph))
                    foreach (var node in graph.Nodes) Mark(skillCategories, node.SkillKey, entry.Value);
            return (skillCategories, graphCategories);
        }

        private bool MatchCategory(Dictionary<string, LibraryCategory> categories, string entryKey)
        {
            if (libraryCategory == LibraryCategory.All) return true;
            bool classified = categories.TryGetValue(entryKey, out var category);
            return libraryCategory == LibraryCategory.Unclassified ? !classified : classified && (category & libraryCategory) != 0;
        }

        private void SwitchMode(bool value)
        {
            if (graphMode == value || !ConfirmSwitch()) { RefreshHeader(); return; }
            string target = value ? lastGraphKey : lastSkillKey;
            IEnumerable<string> keys = value ? graphs.Keys : skills.Keys;
            if (!keys.Contains(target)) target = keys.OrderBy(item => item, StringComparer.Ordinal).FirstOrDefault();
            if (target == null) NewDocument(value, confirm: false); else LoadDocument(value, target);
        }

        private void LoadDocument(bool isGraph, string documentKey)
        {
            try
            {
                SkillConfigFiles.ValidateKey(documentKey);
                string path = Path.Combine(isGraph ? SkillConfigFiles.GraphsDirectory : SkillConfigFiles.SkillsDirectory, documentKey + ".json");
                string text = File.ReadAllText(path);
                SkillConfigData newSkill = isGraph ? null : JsonUtility.FromJson<SkillConfigData>(text);
                SkillGraphConfigData newGraph = isGraph ? JsonUtility.FromJson<SkillGraphConfigData>(text) : null;
                if (isGraph ? newGraph?.Nodes == null || newGraph.Nodes.Any(node => node == null || node.Transitions == null || node.Transitions.Any(edge => edge == null))
                    : newSkill?.Modules == null || newSkill.Modules.Any(module => module == null))
                    throw new InvalidDataException("配置缺少完整的节点、转换或模块列表。");
                Undo.ClearUndo(draft); graphMode = isGraph; key = documentKey; filePath = path; loadedText = text;
                if (isGraph) { graph = newGraph; lastGraphKey = key; } else { skill = newSkill; lastSkillKey = key; }
                layout = new GraphLayout();
                if (isGraph && EditorPrefs.HasKey(LayoutPreference)) layout = JsonUtility.FromJson<GraphLayout>(EditorPrefs.GetString(LayoutPreference));
                if (isGraph) InitializeLayout();
                selectedModule = 0; selectedNode = ""; selectedTransition = -1; loaded = true;
                savedJson = ConfigJson(); savedLayout = LayoutJson(); hasUnsavedChanges = false;
                SelectSkillPreviewProfile();
                RefreshLists(); RefreshDocument();
            }
            catch (Exception error) { RefreshLists(); ShowError("打开失败：" + error.Message); }
        }

        private void NewDocument(bool isGraph, bool confirm = true)
        {
            if (confirm && !ConfirmSwitch()) return;
            Undo.ClearUndo(draft); graphMode = isGraph; filePath = ""; loadedText = "";
            key = UniqueKey(isGraph ? "new_graph" : "new_skill", isGraph ? graphs.Keys : skills.Keys);
            skill = new SkillConfigData(); graph = new SkillGraphConfigData();
            graph.Nodes.Add(new SkillNodeData { Key = "idle" }); graph.EntryNodeKey = "idle";
            layout = new GraphLayout(); selectedModule = -1; selectedNode = ""; selectedTransition = -1; loaded = true;
            if (isGraph) InitializeLayout();
            savedJson = ""; savedLayout = ""; RefreshDocument();
        }

        private void InitializeLayout()
        {
            layout ??= new GraphLayout(); layout.Nodes ??= new List<SkillNodeLayout>();
            bool legacy = layout.Nodes.All(entry =>
            {
                if (entry == null) return true;
                int index = graph.Nodes.FindIndex(node => node.Key == entry.Key);
                return index >= 0 && entry.Position == new Vector2(60f + index * 300f, 120f);
            });
            var arranged = SkillGraphAutoLayout.Create(graph);
            if (legacy) layout.Nodes = arranged;
            else
                foreach (var entry in arranged)
                    if (!layout.Nodes.Any(existing => existing != null && existing.Key == entry.Key)) layout.Nodes.Add(entry);
        }

        private void DuplicateDocument()
        {
            Undo.ClearUndo(draft); key = UniqueKey(key + "_copy", graphMode ? graphs.Keys : skills.Keys);
            filePath = ""; loadedText = ""; savedJson = ""; savedLayout = ""; RefreshDocument();
        }

        private static string UniqueKey(string prefix, IEnumerable<string> keys)
        {
            var used = new HashSet<string>(keys, StringComparer.Ordinal); string value = prefix;
            for (int i = 2; used.Contains(value); i++) value = prefix + "_" + i;
            return value;
        }

        private bool SaveDocument()
        {
            try
            {
                if (!LoadLibrary()) return false;
                string error = ValidateDocument(); if (!string.IsNullOrEmpty(error)) throw new InvalidDataException(error);
                string directory = graphMode ? SkillConfigFiles.GraphsDirectory : SkillConfigFiles.SkillsDirectory;
                string path = Path.Combine(directory, key + ".json");
                if (string.IsNullOrEmpty(filePath) && File.Exists(path)) throw new IOException("Key 已存在，请给新配置换一个 Key。");
                if (!string.IsNullOrEmpty(filePath) && (!File.Exists(path) || File.ReadAllText(path) != loadedText))
                    throw new IOException("文件已被外部修改，请重新载入后编辑，或复制为新配置。");
                Directory.CreateDirectory(directory);
                string text = loadedText;
                // 仅移动画布时不重排原 JSON，保证布局保存不会改变模拟配置指纹。
                if (string.IsNullOrEmpty(filePath) || ConfigJson() != savedJson)
                {
                    text = ConfigJson(true) + "\n";
                    File.WriteAllText(path, text);
                }
                if (graphMode) EditorPrefs.SetString(LayoutPreference, LayoutJson());
                filePath = path; loadedText = text; savedJson = ConfigJson(); savedLayout = LayoutJson(); hasUnsavedChanges = false;
                if (graphMode) lastGraphKey = key; else lastSkillKey = key;
                AssetDatabase.Refresh(); LoadLibrary(); RefreshDocument();
                return true;
            }
            catch (Exception error) { ShowError("保存失败：" + error.Message); return false; }
        }

        public override void SaveChanges() { if (SaveDocument()) base.SaveChanges(); }

        private bool ConfirmSwitch()
        {
            if (!hasUnsavedChanges) return true;
            int result = EditorUtility.DisplayDialogComplex("保存 Skill 修改？", saveChangesMessage, "保存", "取消", "放弃修改");
            return result == 2 || (result == 0 && SaveDocument());
        }

        private void ReloadDocument()
        {
            if (!ConfirmSwitch()) return;
            LoadLibrary();
            if (!string.IsNullOrEmpty(filePath)) LoadDocument(graphMode, key); else RefreshDocument();
        }

        private void OnUndoRedo() => RefreshDocument();
        private void OnProjectChange() { StopPreviewClock(); LoadLibrary(); RefreshHeader(); RefreshSkillPreview(); }

        /// <summary>使用编辑器自带的可搜索选择器，引用仍只写入稳定 Key。</summary>
        private sealed class KeyDropdown : AdvancedDropdown
        {
            private sealed class KeyItem : AdvancedDropdownItem
            {
                public readonly string Key;
                public KeyItem(string key, string text) : base(text) => Key = key;
            }

            private readonly string label;
            private readonly List<string> choices;
            private readonly Action<string> select;
            private readonly Func<string, string> format;
            public KeyDropdown(string label, List<string> choices, Action<string> select, Func<string, string> format = null) : base(new AdvancedDropdownState())
            {
                this.label = label; this.choices = choices; this.select = select; this.format = format;
                minimumSize = new Vector2(280, 240);
            }
            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem(label);
                foreach (string choice in choices)
                    root.AddChild(new KeyItem(choice, string.IsNullOrEmpty(choice) ? "（无）" : format == null ? choice : format(choice) + " · " + choice));
                return root;
            }
            protected override void ItemSelected(AdvancedDropdownItem item)
            {
                if (item is KeyItem choice) select(choice.Key);
            }
        }

        private sealed class SkillLibraryDrag : PointerManipulator
        {
            private Vector2 start;
            private bool pressed;
            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down);
                target.RegisterCallback<PointerMoveEvent>(Move);
                target.RegisterCallback<PointerUpEvent>(Up);
                target.RegisterCallback<PointerLeaveEvent>(Leave);
                target.RegisterCallback<DragExitedEvent>(DragExited);
            }
            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(Down);
                target.UnregisterCallback<PointerMoveEvent>(Move);
                target.UnregisterCallback<PointerUpEvent>(Up);
                target.UnregisterCallback<PointerLeaveEvent>(Leave);
                target.UnregisterCallback<DragExitedEvent>(DragExited);
            }
            private void Down(PointerDownEvent evt) { if (evt.button == 0) { pressed = true; start = evt.position; } }
            private void Up(PointerUpEvent evt) => pressed = false;
            private void Leave(PointerLeaveEvent evt) { if (evt.pressedButtons == 0) pressed = false; }
            private void DragExited(DragExitedEvent evt) { pressed = false; DragAndDrop.SetGenericData(SkillGraphView.SkillDragKey, null); }
            private void Move(PointerMoveEvent evt)
            {
                if (!pressed || (evt.pressedButtons & 1) == 0 || Vector2.Distance(start, evt.position) < 5) return;
                pressed = false;
                DragAndDrop.PrepareStartDrag(); DragAndDrop.objectReferences = Array.Empty<UnityEngine.Object>();
                DragAndDrop.SetGenericData(SkillGraphView.SkillDragKey, (string)target.userData);
                DragAndDrop.StartDrag((string)target.userData); evt.StopPropagation();
            }
        }
    }
}
