using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Editor.Configs
{
    public sealed class ActorConfigWindow : EditorWindow
    {
        private const string DefaultFolder = Zelda.Editor.Catalogs.ConfigBuildProcessor.ConfigDirectory + "/Actors";

        private sealed class ComponentOption
        {
            public readonly string Type;
            public readonly string Label;
            public readonly string Description;
            public readonly string[] Dependencies;
            public readonly bool ClientOnly;
            public readonly MemberInfo[] Members;

            public ComponentOption(Type componentType, ActorCompAttribute metadata)
            {
                Type = componentType.Name;
                Label = metadata.Label;
                Description = metadata.Description;
                Dependencies = metadata.Dependencies.Select(type => type.Name).ToArray();
                ClientOnly = metadata.ClientOnly;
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

        // 每次脚本重载后建立一次缓存；不在 OnGUI 中反射扫描。
        // 排序只影响添加菜单，Actor 的装配顺序仍由配置列表决定。
        private static readonly ComponentOption[] Options = TypeCache.GetTypesWithAttribute<ActorCompAttribute>()
            .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
                && typeof(IActorComp).IsAssignableFrom(type))
            .Select(type => new ComponentOption(type, type.GetCustomAttribute<ActorCompAttribute>(false)))
            .OrderBy(option => option.Type, StringComparer.Ordinal)
            .ToArray();

        [SerializeField] private ActorConfig _config = new();
        [SerializeField] private string _filePath = "";
        [SerializeField] private int _selectedComponent;
        private List<string> _configFiles = new();
        private string _search = "";
        private string _validationMessage = "";
        private Vector2 _actorScroll;
        private Vector2 _componentScroll;
        private Vector2 _inspectorScroll;
        private GUIStyle _scopeMarkerStyle;

        private GUIStyle ScopeMarkerStyle => _scopeMarkerStyle ??= new GUIStyle(EditorStyles.miniBoldLabel)
        {
            alignment = TextAnchor.MiddleCenter
        };

        [MenuItem("Tools/Zelda/Actor 配置")]
        public static void OpenWindow()
        {
            GetWindow<ActorConfigWindow>().Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Actor 配置");
            minSize = new Vector2(720, 360);
            saveChangesMessage = "Actor 配置有未保存的修改。";
            RefreshPanel();
            RefreshLibrary();
        }

        private void OnGUI()
        {
            DrawToolbar();

            float errorHeight = string.IsNullOrEmpty(_validationMessage) ? 0
                : EditorStyles.helpBox.CalcHeight(new GUIContent(_validationMessage), position.width - 12) + 12;
            float height = position.height - 30 - errorHeight;
            float actorWidth = Mathf.Clamp(position.width * 0.22f, 170, 240);
            float componentWidth = Mathf.Clamp(position.width * 0.38f, 250, 480);

            DrawActorPane(new Rect(0, 30, actorWidth, height));
            DrawComponentPane(new Rect(actorWidth + 1, 30, componentWidth, height));
            DrawInspectorPane(new Rect(actorWidth + componentWidth + 2, 30,
                position.width - actorWidth - componentWidth - 2, height));

            var separator = new Color(0, 0, 0, 0.25f);
            EditorGUI.DrawRect(new Rect(actorWidth, 30, 1, height), separator);
            EditorGUI.DrawRect(new Rect(actorWidth + componentWidth + 1, 30, 1, height), separator);
            if (errorHeight > 0)
                EditorGUI.HelpBox(new Rect(6, position.height - errorHeight + 6,
                    position.width - 12, errorHeight - 12), _validationMessage, MessageType.Error);
        }

        private void DrawToolbar()
        {
            GUILayout.BeginArea(new Rect(0, 0, position.width, 26));
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar, GUILayout.Height(26)))
            {
                string name = string.IsNullOrEmpty(_filePath) ? "新建 Actor" : Path.GetFileNameWithoutExtension(_filePath);
                GUILayout.Label(new GUIContent(name + (hasUnsavedChanges ? " *" : ""), _filePath), EditorStyles.boldLabel);
                GUILayout.Space(12);
                GUILayout.Label("Actor 类型", GUILayout.Width(65));
                string[] classNames = ActorMgr.Ins.Creators.Keys.ToArray();
                int classIndex = Array.IndexOf(classNames, _config.ClassName);
                EditorGUI.BeginChangeCheck();
                int selectedClass = EditorGUILayout.Popup(classIndex, classNames, EditorStyles.toolbarPopup, GUILayout.Width(140));
                if (EditorGUI.EndChangeCheck() && selectedClass >= 0)
                {
                    Undo.RecordObject(this, "修改 Actor 类型");
                    _config.ClassName = classNames[selectedClass];
                    Changed();
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!hasUnsavedChanges && !string.IsNullOrEmpty(_filePath)))
                {
                    if (GUILayout.Button("保存", EditorStyles.toolbarButton, GUILayout.Width(60)))
                    {
                        TrySave(false);
                        GUIUtility.ExitGUI();
                    }
                }
                var moreLabel = new GUIContent("⋯");
                Rect moreRect = GUILayoutUtility.GetRect(moreLabel, EditorStyles.toolbarButton, GUILayout.Width(30));
                if (GUI.Button(moreRect, moreLabel, EditorStyles.toolbarButton))
                    ShowMoreMenu(moreRect);
            }
            GUILayout.EndArea();
        }

        private void DrawActorPane(Rect rect)
        {
            GUILayout.BeginArea(rect);
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    GUILayout.Label("Actor", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(new GUIContent("↻", "刷新配置列表"), EditorStyles.toolbarButton, GUILayout.Width(26)))
                    {
                        RefreshLibrary();
                        GUIUtility.ExitGUI();
                    }
                }
                GUILayout.Space(6);
                EditorGUI.BeginChangeCheck();
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);
                if (EditorGUI.EndChangeCheck())
                {
                    RefreshLibrary();
                    GUIUtility.ExitGUI();
                }
                GUILayout.Space(4);
                _actorScroll = EditorGUILayout.BeginScrollView(_actorScroll);
                if (_configFiles.Count == 0)
                    GUILayout.Label("没有匹配的配置", EditorStyles.centeredGreyMiniLabel);
                foreach (string path in _configFiles)
                {
                    var label = new GUIContent(Path.GetFileNameWithoutExtension(path), path);
                    if (GUILayout.Toggle(path == _filePath, label, EditorStyles.toolbarButton, GUILayout.Height(28)) && path != _filePath)
                    {
                        if (ConfirmSwitch()) LoadConfig(path);
                        GUIUtility.ExitGUI();
                    }
                }
                EditorGUILayout.EndScrollView();
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("新建", GUILayout.Height(24)))
                    {
                        NewConfig();
                        GUIUtility.ExitGUI();
                    }
                    if (GUILayout.Button("打开…", GUILayout.Height(24)))
                    {
                        OpenConfig();
                        GUIUtility.ExitGUI();
                    }
                }
                GUILayout.Space(4);
            }
            GUILayout.EndArea();
        }

        private void DrawComponentPane(Rect rect)
        {
            GUILayout.BeginArea(rect);
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                    GUILayout.Label("组件", EditorStyles.boldLabel);
                GUILayout.Space(6);
                _componentScroll = EditorGUILayout.BeginScrollView(_componentScroll);
                if (_config.Components.Count == 0)
                    GUILayout.Label("点击下方“添加”", EditorStyles.centeredGreyMiniLabel);
                for (int i = 0; i < _config.Components.Count; i++)
                {
                    ComponentOption option = Options.First(o => o.Type == _config.Components[i].Type);
                    var label = new GUIContent($"{i}: {option.Label}", option.Description + "\n" + option.Type);
                    Rect buttonRect = GUILayoutUtility.GetRect(label, GUI.skin.button,
                        GUILayout.Height(44), GUILayout.ExpandWidth(true));
                    // 使用原生按钮皮肤；Toggle 保留当前选中项的按下状态。
                    if (GUI.Toggle(buttonRect, i == _selectedComponent, label, GUI.skin.button) && i != _selectedComponent)
                    {
                        _selectedComponent = i;
                        GUI.FocusControl(null);
                        Repaint();
                        GUIUtility.ExitGUI();
                    }
                    var marker = option.ClientOnly
                        ? new GUIContent("U", "Unity：仅 Unity 客户端可用")
                        : new GUIContent("G", "General：服务器与 Unity 客户端共用");
                    GUI.Label(new Rect(buttonRect.xMax - 30, buttonRect.y, 22, buttonRect.height),
                        marker, ScopeMarkerStyle);
                    GUILayout.Space(2);
                }
                EditorGUILayout.EndScrollView();
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(_selectedComponent <= 0))
                    {
                        if (GUILayout.Button(new GUIContent("↑", "上移"), GUILayout.Width(28), GUILayout.Height(24)))
                        {
                            MoveComponent(-1);
                            GUIUtility.ExitGUI();
                        }
                    }
                    using (new EditorGUI.DisabledScope(_selectedComponent < 0 || _selectedComponent >= _config.Components.Count - 1))
                    {
                        if (GUILayout.Button(new GUIContent("↓", "下移"), GUILayout.Width(28), GUILayout.Height(24)))
                        {
                            MoveComponent(1);
                            GUIUtility.ExitGUI();
                        }
                    }
                    using (new EditorGUI.DisabledScope(_selectedComponent < 0))
                    {
                        if (GUILayout.Button(new GUIContent("−", "移除组件"), GUILayout.Width(28), GUILayout.Height(24)))
                        {
                            RemoveComponent();
                            GUIUtility.ExitGUI();
                        }
                    }
                    GUILayout.FlexibleSpace();
                    var addLabel = new GUIContent("添加 ▾");
                    // 点击会消耗当前事件，提前取得按钮区域作为菜单锚点。
                    Rect addRect = GUILayoutUtility.GetRect(addLabel, GUI.skin.button,
                        GUILayout.Width(70), GUILayout.Height(24));
                    if (GUI.Button(addRect, addLabel))
                        ShowAddMenu(addRect);
                }
                GUILayout.Space(4);
            }
            GUILayout.EndArea();
        }

        private void DrawInspectorPane(Rect rect)
        {
            ComponentOption option = _selectedComponent < 0 ? null
                : Options.First(o => o.Type == _config.Components[_selectedComponent].Type);
            GUILayout.BeginArea(rect);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                GUILayout.Label("组件参数", EditorStyles.boldLabel);
            _inspectorScroll = EditorGUILayout.BeginScrollView(_inspectorScroll);
            GUILayout.Space(12);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(10);
                using (new EditorGUILayout.VerticalScope())
                {
                    if (option == null)
                        GUILayout.Label("选择一个组件", EditorStyles.centeredGreyMiniLabel);
                    else
                    {
                        GUILayout.Label(new GUIContent(option.Label, option.Type), EditorStyles.boldLabel);
                        if (option.ClientOnly) GUILayout.Label("仅本地玩家", EditorStyles.miniLabel);
                        GUILayout.Space(10);
                        DrawComponentConfig(_config.Components[_selectedComponent]);
                        DrawComponentMembers(option, rect.width - 20);
                    }
                }
                GUILayout.Space(10);
            }
            EditorGUILayout.EndScrollView();
            if (option != null) DrawComponentDependencies(option);
            GUILayout.EndArea();
        }

        private void DrawComponentDependencies(ComponentOption option)
        {
            // 放在参数滚动区之外，始终显示在面板底部。
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(10);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label("依赖组件", EditorStyles.boldLabel);
                    if (option.Dependencies.Length == 0)
                        GUILayout.Label("无", EditorStyles.miniLabel);

                    foreach (string dependency in option.Dependencies)
                    {
                        ComponentOption required = Options.FirstOrDefault(o => o.Type == dependency);
                        bool added = _config.Components.Any(c => c.Type == dependency);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Label(new GUIContent(required?.Label ?? dependency, dependency));
                            GUILayout.FlexibleSpace();
                            GUILayout.Label(added ? "已添加" : "缺失", EditorStyles.miniLabel);
                        }
                    }
                }
                GUILayout.Space(10);
            }
            GUILayout.Space(8);
        }

        private void DrawComponentConfig(CompConfig component)
        {
            if (PhysicsConfigGUI.IsPhysics(component.Type))
            {
                if (PhysicsConfigGUI.Draw(component, () => Undo.RecordObject(this, "修改物理参数"))) Changed();
                if (GUILayout.Button("在场景中预览此 Actor"))
                    Zelda.Editor.Physics.PhysicsPreviewBuilder.CreatePreview(_config);
                GUILayout.Space(12);
                return;
            }
            if (component.Type == nameof(PrefabComp))
            {
                string key = component.Prefab?.PrefabKey ?? "";
                string path = AssetDatabase.GUIDToAssetPath(key);
                // 兼容之前手填的项目资源路径；新选择统一保存 GUID。
                if (string.IsNullOrEmpty(path)) path = key;
                var prefab = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);

                EditorGUI.BeginChangeCheck();
                var selected = (GameObject)EditorGUILayout.ObjectField(new GUIContent("预制体",
                    "点击右侧圆圈选择，或从 Project 窗口拖入预制体。"), prefab, typeof(GameObject), false);
                if (EditorGUI.EndChangeCheck())
                    SetPrefab(component, selected);

                if (!string.IsNullOrEmpty(key) && prefab == null)
                    EditorGUILayout.HelpBox("预制体资源未找到，请重新选择。", MessageType.Warning);
                return;
            }

            if (component.Type == nameof(PlayerComp))
            {
                DrawPlayerMovementConfig(component);
                return;
            }

            if (component.Type != nameof(MoveComp)) return;

            GUILayout.Label("移动配置", EditorStyles.miniLabel);
            long raw = component.Movement?.SpeedRaw ?? MoveConfig.DefaultSpeedRaw;
            EditorGUI.BeginChangeCheck();
            double speed = EditorGUILayout.DelayedDoubleField(new GUIContent("速度（米/秒）",
                "单位方向移动时的速率；0 表示停止。保存后在下次创建角色时生效。"), Fix64.FromRaw(raw).ToDouble());
            if (EditorGUI.EndChangeCheck())
            {
                try
                {
                    if (double.IsNaN(speed) || double.IsInfinity(speed) || speed < 0)
                        throw new ArgumentOutOfRangeException(nameof(speed));
                    Fix64 value = Fix64.FromDecimal((decimal)speed);
                    Undo.RecordObject(this, "修改移动速度");
                    component.Movement = new MoveConfig { SpeedRaw = value.RawValue };
                    Changed();
                }
                catch (Exception error) when (error is OverflowException || error is ArgumentOutOfRangeException)
                {
                    ShowError("请输入大于等于 0、且小于 2147483648 的移动速度。");
                }
            }
            GUILayout.Space(12);
        }

        private void DrawPlayerMovementConfig(CompConfig component)
        {
            var movement = (component.Player ?? new PlayerConfig()).Movement;
            EditorGUI.BeginChangeCheck();
            GUILayout.Label("走跑速度（米/秒）", EditorStyles.miniLabel);
            double walk = EditorGUILayout.DelayedDoubleField("行走速度", Fix64.FromRaw(movement.WalkSpeedRaw).ToDouble());
            double run = EditorGUILayout.DelayedDoubleField("跑步速度", Fix64.FromRaw(movement.RunSpeedRaw).ToDouble());
            GUILayout.Space(8);
            GUILayout.Label("速度响应（米/秒²）", EditorStyles.miniLabel);
            double acceleration = EditorGUILayout.DelayedDoubleField("加速度", Fix64.FromRaw(movement.AccelerationRaw).ToDouble());
            double braking = EditorGUILayout.DelayedDoubleField("减速度", Fix64.FromRaw(movement.BrakingRaw).ToDouble());
            double reversal = EditorGUILayout.DelayedDoubleField("反向加速度", Fix64.FromRaw(movement.ReversalAccelerationRaw).ToDouble());
            GUILayout.Space(8);
            GUILayout.Label("跳跃与下落", EditorStyles.miniLabel);
            double jumpHeight = EditorGUILayout.DelayedDoubleField("跳跃高度（米）", Fix64.FromRaw(movement.JumpHeightRaw).ToDouble());
            double gravity = EditorGUILayout.DelayedDoubleField("重力（米/秒²）", Fix64.FromRaw(movement.GravityRaw).ToDouble());
            double terminalFallSpeed = EditorGUILayout.DelayedDoubleField("最大下落速度（米/秒）", Fix64.FromRaw(movement.TerminalFallSpeedRaw).ToDouble());
            if (EditorGUI.EndChangeCheck())
            {
                try
                {
                    var edited = movement.Clone();
                    // 只量化实际编辑的字段，保留其他配置和未改动 Raw 值的精度。
                    if (walk != Fix64.FromRaw(movement.WalkSpeedRaw).ToDouble()) edited.WalkSpeedRaw = Fix64.FromDecimal((decimal)walk).RawValue;
                    if (run != Fix64.FromRaw(movement.RunSpeedRaw).ToDouble()) edited.RunSpeedRaw = Fix64.FromDecimal((decimal)run).RawValue;
                    if (acceleration != Fix64.FromRaw(movement.AccelerationRaw).ToDouble()) edited.AccelerationRaw = Fix64.FromDecimal((decimal)acceleration).RawValue;
                    if (braking != Fix64.FromRaw(movement.BrakingRaw).ToDouble()) edited.BrakingRaw = Fix64.FromDecimal((decimal)braking).RawValue;
                    if (reversal != Fix64.FromRaw(movement.ReversalAccelerationRaw).ToDouble()) edited.ReversalAccelerationRaw = Fix64.FromDecimal((decimal)reversal).RawValue;
                    if (gravity != Fix64.FromRaw(movement.GravityRaw).ToDouble()) edited.GravityRaw = Fix64.FromDecimal((decimal)gravity).RawValue;
                    if (jumpHeight != Fix64.FromRaw(movement.JumpHeightRaw).ToDouble()) edited.JumpHeightRaw = Fix64.FromDecimal((decimal)jumpHeight).RawValue;
                    if (terminalFallSpeed != Fix64.FromRaw(movement.TerminalFallSpeedRaw).ToDouble()) edited.TerminalFallSpeedRaw = Fix64.FromDecimal((decimal)terminalFallSpeed).RawValue;
                    edited.Validate();
                    Undo.RecordObject(this, "修改玩家移动参数");
                    component.Player ??= new PlayerConfig();
                    component.Player.Movement = edited;
                    Changed();
                }
                catch (Exception error) when (error is OverflowException || error is ArgumentException)
                {
                    ShowError("走跑速度、跳跃高度和重力需大于等于 0，加减速度和最大下落速度需大于 0，且均小于 2147483648。");
                }
            }
            GUILayout.Space(12);
        }

        private void SetPrefab(CompConfig component, GameObject prefab)
        {
            if (prefab != null && !PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                ShowError("请选择 Project 窗口中的预制体资源。");
                return;
            }

            Undo.RecordObject(this, "修改预制体");
            component.Prefab = new PrefabConfig
            {
                PrefabKey = prefab == null ? "" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab))
            };
            Changed();
        }

        private static void DrawComponentMembers(ComponentOption option, float width)
        {
            // 预制体在配置区编辑；玩家组件仍需显示 MoveState 等运行时成员。
            if (option.Type == nameof(PrefabComp)) return;

            if (option.Members.Length == 0)
            {
                GUILayout.Label("此组件没有可显示的字段或属性。", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            GUILayout.Label("运行时状态", EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(true))
            {
                foreach (MemberInfo member in option.Members)
                {
                    if (option.Type == nameof(MoveComp) && member.Name == nameof(MoveComp.Speed)) continue;
                    if (option.Type == nameof(PlayerComp)
                        && (member.Name == nameof(PlayerComp.WalkSpeed) || member.Name == nameof(PlayerComp.RunSpeed)
                            || member.Name == nameof(PlayerComp.Acceleration) || member.Name == nameof(PlayerComp.Braking)
                            || member.Name == nameof(PlayerComp.ReversalAcceleration))) continue;
                    Type valueType = member is FieldInfo field ? field.FieldType : ((PropertyInfo)member).PropertyType;
                    string kind = member is FieldInfo ? "字段" : "属性";
                    var label = new GUIContent(ObjectNames.NicifyVariableName(member.Name),
                        $"{kind}：{member.Name}\n{valueType.FullName}");
                    Rect row = EditorGUILayout.GetControlRect();
                    float labelWidth = Mathf.Min(110, width * 0.4f);
                    EditorGUI.LabelField(new Rect(row.x, row.y, labelWidth, row.height), label);
                    Rect valueRect = new Rect(row.x + labelWidth, row.y, row.width - labelWidth, row.height);
                    // 配置模板没有运行时实例，不创建组件、调用 getter 或伪造当前值。
                    string state = valueType.IsValueType || valueType == typeof(string)
                        ? "运行时状态" : "运行时绑定";
                    EditorGUI.LabelField(valueRect, new GUIContent(valueType.Name, state), EditorStyles.textField);
                }
            }
        }

        private void RefreshLibrary()
        {
            _configFiles = Directory.Exists(DefaultFolder)
                ? Directory.GetFiles(DefaultFolder, "*.json").Select(Path.GetFullPath).ToList()
                : new List<string>();
            if (!string.IsNullOrEmpty(_filePath) && File.Exists(_filePath) && !_configFiles.Contains(_filePath))
                _configFiles.Add(_filePath);
            _configFiles = _configFiles.Where(path => Path.GetFileNameWithoutExtension(path)
                .IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase).ToList();
            Repaint();
        }

        private void RefreshPanel()
        {
            _selectedComponent = _config.Components.Count == 0 ? -1 : Mathf.Clamp(_selectedComponent, 0, _config.Components.Count - 1);
            _validationMessage = Validate(_config);
            Repaint();
        }

        private void ShowAddMenu(Rect buttonRect)
        {
            var menu = new GenericMenu();
            foreach (ComponentOption option in Options)
            {
                var label = new GUIContent(option.Label);
                if (_config.Components.Any(c => c.Type == option.Type)) menu.AddDisabledItem(label, true);
                else menu.AddItem(label, false, () =>
                {
                    _config.Components.Add(new CompConfig
                    {
                        Type = option.Type,
                        ClientOnly = option.ClientOnly,
                        Movement = option.Type == nameof(MoveComp) ? new MoveConfig() : null,
                        Player = option.Type == nameof(PlayerComp) ? new PlayerConfig() : null,
                        Prefab = option.Type == nameof(PrefabComp) ? new PrefabConfig() : null,
                        BoxCollider = option.Type == nameof(BoxColliderComp) ? new BoxColliderConfig() : null,
                        CapsuleCollider = option.Type == nameof(CapsuleColliderComp) ? new CapsuleColliderConfig() : null,
                        CharacterController = option.Type == nameof(CharacterControllerComp) ? new CharacterControllerConfig() : null
                    });
                    _selectedComponent = _config.Components.Count - 1;
                    Changed();
                });
            }
            menu.DropDown(buttonRect);
        }

        private void ShowMoreMenu(Rect buttonRect)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("另存为…"), false, () => TrySave(true));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("复制 JSON"), false, () => EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(_config, true));
            if (!string.IsNullOrEmpty(_filePath))
                menu.AddItem(new GUIContent("显示文件位置"), false, () => EditorUtility.RevealInFinder(_filePath));
            else menu.AddDisabledItem(new GUIContent("显示文件位置"));
            menu.DropDown(buttonRect);
        }

        private void MoveComponent(int offset)
        {
            CompConfig component = _config.Components[_selectedComponent];
            _config.Components.RemoveAt(_selectedComponent);
            _selectedComponent += offset;
            _config.Components.Insert(_selectedComponent, component);
            Changed();
        }

        private void RemoveComponent()
        {
            _config.Components.RemoveAt(_selectedComponent);
            Changed();
        }

        private void Changed()
        {
            hasUnsavedChanges = true;
            RefreshPanel();
        }

        private void NewConfig()
        {
            if (!ConfirmSwitch()) return;
            _config = new ActorConfig();
            _filePath = "";
            _selectedComponent = -1;
            hasUnsavedChanges = false;
            RefreshPanel();
            RefreshLibrary();
        }

        private void OpenConfig()
        {
            if (!ConfirmSwitch()) return;
            string path = EditorUtility.OpenFilePanel("打开 Actor 配置", DefaultFolder, "json");
            if (string.IsNullOrEmpty(path)) return;
            LoadConfig(path);
        }

        private void LoadConfig(string path)
        {
            try
            {
                var config = JsonUtility.FromJson<ActorConfig>(File.ReadAllText(path));
                string error = ValidateStructure(config);
                if (!string.IsNullOrEmpty(error)) throw new InvalidDataException(error);
                _config = config;
                _filePath = Path.GetFullPath(path);
                _selectedComponent = 0;
                hasUnsavedChanges = false;
                RefreshPanel();
                RefreshLibrary();
            }
            catch (Exception error)
            {
                ShowError("打开失败：" + error.Message);
            }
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
                _filePath = path;
                hasUnsavedChanges = false;
                AssetDatabase.Refresh();
                RefreshPanel();
                RefreshLibrary();
                return true;
            }
            catch (Exception exception)
            {
                ShowError("保存失败：" + exception.Message);
                return false;
            }
        }

        public override void SaveChanges()
        {
            if (TrySave(false)) base.SaveChanges();
        }

        private bool ConfirmSwitch()
        {
            if (!hasUnsavedChanges) return true;
            int choice = EditorUtility.DisplayDialogComplex("保存修改？", saveChangesMessage, "保存", "取消", "放弃修改");
            return choice == 2 || (choice == 0 && TrySave(false));
        }

        private void ShowError(string message)
        {
            _validationMessage = message;
            Repaint();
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
                if (component.ClientOnly != option.ClientOnly) return $"{component.Type} 的 ClientOnly 应为 {option.ClientOnly}。";
            }
            return "";
        }

        private static string Validate(ActorConfig config)
        {
            string error = ValidateStructure(config);
            if (!string.IsNullOrEmpty(error)) return error;
            if (!ActorMgr.Ins.Creators.ContainsKey(config.ClassName)) return $"Actor 类型尚未注册：{config.ClassName}";
            try { config.ValidatePhysics(); }
            catch (Exception exception) when (exception is ArgumentException || exception is OverflowException) { return exception.Message; }
            foreach (CompConfig component in config.Components)
            {
                ComponentOption option = Options.First(o => o.Type == component.Type);
                if (component.Type == nameof(MoveComp) && component.Movement?.SpeedRaw < 0)
                    return "移动速度不能小于零。";
                if (component.Type == nameof(PlayerComp))
                {
                    try { (component.Player ?? new PlayerConfig()).Movement.Validate(); }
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
