using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using YooAsset;
using YooAsset.Editor;
using Zelda.Client;

namespace Zelda.Editor.Catalogs
{
    public sealed class BattleContentReleaseWindow : EditorWindow
    {
        private enum ReleaseAction { Build, Publish, BuildAndPublish }

        private static bool running;
        private static string message;
        private static HelpBoxMessageType messageType;

        private BuildTarget? displayedTarget;
        private string packageRoot;
        private string destination;
        private string versionListError;
        private TextField platformField, outputField, destinationField, buildVersionField;
        private DropdownField publishVersionField;
        private Button buildButton, publishButton, buildPublishButton;
        private HelpBox status;

        [MenuItem("Tools/Zelda/资源构建与发布")]
        public static void OpenWindow() => GetWindow<BattleContentReleaseWindow>().Show();

        private void OnEnable()
        {
            titleContent = new GUIContent("资源构建与发布");
            minSize = new Vector2(480, 235);
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            var body = new ScrollView();
            body.style.paddingTop = 8;
            body.style.paddingLeft = 10;
            body.style.paddingRight = 10;
            rootVisualElement.Add(body);

            platformField = AddField(body, "当前平台", "active-platform", true);
            outputField = AddField(body, "本地产物目录", "output-directory", true);
            destinationField = AddField(body, "发布目标", "publish-destination", true);
            buildVersionField = AddField(body, "新构建版本", "build-version", false);
            buildVersionField.RegisterValueChangedCallback(_ => UpdateControls());
            publishVersionField = new DropdownField("已有构建版本") { name = "publish-version" };
            publishVersionField.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            publishVersionField.formatSelectedValueCallback = value => string.IsNullOrEmpty(value) ? "无可发布的构建" : value;
            publishVersionField.RegisterValueChangedCallback(_ => UpdateControls());
            body.Add(publishVersionField);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.marginTop = 8;
            body.Add(actions);
            buildButton = AddButton(actions, "构建", "build-button", ReleaseAction.Build);
            publishButton = AddButton(actions, "发布", "publish-button", ReleaseAction.Publish);
            buildPublishButton = AddButton(actions, "构建并部署", "build-publish-button", ReleaseAction.BuildAndPublish);

            status = new HelpBox { name = "release-status" };
            status.style.marginTop = 6;
            body.Add(status);
            RefreshVersions();
            buildVersionField.SetValueWithoutNotify(NewVersion());
            UpdateControls();
        }

        private static TextField AddField(VisualElement parent, string label, string name, bool readOnly)
        {
            var field = new TextField(label) { name = name, isReadOnly = readOnly };
            field.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            parent.Add(field);
            return field;
        }

        private Button AddButton(VisualElement parent, string label, string name, ReleaseAction action)
        {
            var button = new Button(async () => await RunAsync(action)) { text = label, name = name };
            button.style.flexGrow = 1;
            button.style.flexBasis = 0;
            button.style.minHeight = 24;
            parent.Add(button);
            return button;
        }

        private void OnFocus()
        {
            if (status != null && !running) RefreshVersions();
        }

        private void OnInspectorUpdate()
        {
            if (status == null) return;
            if (!running && displayedTarget != EditorUserBuildSettings.activeBuildTarget) RefreshVersions();
            UpdateControls();
        }

        private void RefreshVersions(string preferredVersion = null)
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string selected = preferredVersion ?? (displayedTarget == target ? publishVersionField.value : null);
            displayedTarget = target;
            platformField.SetValueWithoutNotify(target.ToString());
            destination = BattleContentPublisher.GetDestination(target);
            destinationField.SetValueWithoutNotify(destination ?? "当前平台没有发布目标");
            packageRoot = BattleContentReleaseBuild.GetPackageRoot(target);
            outputField.SetValueWithoutNotify(packageRoot);

            versionListError = null;
            var choices = new List<string>();
            try
            {
                if (Directory.Exists(packageRoot)) choices = FindBuiltVersions(packageRoot, target);
            }
            catch (Exception error)
            {
                versionListError = "读取已有构建失败。" + error.Message;
                Debug.LogException(error);
            }
            publishVersionField.choices = choices;
            publishVersionField.SetValueWithoutNotify(choices.Contains(selected) ? selected : choices.FirstOrDefault() ?? string.Empty);
            UpdateControls();
        }

        private static List<string> FindBuiltVersions(string root, BuildTarget target)
        {
            const string package = BattleContentReleaseBuild.PackageName;
            string versionFile = YooAssetConfiguration.GetPackageVersionFileName(package);
            return new DirectoryInfo(root).EnumerateDirectories()
                .Where(directory => !string.Equals(directory.Name, "OutputCache", StringComparison.OrdinalIgnoreCase))
                .Select(directory => (Version: directory.Name, Pointer: new FileInfo(Path.Combine(directory.FullName, versionFile))))
                .Where(output => output.Pointer.Exists
                    && File.Exists(Path.Combine(output.Pointer.DirectoryName, YooAssetConfiguration.GetBuildReportFileName(package, output.Version)))
                    && File.Exists(Path.Combine(output.Pointer.DirectoryName, YooAssetConfiguration.GetPackageHashFileName(package, output.Version)))
                    && File.Exists(Path.Combine(output.Pointer.DirectoryName, YooAssetConfiguration.GetManifestBinaryFileName(package, output.Version)))
                    && File.ReadAllText(output.Pointer.FullName).Trim() == output.Version
                    && (target != BuildTarget.Android || HasAndroidMetadata(output.Pointer.DirectoryName, output.Version)))
                .OrderByDescending(output => output.Pointer.LastWriteTimeUtc)
                .ThenByDescending(output => output.Version, StringComparer.Ordinal)
                .Select(output => output.Version)
                .ToList();
        }

        private static bool HasAndroidMetadata(string directory, string version)
        {
            if (File.Exists(Path.Combine(directory, "AotBuildGuid.txt"))) return false;
            string reportName = YooAssetConfiguration.GetBuildReportFileName(BattleContentReleaseBuild.PackageName, version);
            var report = BuildReport.Deserialize(File.ReadAllText(Path.Combine(directory, reportName)));
            return report.AssetInfos.Exists(asset =>
                asset.AssetPath.StartsWith(ClientContent.AotMetadataAssetDirectory, StringComparison.Ordinal) &&
                asset.AssetPath.EndsWith(".dll.bytes", StringComparison.OrdinalIgnoreCase));
        }

        private string NewVersion()
        {
            DateTime timestamp = DateTime.Now;
            while (true)
            {
                string version = timestamp.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture);
                if (!Directory.Exists(Path.Combine(packageRoot, version))) return version;
                timestamp = timestamp.AddMilliseconds(1);
            }
        }

        private static bool CanBuild => !EditorApplication.isCompiling
            && !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer;

        private void UpdateControls()
        {
            if (status == null) return;
            string version = buildVersionField.value?.Trim();
            bool validVersion = BattleContentReleaseBuild.IsValidVersion(version);
            bool canBuild = !running && CanBuild && validVersion;
            bool hasBuild = publishVersionField.choices.Count > 0;
            buildVersionField.SetEnabled(!running);
            publishVersionField.SetEnabled(!running && hasBuild);
            buildButton.SetEnabled(canBuild);
            publishButton.SetEnabled(!running && destination != null && hasBuild);
            buildPublishButton.SetEnabled(canBuild && destination != null);

            string error = running ? null : versionListError;
            if (!running && !validVersion && !string.IsNullOrEmpty(version))
                error = "版本须以字母或数字开头，可用点、下划线和连字符，末尾不能是点。";
            string text = error ?? message;
            status.text = text ?? string.Empty;
            status.messageType = error == null ? messageType : HelpBoxMessageType.Error;
            status.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private async Task RunAsync(ReleaseAction action)
        {
            if (running) return;
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            if (displayedTarget != target) RefreshVersions();
            bool build = action != ReleaseAction.Publish;
            bool publish = action != ReleaseAction.Build;
            string version = build ? buildVersionField.value?.Trim() : publishVersionField.value;
            string publishDestination = destination;
            if (build && (!CanBuild || !BattleContentReleaseBuild.IsValidVersion(version))) return;
            if (publish && (string.IsNullOrEmpty(version) || publishDestination == null)) return;

            running = true;
            bool publishing = false;
            bool reloadLocked = false;
            string directory = null;
            try
            {
                if (build)
                {
                    SetStatus($"正在构建 {target} · {version}…", HelpBoxMessageType.Info);
                    directory = BattleContentReleaseBuild.Build(version);
                    if (this != null)
                    {
                        RefreshVersions(version);
                        buildVersionField.SetValueWithoutNotify(NewVersion());
                    }
                }
                else directory = Path.Combine(packageRoot, version);

                if (publish)
                {
                    publishing = true;
                    SetStatus($"正在发布 {target} · {version}…", HelpBoxMessageType.Info);
                    EditorApplication.LockReloadAssemblies();
                    reloadLocked = true;
                    publishDestination = await BattleContentPublisher.PublishAsync(target, directory);
                    SetStatus($"已发布 {target} · {version}\n{publishDestination}", HelpBoxMessageType.Info);
                }
                else SetStatus($"已构建 {target} · {version}\n{directory}", HelpBoxMessageType.Info);
            }
            catch (Exception error)
            {
                string failure = publishing || !build ? "发布失败" : "构建失败";
                string built = action == ReleaseAction.BuildAndPublish && directory != null ? $"\n本地构建仍可发布\n{directory}" : string.Empty;
                SetStatus($"{failure} · {target} · {version}\n{error.Message}{built}", HelpBoxMessageType.Error);
                Debug.LogException(error);
            }
            finally
            {
                running = false;
                if (reloadLocked) EditorApplication.UnlockReloadAssemblies();
                if (this != null) UpdateControls();
            }
        }

        private void SetStatus(string text, HelpBoxMessageType type)
        {
            message = text;
            messageType = type;
            if (this != null) UpdateControls();
        }
    }
}
