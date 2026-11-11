using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zelda.Editor.Preview;
using Zelda.Editor.Configs;
using Zelda.Editor.Items;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Editor.Skills
{
    /// <summary>在独立预览场景采样动画和绘制检测器。</summary>
    internal sealed class SkillHitPreview : IDisposable
    {
        private readonly ModelPreviewViewport viewport = new ModelPreviewViewport();
        private PreviewRenderUtility preview => viewport.Renderer;
        private bool disposed;
        private readonly Dictionary<string, Transform> anchors = new(StringComparer.Ordinal);
        private GameObject model, sourcePrefab;
        private ActorCueView cueView;
        private readonly SkillPreviewAudio audio = new();
        private bool audioStarted;
        private int audioTick;
        private string skillKey, equipmentKey = "";
        private float planarSpeed;
        private bool showEffects;
        private sealed class PreviewEffect
        {
            public string Key;
            public GameObject Prefab, Instance;
            public ParticleSystem[] Particles;
            public RibbonTrail Trail;
        }
        private readonly Dictionary<int, PreviewEffect> effects = new();
        private Transform[] bones = Array.Empty<Transform>();
        private Vector3[] positions, scales;
        private Quaternion[] rotations;
        private Animator animator;
        private SkillPreviewProfile profile;
        private string profileContent;
        private string bindingError;
        private string hurtboxError;
        private readonly List<(Transform Object, Transform Parent, Transform Drawn, Transform Stored, bool InitiallyDrawn, WeaponKind? Kind, string EquipmentKey)> weapons = new();
        private SkillConfigData skill;
        private HitDetectorData detector;
        private string detectorKey;
        private int tick;
        private bool validShape;
        private bool showHurtboxes;
        private string selectedHurtbox = "";
        private readonly List<(HurtboxBindingData Binding, PhysicsShapeData Shape)> hurtboxes = new();
        public void SetHurtboxes(bool visible, string selected = "") { showHurtboxes = visible; selectedHurtbox = selected ?? ""; }
        public string Status { get; private set; } = "";
        public bool IsHitActive => detector != null && skill?.Modules?.Any(m => m.Type == "Hit"
            && m.DetectorKey == detectorKey && tick >= m.StartTick && tick < m.EndTick) == true;
        public Vector3? AnchorWorldPosition => detector != null && anchors.TryGetValue(detector.AnchorPath ?? "", out Transform anchor)
            ? anchor.position : (Vector3?)null;
        public Matrix4x4? DetectorWorldMatrix => validShape && detector != null && anchors.TryGetValue(detector.AnchorPath ?? "", out Transform anchor)
            ? anchor.localToWorldMatrix * Matrix4x4.TRS(
                new Vector3(F(detector.PositionXRaw), F(detector.PositionYRaw), F(detector.PositionZRaw)),
                new Quaternion(F(detector.RotationXRaw), F(detector.RotationYRaw), F(detector.RotationZRaw), F(detector.RotationWRaw)).normalized, Vector3.one)
            : (Matrix4x4?)null;
        // 去掉预览中的角色位移/朝向，保留模型缩放，供共享模拟使用米制局部轨迹。
        public Matrix4x4? DetectorActorMatrix => DetectorWorldMatrix.HasValue
            ? Matrix4x4.TRS(model.transform.position, model.transform.rotation, Vector3.one).inverse * DetectorWorldMatrix.Value
            : (Matrix4x4?)null;
        public Matrix4x4? GetAnchorActorMatrix(string path) => model != null && anchors.TryGetValue(path ?? "", out var anchor)
            ? Matrix4x4.TRS(model.transform.position, model.transform.rotation, Vector3.one).inverse * anchor.localToWorldMatrix
            : (Matrix4x4?)null;
        public float? NormalizedPhase { get; private set; }
        public void Refresh(SkillPreviewProfile profile, string skillKey, SkillConfigData skill,
            string detectorKey, HitDetectorData detector, int tick, bool showEffects = false)
        {
            string content = profile != null ? JsonUtility.ToJson(profile) : "";
            bool changed = this.profile != profile || profileContent != content || sourcePrefab != (profile != null ? profile.Prefab : null)
                || (model == null && profile != null && profile.Prefab != null);
            if (changed || this.skillKey != skillKey || this.skill != skill) StopAudio();
            this.profile = profile; profileContent = content; sourcePrefab = profile != null ? profile.Prefab : null;
            this.skillKey = skillKey; this.skill = skill; this.detectorKey = detectorKey;
            this.showEffects = showEffects;
            this.detector = detector; this.tick = Mathf.Max(0, tick);
            if (disposed) return;
            if (changed) BuildModel();
            hurtboxes.Clear();
            hurtboxError = "";
            if (showHurtboxes && profile != null && profile.ActorConfig != null)
            {
                try
                {
                    var actor = JsonUtility.FromJson<ActorConfig>(profile.ActorConfig.text);
                    var shapes = PhysicsConfigFiles.LoadShapes();
                    foreach (var body in actor.Components.Where(c => c.Type == nameof(HurtboxComp)).SelectMany(c => c.Hurtbox.Bodies))
                        if (body.Enabled) hurtboxes.Add((body, shapes[body.ShapeKey]));
                }
                catch (Exception error) { hurtboxError = "受击体配置无效：" + error.Message; }
            }
            Sample();
            SampleEffects();
            if (changed) FrameModel();
        }

        public string[] GetAnchorPaths() => anchors.Keys.OrderBy(path => path, StringComparer.Ordinal).ToArray();

        public void BeginAudio()
        {
            if (audioStarted) { audio.Resume(); return; }
            StopAudio();
            if (disposed || skill == null || cueView == null || !string.IsNullOrEmpty(Status)) return;
            audioStarted = true;
            audioTick = -1;
            AdvanceAudio(tick);
        }

        public void PauseAudio() => audio.Pause();
        public void StopAudio() { audio.Dispose(); audioStarted = false; }
        public void FinishAudio() => StopAudio();
        public void UpdateAudio() => audio.Update();

        public void AdvanceAudio(int targetTick)
        {
            if (!audioStarted || targetTick <= audioTick) return;
            audio.EndWindows(targetTick);
            int displayTick = tick;
            try
            {
                foreach (var module in skill.Modules.Where(m => m.Type == "Audio" && m.StartTick > audioTick && m.StartTick <= targetTick)
                    .OrderBy(m => m.StartTick))
                {
                    if (targetTick >= module.EndTick) continue;
                    tick = module.StartTick;
                    Sample();
                    var binding = ResolveCue(module.CueKey);
                    audio.Play(binding, cueView.ResolveSocket(binding?.Socket), cueView.ResolveSocket,
                        module.Loop, module.EndTick, (targetTick - module.StartTick) / 64f);
                }
                audioTick = targetTick;
            }
            finally { tick = displayTick; Sample(); }
        }

        private CueBinding ResolveCue(string key) => cueView?.ResolveBinding(key, equipmentKey, planarSpeed * planarSpeed);

        public Dictionary<string, CueBinding> GetCueBindings(int atTick)
        {
            if (cueView?.Library == null) return null;
            int displayTick = tick;
            try
            {
                tick = Mathf.Max(0, atTick);
                Sample();
                if (!string.IsNullOrEmpty(Status)) return null;
                var keys = new HashSet<string>(cueView.Library.Entries.Where(entry => entry != null)
                    .Select(entry => entry.Key), StringComparer.Ordinal);
                using var serialized = new SerializedObject(cueView);
                var variants = serialized.FindProperty("variants");
                for (int i = 0; i < variants.arraySize; i++)
                    keys.Add(variants.GetArrayElementAtIndex(i).FindPropertyRelative("CueKey").stringValue);
                return keys.Where(key => !string.IsNullOrWhiteSpace(key))
                    .ToDictionary(key => key, ResolveCue, StringComparer.Ordinal);
            }
            finally { tick = displayTick; Sample(); }
        }

        public void FrameModel()
        {
            Bounds bounds = new Bounds(Vector3.up, Vector3.one * 2f);
            if (model != null)
            {
                var renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    bounds = renderers[0].bounds;
                    foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                }
            }
            viewport.Frame(bounds);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            StopAudio();
            ClearEffects();
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            model = null;
            viewport.Dispose();
        }

        private void BuildModel()
        {
            StopAudio();
            ClearEffects();
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            model = null; animator = null; bindingError = ""; weapons.Clear();
            anchors.Clear(); bones = Array.Empty<Transform>();
            if (sourcePrefab == null) return;
            model = preview.InstantiatePrefabInScene(sourcePrefab);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.hideFlags = HideFlags.DontSave;
            foreach (MonoBehaviour behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            cueView = model.GetComponentInChildren<ActorCueView>(true);
            foreach (Animator item in model.GetComponentsInChildren<Animator>(true)) item.enabled = false;
            foreach (Cloth cloth in model.GetComponentsInChildren<Cloth>(true)) cloth.enabled = false;
            animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bones = model.GetComponentsInChildren<Transform>(true);
            positions = bones.Select(t => t.localPosition).ToArray();
            rotations = bones.Select(t => t.localRotation).ToArray();
            scales = bones.Select(t => t.localScale).ToArray();
            foreach (Transform bone in bones)
            {
                string path = AnimationUtility.CalculateTransformPath(bone, model.transform);
                anchors.Add(path, bone);
            }
            var definitions = ItemConfigFiles.LoadItems().OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .SelectMany(entry => entry.Value.ToConfig(entry.Key).Modules.OfType<WeaponItemModuleConfig>()
                    .Select(weapon => (Key: entry.Key, Weapon: weapon))).ToArray();
            foreach (var binding in profile.Weapons ?? Array.Empty<PreviewWeaponBinding>())
            {
                if (binding == null || !anchors.TryGetValue(binding.DrawnParentPath ?? "", out var drawn)
                    || !anchors.TryGetValue(binding.StoredParentPath ?? "", out var stored))
                {
                    bindingError = "预览配置的武器对象或挂点不存在。"; continue;
                }
                if (binding.Prefab != null)
                {
                    var instance = UnityEngine.Object.Instantiate(binding.Prefab, model.transform);
                    var attachment = instance.GetComponent<EquippedWeaponView>();
                    if (attachment == null)
                    {
                        UnityEngine.Object.DestroyImmediate(instance);
                        bindingError = "预览武器缺少装备表现配置。"; continue;
                    }
                    attachment.Bind(drawn, stored);
                    string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(binding.Prefab));
                    string key = definitions.FirstOrDefault(definition => definition.Weapon.PrefabKey == guid).Key ?? "";
                    weapons.Add((instance.transform, attachment.StoredSocket, drawn, attachment.StoredSocket, binding.InitiallyDrawn, binding.Kind, key));
                }
                else if (anchors.TryGetValue(binding.ObjectPath ?? "", out var item))
                    weapons.Add((item, item.parent, drawn, stored, binding.InitiallyDrawn, null, ""));
                else bindingError = "预览配置的武器对象不存在。";
            }
        }

        private void ClearEffects()
        {
            foreach (var effect in effects.Values)
            {
                if (effect.Trail != null) effect.Trail.Dispose();
                else if (effect.Instance != null) UnityEngine.Object.DestroyImmediate(effect.Instance);
            }
            effects.Clear();
        }

        private void SampleEffects()
        {
            foreach (var effect in effects.Values) effect.Instance.SetActive(false);
            if (!showEffects || cueView == null || cueView.Library == null || skill == null || !string.IsNullOrEmpty(Status)) return;
            for (int index = 0; index < skill.Modules.Count; index++)
            {
                var module = skill.Modules[index];
                if (module.Type != "Vfx" || tick < module.StartTick || tick >= module.EndTick) continue;
                var binding = ResolveCue(module.CueKey);
                if (binding?.Prefab == null) continue;
                bool ribbon = !string.IsNullOrEmpty(binding.TrailStartSocket) && !string.IsNullOrEmpty(binding.TrailEndSocket);
                if (!effects.TryGetValue(index, out var effect) || effect.Key != module.CueKey
                    || effect.Prefab != binding.Prefab || ribbon != (effect.Trail != null))
                {
                    if (effect?.Trail != null) effect.Trail.Dispose();
                    else if (effect?.Instance != null) UnityEngine.Object.DestroyImmediate(effect.Instance);
                    effect = new PreviewEffect { Key = module.CueKey, Prefab = binding.Prefab };
                    if (ribbon)
                    {
                        var source = binding.Prefab.GetComponentInChildren<ParticleSystem>(true);
                        var materials = new List<Material>();
                        foreach (var renderer in binding.Prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
                            if (renderer.enabled) materials.AddRange(renderer.sharedMaterials);
                        effect.Trail = new RibbonTrail(model.transform, materials.ToArray(),
                            source.main.startColor.Evaluate(.5f), binding.TrailLifetime);
                        effect.Instance = effect.Trail.Instance;
                    }
                    else
                    {
                        effect.Instance = preview.InstantiatePrefabInScene(binding.Prefab);
                        effect.Instance.hideFlags = HideFlags.DontSave;
                        foreach (MonoBehaviour behaviour in effect.Instance.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                        foreach (AudioSource audio in effect.Instance.GetComponentsInChildren<AudioSource>(true))
                        { audio.Stop(); audio.playOnAwake = false; audio.mute = true; }
                        effect.Particles = effect.Instance.GetComponentsInChildren<ParticleSystem>(true);
                    }
                    effects[index] = effect;
                }
                effect.Instance.SetActive(true);
                if (ribbon)
                {
                    SampleTrail(effect, binding, module);
                    continue;
                }
                Transform anchor = cueView.ResolveSocket(binding.Socket);
                CuePlayer.Place(effect.Instance.transform, binding, anchor, cueView.ResolveSocket);
                effect.Instance.transform.localScale = Vector3.Scale(binding.Prefab.transform.localScale, binding.LocalScale);
                foreach (var emitter in effect.Instance.GetComponentsInChildren<ParticleEmitterSpace>(true)) emitter.Refresh();
                foreach (ParticleSystem particle in effect.Particles)
                {
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = particle.main;
                    main.loop = module.Loop;
                    if (binding.LocalParticles) main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    particle.useAutoRandomSeed = false;
                    particle.randomSeed = 1;
                    particle.Simulate((tick - module.StartTick + 1f) / 64f, false, true, false);
                }
            }
        }

        private void SampleTrail(PreviewEffect effect, CueBinding binding, SkillModuleData module)
        {
            // 每次从窗口内重建最近的历史，拖动、倒放和切换技能都不复用旧姿态。
            effect.Trail.Reset();
            int displayTick = tick;
            int emissionEnd = module.StartTick + binding.TrailEmissionTicks(module.EndTick - module.StartTick);
            int first = Math.Max(module.StartTick, tick - Mathf.CeilToInt(binding.TrailLifetime * 64f) - 1);
            int last = Math.Min(tick, emissionEnd - 1);
            try
            {
                var animationModule = skill.Modules.FirstOrDefault(m => m.Type == "Animation");
                var original = binding.SwordBlur?.Find(animationModule?.AnimationKey);
                if (original != null)
                {
                    tick = Math.Min(displayTick, emissionEnd - 1);
                    Sample();
                    float frame = NormalizedPhase.GetValueOrDefault() * original.FrameCount;
                    // 尾衰冻结发射几何，相对挂点空间仍跟随当前角色，与运行时窗口求值一致。
                    tick = displayTick;
                    Sample();
                    effect.Trail.SetAnimation(original, frame,
                        cueView.ResolveSocket(binding.TrailBaseSocket).localToWorldMatrix, tick / 64f);
                    if (displayTick >= emissionEnd) effect.Trail.Finish(emissionEnd / 64f);
                    effect.Trail.Evaluate(displayTick / 64f);
                    return;
                }
                for (int sample = first; sample <= last; sample++)
                {
                    tick = sample;
                    Sample();
                    effect.Trail.Sample(sample / 64f, cueView.ResolveSocket(binding.TrailStartSocket).position,
                        cueView.ResolveSocket(binding.TrailEndSocket).position);
                }
                if (displayTick >= emissionEnd) effect.Trail.Finish(emissionEnd / 64f);
                effect.Trail.Evaluate(displayTick / 64f);
            }
            finally { tick = displayTick; Sample(); }
        }

        private void Sample()
        {
            Status = ""; NormalizedPhase = null;
            equipmentKey = ""; planarSpeed = 0f;
            validShape = false;
            if (model == null) { Status = "请选择包含模型的预览配置。"; return; }
            if (!string.IsNullOrEmpty(bindingError)) { Status = bindingError; return; }
            if (!string.IsNullOrEmpty(hurtboxError)) { Status = hurtboxError; return; }
            if (skill != null)
            {
                try { skill.ToConfig("preview"); }
                catch (ArgumentException error) { Status = error.Message; return; }
            }
            if (detector != null)
            {
                try { detector.ToConfig(string.IsNullOrEmpty(detectorKey) ? "preview" : detectorKey); validShape = true; }
                catch (ArgumentException error) { Status = error.Message; return; }
            }
            foreach (var weapon in weapons) weapon.Object.SetParent(weapon.Parent, false);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localPosition = positions[i]; bones[i].localRotation = rotations[i]; bones[i].localScale = scales[i];
            }
            int poseTick = Math.Min(tick, skill?.DurationTicks ?? tick);
            var active = skill?.Modules?.Where(m => m.Type == "Animation" && poseTick >= m.StartTick && poseTick < m.EndTick).ToArray()
                ?? Array.Empty<SkillModuleData>();
            if (profile.ReferenceClip != null && animator != null)
                profile.ReferenceClip.SampleAnimation(animator.gameObject, Mathf.Clamp01(profile.ReferencePhase) * profile.ReferenceClip.length);
            // 时间轴终点显示片段末姿势，Hit 窗口仍遵守半开区间。
            if (active.Length == 0 && skill != null && poseTick == skill.DurationTicks)
                active = skill.Modules.Where(m => m.Type == "Animation" && m.EndTick == poseTick).ToArray();
            WeaponKind previewKind = default;
            if (active.Length > 1) Status = "多个动画同时生效；当前预览不能还原混合。";
            else if (active.Length == 1)
            {
                var module = active[0];
                CharacterAnimSet selectedSet = profile.AnimationSet;
                CharacterAnimSet.SkillAnimationBinding? binding = selectedSet?.SkillAnimations?.FirstOrDefault(b => b.Key == module.AnimationKey);
                if (animator == null || !binding.HasValue || binding.Value.Clip == null) Status = "动画绑定或片段不存在。";
                else
                {
                    var b = binding.Value; AnimationClip clip = b.Clip;
                    previewKind = b.WeaponKind;
                    foreach (var slot in selectedSet.Clips ?? Array.Empty<CharacterAnimSet.ClipBinding>())
                        if (slot.Original == clip && slot.Replacement != null) { clip = slot.Replacement; break; }
                    int sampleTick = skill.WaitForGrounded || module.AnimationLoopTicks > 0
                        ? Math.Min(poseTick, skill.DurationTicks - 1) : poseTick;
                    int localTick = sampleTick - module.StartTick;
                    float phase = module.AnimationLoopTicks > 0
                        ? (float)((module.AnimationLoopOffsetTicks + localTick) % module.AnimationLoopTicks) / module.AnimationLoopTicks
                        : (float)localTick / (module.EndTick - module.StartTick);
                    float end = b.ClipEndNormalized <= 0 ? 1f : b.ClipEndNormalized;
                    NormalizedPhase = Mathf.Clamp01(phase) * end;
                    if (b.Layer == 0) clip.SampleAnimation(animator.gameObject, NormalizedPhase.Value * clip.length);
                    else SampleUpperBody(selectedSet, b.Layer, b.WeaponKind, b.LayerWeights, clip, NormalizedPhase.Value * clip.length);
                }
            }
            // 按模块配置顺序与运行时一致，后一个活动 Move 覆盖前一个当 Tick 指令。
            if (skill?.Modules != null)
            {
                var moves = skill.Modules.Where(m => m.Type == "Move")
                    .Select(m => new MoveModuleConfig(m.StartTick, m.EndTick, Fix64.FromRaw(m.SpeedRaw),
                        Fix64.FromRaw(m.EndSpeedRaw), m.AllowTurn, m.InputDriven,
                        Fix64.FromRaw(m.InputDeadZoneRaw), Fix64.FromRaw(m.InputFullScaleRaw),
                        Fix64.FromRaw(m.JumpHeightRaw), m.PreserveVelocity,
                        Fix64.FromRaw(m.EntrySpeedThresholdRaw), m.InputMagnitudeSquared,
                        Fix64.FromRaw(m.InputAccelerationRaw), Fix64.FromRaw(m.InputDecelerationRaw),
                        m.SpeedSamplesRaw, Fix64.FromRaw(m.EntrySpeedScaleRaw), m.FaceInputOnStart)).ToArray();
                Fix64 distance = Fix64.Zero;
                Fix64 height = Fix64.Zero, vertical = Fix64.Zero;
                Fix64 previousSpeed = Fix64.Zero;
                var inputSpeeds = new Fix64[moves.Length];
                var entryScales = Enumerable.Repeat(Fix64.One, moves.Length).ToArray();
                var movement = moves.Any(m => m.JumpHeight > Fix64.Zero) && profile.ActorConfig != null
                    ? JsonUtility.FromJson<ActorConfig>(profile.ActorConfig.text).Components
                        .FirstOrDefault(c => c.Type == nameof(PlayerComp))?.Player?.Movement : null;
                Fix64 gravity = movement == null ? Fix64.Zero : Fix64.FromRaw(movement.GravityRaw);
                Fix64 fallSpeed = movement == null ? Fix64.Zero : Fix64.FromRaw(movement.TerminalFallSpeedRaw);
                Fix64 step = Fix64.FromRatio(1, 64);
                int last = Math.Min(tick, skill.DurationTicks - 1);
                for (int t = 0; t <= last; t++)
                {
                    Fix64 speed = Fix64.Zero;
                    for (int i = 0; i < moves.Length; i++)
                    {
                        var move = moves[i];
                        if (t >= move.StartTick && t < move.EndTick)
                        {
                            if (t == move.StartTick)
                            {
                                inputSpeeds[i] = previousSpeed;
                                entryScales[i] = move.EntrySpeedScale > Fix64.Zero ? previousSpeed / move.EntrySpeedScale : Fix64.One;
                            }
                            speed = move.InputDriven || move.PreserveVelocity ? Fix64.Zero
                                : move.GetSpeed(t - move.StartTick) * entryScales[i];
                            if (move.InputDriven && move.InputMagnitudeSquared)
                            {
                                // 新输入响应按全幅前向示例采样；未提供跨技能历史时入口速度为0。
                                Fix64 target = move.GetSpeed(t - move.StartTick) * entryScales[i];
                                Fix64 rate = target > inputSpeeds[i] ? move.InputAcceleration : move.InputDeceleration;
                                Fix64 change = rate * step;
                                Fix64 difference = target >= inputSpeeds[i] ? target - inputSpeeds[i] : inputSpeeds[i] - target;
                                if (rate == Fix64.Zero || difference <= change) inputSpeeds[i] = target;
                                else inputSpeeds[i] += target > inputSpeeds[i] ? change : -change;
                                speed = inputSpeeds[i];
                            }
                            if (t == move.StartTick && move.JumpHeight > Fix64.Zero)
                                vertical = Fix64.Sqrt(Fix64.FromInt(2) * gravity * move.JumpHeight);
                        }
                    }
                    distance += speed * step;
                    previousSpeed = speed;
                    if (movement != null && (vertical != Fix64.Zero || height > Fix64.Zero))
                    {
                        vertical -= gravity * step;
                        if (vertical < -fallSpeed) vertical = -fallSpeed;
                        height += vertical * step;
                        if (height < Fix64.Zero) { height = Fix64.Zero; vertical = Fix64.Zero; }
                    }
                }
                Vector3 forward = Vector3.ProjectOnPlane(model.transform.forward, Vector3.up).normalized;
                model.transform.position += forward * distance.ToFloat() + Vector3.up * height.ToFloat();
                planarSpeed = previousSpeed.ToFloat();
            }
            var weaponModule = skill?.Modules?.Where(m => m.Type == "Weapon" && m.StartTick <= tick)
                .OrderBy(m => m.StartTick).LastOrDefault();
            foreach (var weapon in weapons)
            {
                if (weapon.Kind.HasValue)
                {
                    bool visible = skill != null && weapon.Kind.Value == previewKind;
                    if (visible) equipmentKey = weapon.EquipmentKey;
                    weapon.Object.gameObject.SetActive(visible);
                    weapon.Stored.gameObject.SetActive(visible);
                }
                bool drawn = weaponModule != null ? weaponModule.WeaponDrawn : weapon.InitiallyDrawn;
                weapon.Object.SetParent(drawn ? weapon.Drawn : weapon.Stored, false);
                weapon.Object.localPosition = Vector3.zero; weapon.Object.localRotation = Quaternion.identity; weapon.Object.localScale = Vector3.one;
            }
            if (detector != null && !anchors.ContainsKey(detector.AnchorPath ?? ""))
                Status = "挂点不存在：" + detector.AnchorPath;
            foreach (var item in hurtboxes)
                if (!anchors.ContainsKey(item.Binding.AnchorPath ?? "")) Status = "受击挂点不存在：" + item.Binding.AnchorPath;
        }

        private void SampleUpperBody(CharacterAnimSet set, int skillLayer, WeaponKind kind,
            CharacterAnimSet.SkillLayerWeight[] overrides, AnimationClip clip, float time)
        {
            if (profile.ReferenceClip == null) { Status = "上身动画需要配置参考动画作为固定底层。"; return; }
            var controller = set.BaseController as AnimatorController;
            if (controller == null || skillLayer >= controller.layers.Length)
            { Status = "上身动画的控制器或层不存在。"; return; }
            var layers = controller.layers;
            var matching = new List<int>();
            for (int i = 1; i < layers.Length; i++)
            {
                if (i != skillLayer && layers[i].syncedLayerIndex != skillLayer) continue;
                var configured = (set.WeaponLayerWeights ?? Array.Empty<CharacterAnimSet.WeaponLayerWeight>())
                    .FirstOrDefault(w => w.Layer == layers[i].name);
                if (configured.Kinds is { Length: > 0 } kinds && Array.IndexOf(kinds, kind) < 0) continue;
                matching.Add(i);
            }
            if (matching.Any(i => layers[i].avatarMask == null))
            { Status = "上身动画层缺少 Avatar Mask，无法烘焙。"; return; }
            var graph = PlayableGraph.Create("SkillPreviewUpperBody");
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var mixer = AnimationLayerMixerPlayable.Create(graph, matching.Count + 1);
                var reference = AnimationClipPlayable.Create(graph, profile.ReferenceClip);
                reference.SetTime(Mathf.Clamp01(profile.ReferencePhase) * profile.ReferenceClip.length);
                reference.SetSpeed(0);
                graph.Connect(reference, 0, mixer, 0);
                mixer.SetInputWeight(0, 1);
                for (int i = 0; i < matching.Count; i++)
                {
                    int index = matching[i];
                    var upper = AnimationClipPlayable.Create(graph, clip);
                    upper.SetTime(time); upper.SetSpeed(0);
                    graph.Connect(upper, 0, mixer, i + 1);
                    var configured = (set.WeaponLayerWeights ?? Array.Empty<CharacterAnimSet.WeaponLayerWeight>())
                        .Where(w => w.Layer == layers[index].name).ToArray();
                    float weight = configured.Length > 0 ? configured[0].SkillWeight : layers[index].defaultWeight;
                    foreach (var value in overrides ?? Array.Empty<CharacterAnimSet.SkillLayerWeight>())
                        if (value.Layer == layers[index].name) { weight = value.Weight; break; }
                    mixer.SetInputWeight(i + 1, weight);
                    mixer.SetLayerMaskFromAvatarMask((uint)(i + 1), layers[index].avatarMask);
                    mixer.SetLayerAdditive((uint)(i + 1), layers[index].blendingMode == AnimatorLayerBlendingMode.Additive);
                }
                var output = AnimationPlayableOutput.Create(graph, "SkillPreview", animator);
                output.SetSourcePlayable(mixer);
                animator.enabled = true;
                graph.Play(); graph.Evaluate(0f);
            }
            finally { graph.Destroy(); animator.enabled = false; }
        }

        public void Draw(Rect rect) => viewport.Draw(rect, () => { DrawDetector(); DrawHurtboxes(); });

        private void DrawHurtboxes()
        {
            if (!showHurtboxes || model == null || !string.IsNullOrEmpty(Status)) return;
            foreach (var item in hurtboxes)
            {
                if (!string.IsNullOrEmpty(selectedHurtbox) && item.Binding.Name != selectedHurtbox) continue;
                Matrix4x4? sampled = string.IsNullOrEmpty(item.Binding.AnchorPath) ? Matrix4x4.identity : GetAnchorActorMatrix(item.Binding.AnchorPath);
                if (!sampled.HasValue) continue;
                Matrix4x4 local = PhysicsShapeDrawing.Matrix(sampled.Value, item.Binding.FollowPosition, item.Binding.FollowRotation, item.Shape);
                Matrix4x4 world = Matrix4x4.TRS(model.transform.position, model.transform.rotation, Vector3.one) * local;
                using (new Handles.DrawingScope(Handles.selectedColor, world))
                    PhysicsShapeDrawing.Draw(item.Shape);
            }
        }

        private void DrawDetector()
        {
            if (!validShape || detector == null || model == null || !DetectorWorldMatrix.HasValue) return;
            using (new Handles.DrawingScope(IsHitActive ? Handles.selectedColor : Handles.secondaryColor, DetectorWorldMatrix.Value))
            {
                if (detector.Shape == HitDetectorShape.Box)
                    Handles.DrawWireCube(Vector3.zero, new Vector3(F(detector.SizeXRaw), F(detector.SizeYRaw), F(detector.SizeZRaw)));
                else if (detector.Shape == HitDetectorShape.Sphere) DrawSphere(F(detector.RadiusRaw));
                else if (detector.Shape == HitDetectorShape.Capsule) DrawCapsule(F(detector.RadiusRaw), F(detector.HeightRaw), detector.Axis);
            }
        }

        private static float F(long raw) => Fix64.FromRaw(raw).ToFloat();
        private static void DrawSphere(float radius)
        {
            Handles.DrawWireDisc(Vector3.zero, Vector3.right, radius);
            Handles.DrawWireDisc(Vector3.zero, Vector3.up, radius);
            Handles.DrawWireDisc(Vector3.zero, Vector3.forward, radius);
        }
        private static void DrawCapsule(float radius, float height, int axis)
        {
            Vector3 direction = axis == 0 ? Vector3.right : axis == 2 ? Vector3.forward : Vector3.up;
            Vector3 side = axis == 0 ? Vector3.up : Vector3.right;
            Vector3 cross = Vector3.Cross(direction, side);
            float half = Mathf.Max(0, height * .5f - radius);
            Vector3 top = direction * half, bottom = -top;
            Handles.DrawWireDisc(top, direction, radius); Handles.DrawWireDisc(bottom, direction, radius);
            foreach (Vector3 v in new[] { side, cross })
            {
                Handles.DrawLine(top + v * radius, bottom + v * radius);
                Handles.DrawLine(top - v * radius, bottom - v * radius);
                Vector3 normal = Vector3.Cross(v, direction);
                Handles.DrawWireArc(top, normal, v, 180, radius);
                Handles.DrawWireArc(bottom, normal, -v, 180, radius);
            }
        }
    }
}
