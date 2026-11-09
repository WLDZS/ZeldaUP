using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>显式导入三类近战原刀光、枪刺和按装备分开的音效绑定。</summary>
public static class LinkMeleeCueSetup
{
    const string Target = "Assets/GameAsset/Effects/Link";
    static string Source => Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/MeleeEffects"));

    [MenuItem("Tools/Zelda/音频/接入近战Link人声")]
    public static object BuildVoices()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑模式接入近战人声。");
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/MeleeVoice"));
        var plan = JObject.Parse(File.ReadAllText(source + "/CueImportPlan.json"));
        var library = AssetDatabase.LoadAssetAtPath<CueLibrary>(Target + "/LinkCueLibrary.asset");
        var bindings = library.Entries.ToList();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in plan["audioBindings"])
        {
            string key = (string)row["key"];
            if (!keys.Add(key)) throw new InvalidDataException("重复近战人声Key：" + key);
            var clips = row["paths"].Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>((string)p)).ToArray();
            if (clips.Length == 0 || clips.Any(c => c == null || c.length <= 0f))
                throw new InvalidDataException("缺少完整Link人声：" + key);
            var binding = new CueBinding
            {
                Key = key, AudioClips = clips, AudioChannel = "Voice", Socket = "Voice",
                RotationSource = CueRotationSource.World,
                Volume = (float)row["volume"], Pitch = (float)row["pitch"], MinDistance = 1f, MaxDistance = 20f
            };
            int index = bindings.FindIndex(b => b.Key == key);
            if (index < 0) bindings.Add(binding); else bindings[index] = binding;
        }
        Undo.RecordObject(library, "接入三类近战Link人声");
        library.Entries = bindings.ToArray();
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
        foreach (string file in new[] { "CueImportPlan.json", "ModulePatchPlan.json", "VoiceContract.json" })
            LinkEffectAssetBuilder.Copy(source, file, Target + "/Metadata/MeleeVoice/" + file);
        return new { audioBindings = keys.Count, keys = keys.ToArray() };
    }

    [MenuItem("Tools/Zelda/特效/接入近战类型音效与刀光")]
    public static object Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑模式构建近战资源。");
        var catalog = JObject.Parse(File.ReadAllText(Source + "/Catalog.json"));
        var plan = JObject.Parse(File.ReadAllText(Source + "/CueImportPlan.json"));
        var textures = new Dictionary<ulong, Texture2D>();
        var textureIds = new HashSet<ulong>(plan["textureGuids"].Select(t => (ulong)t));
        foreach (var entry in catalog["textures"].Where(t => textureIds.Contains((ulong)t["guid"])))
        {
            string path = Target + "/Textures/Melee/" + (string)entry["name"] + ".png";
            LinkEffectAssetBuilder.Copy(Source, (string)entry["png"], path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            textures.Add((ulong)entry["guid"], AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        var blur = ImportBlur();
        var prefabs = new Dictionary<string, GameObject>();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (var row in plan["bladePrefabs"])
                prefabs.Add((string)row["name"], row["templatePrefab"] != null ? BuildBladeVariant(row, scene) : BuildBlade(row, textures, scene));
            prefabs.Add("SpearThrust", BuildThrust(textures, scene));
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }

        var library = AssetDatabase.LoadAssetAtPath<CueLibrary>(Target + "/LinkCueLibrary.asset");
        var bindings = library.Entries.ToList();
        bindings.RemoveAll(b => b.Key == "weapon.spear.slash");
        foreach (var row in plan["vfxBindings"])
        {
            var binding = Copy(library.Find((string)row["template"]), (string)row["key"]);
            string name = (string)row["prefab"];
            binding.Prefab = prefabs.TryGetValue(name, out var prefab) ? prefab
                : AssetDatabase.LoadAssetAtPath<GameObject>(Target + "/Prefabs/Attack/" + name + ".prefab");
            if (binding.Prefab == null) throw new InvalidDataException("缺少刀光资源：" + name);
            binding.AudioClips = Array.Empty<AudioClip>();
            binding.ReplacePrevious = (bool?)row["replacePrevious"] ?? false;
            if ((bool?)row["nativeBlur"] == true)
            {
                binding.SwordBlur = blur;
                binding.TrailBaseSocket = "SwordBlurBase";
            }
            else if (name == "SpearThrust")
            {
                binding.Socket = "Weapon_R";
                binding.BasisSocket = "";
                binding.LocalPosition = Vector3.zero;
                binding.LocalEuler = Vector3.zero;
                binding.LocalScale = Vector3.one;
                binding.Follow = false;
                binding.TrailStartSocket = binding.TrailEndSocket = "";
                binding.SwordBlur = null;
            }
            Set(binding);
        }
        foreach (string key in new[] { "weapon.sword.slash", "weapon.sword.slash.master", "weapon.sword.slash.generic", "weapon.sword.slash.broken" })
        {
            var binding = bindings.Single(b => b.Key == key);
            binding.SwordBlur = blur;
            binding.TrailBaseSocket = "SwordBlurBase";
        }
        foreach (var row in plan["audioBindings"])
        {
            var clips = row["paths"].Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>((string)p)).ToArray();
            if (clips.Length == 0 || clips.Any(c => c == null)) throw new InvalidDataException("缺少原版音效：" + row["key"]);
            Set(new CueBinding { Key = (string)row["key"], AudioClips = clips, AudioChannel = (string)row["channel"] ?? "",
                Socket = "Weapon_R", MinDistance = 1f, MaxDistance = 30f, Volume = 1f, Pitch = (float?)row["pitch"] ?? 1f });
        }
        Undo.RecordObject(library, "接入近战类型表现");
        library.Entries = bindings.ToArray();
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
        ApplyVariants(plan["variants"]);
        foreach (var file in new[] { "Catalog.json", "CueImportPlan.json", "ModulePatchPlan.json" })
            LinkEffectAssetBuilder.Copy(Source, file, Target + "/Metadata/Melee/" + file);
        return new { prefabs = prefabs.Keys.ToArray(), blurAnimations = blur.Animations.Length,
            audioBindings = plan["audioBindings"].Count(), variants = plan["variants"].Count() };

        void Set(CueBinding binding)
        {
            int index = bindings.FindIndex(b => b.Key == binding.Key);
            if (index < 0) bindings.Add(binding); else bindings[index] = binding;
        }
    }

    static GameObject BuildBlade(JToken row, Dictionary<ulong, Texture2D> textures, Scene preview)
    {
        string effect = (string)row["effect"], name = (string)row["name"];
        string directory = Source + "/Metadata/Emitters/" + effect;
        var summary = JObject.Parse(File.ReadAllText(directory + "/EsetSummary.json"));
        string path = Target + "/Prefabs/Attack/" + name + ".prefab";
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
        if (!exists) SceneManager.MoveGameObjectToScene(root, preview);
        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            int order = 0;
            foreach (var emitter in summary["emitters"])
            {
                string stem = Path.GetFileNameWithoutExtension((string)emitter["path"]);
                var data = JObject.Parse(File.ReadAllText(directory + "/" + stem + ".json"));
                string cadp = Directory.GetFiles(directory, stem + ".*.CADP.bin").Single();
                byte[] raw = File.ReadAllBytes(cadp);
                var parameters = new Vector4(BitConverter.ToSingle(raw, 0x34), BitConverter.ToSingle(raw, 0x38), BitConverter.ToSingle(raw, 0x3c), 0f);
                if (row["length"] != null) parameters.x *= (float)row["length"];
                var material = LinkBladeEffectSetup.BuildMaterial(Shader.Find("Zelda/Effects/OriginalBlade"), effect,
                    name + "_" + stem, data, textures, LinkBladeEffectSetup.AdditiveNeutral(), order, parameters);
                var particles = order == 0 ? root.GetComponent<ParticleSystem>() : null;
                if (order == 0 && particles == null) particles = root.AddComponent<ParticleSystem>();
                if (order > 0) { var child = new GameObject(stem); child.transform.SetParent(root.transform, false); particles = child.AddComponent<ParticleSystem>(); }
                LinkBladeEffectSetup.Configure(particles, material, AssetDatabase.LoadAssetAtPath<Mesh>(Target + "/Meshes/SlashArc.asset"), order++);
            }
            LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else UnityEngine.Object.DestroyImmediate(root); }
    }

    static GameObject BuildBladeVariant(JToken row, Scene preview)
    {
        string name = (string)row["name"], template = (string)row["templatePrefab"];
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Target + "/Prefabs/Attack/" + template + ".prefab");
        var root = UnityEngine.Object.Instantiate(source);
        SceneManager.MoveGameObjectToScene(root, preview);
        root.name = name;
        try
        {
            int index = 0;
            foreach (var renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var original = materials[i];
                    string path = Target + "/Materials/Melee/" + name + "_" + index++ + ".mat";
                    LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material == null) { material = new Material(original); AssetDatabase.CreateAsset(material, path); }
                    material.CopyPropertiesFromMaterial(original);
                    var parameters = original.GetVector("_SwordBlurParams");
                    parameters.x *= (float)row["length"];
                    material.SetVector("_SwordBlurParams", parameters);
                    EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material);
                    materials[i] = material;
                }
                renderer.sharedMaterials = materials;
            }
            return PrefabUtility.SaveAsPrefabAsset(root, Target + "/Prefabs/Attack/" + name + ".prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static GameObject BuildThrust(Dictionary<ulong, Texture2D> textures, Scene preview)
    {
        const string name = "SpearThrust", effect = "SpearAttack";
        string directory = Source + "/Metadata/Emitters/" + effect;
        var data = JObject.Parse(File.ReadAllText(directory + "/000_SpearBlur.json"));
        var material = LinkChargeEffectSetup.BuildMaterial(Shader.Find("Zelda/Effects/OriginalCharge"), effect,
            "000_SpearBlur", data, directory, textures);
        string path = Target + "/Prefabs/Attack/" + name + ".prefab";
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
        if (!exists) SceneManager.MoveGameObjectToScene(root, preview);
        try
        {
            for (int i=root.transform.childCount-1;i>=0;i--) UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            var old = root.GetComponent<ParticleSystem>();
            if(old!=null) UnityEngine.Object.DestroyImmediate(old);
            var emitter = new GameObject("SpearBlur");
            emitter.transform.SetParent(root.transform,false);
            var particles = emitter.AddComponent<ParticleSystem>();
            LinkChargeEffectSetup.Configure(particles, data, material, new Dictionary<ulong, Mesh>(), 0);
            var main = particles.main;
            // The original designated velocity is .1 source units per 30Hz source step along +Z.
            main.startSpeed = (float)data["ParticleVelocity"]["DesignatedDirScale"] * 30f;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            // 1492 自行用发射器+Z做定向billboard；不能先由Unity按View旋转源XY四边形。
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.mesh = Quad();
            if (particles.GetComponent<ParticleEmitterSpace>() == null) particles.gameObject.AddComponent<ParticleEmitterSpace>();
            LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else UnityEngine.Object.DestroyImmediate(root); }
    }

    static Mesh Quad()
    {
        string path = Target + "/Meshes/Melee/SpearDirectionalQuad.asset";
        LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { mesh = new Mesh { name = "SpearDirectionalQuad" }; AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear();
        mesh.vertices = new[] { new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0) };
        mesh.uv = mesh.uv2 = new[] { new Vector2(0,0),new Vector2(1,0),new Vector2(0,1),new Vector2(1,1) };
        mesh.colors32 = Enumerable.Repeat((Color32)Color.white,4).ToArray();
        mesh.triangles = new[] { 0,2,1,1,2,3 };mesh.RecalculateNormals();mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssetIfDirty(mesh);return mesh;
    }

    static SwordBlurData ImportBlur()
    {
        var document = JObject.Parse(File.ReadAllText(Source + "/Metadata/MeleeSwordBlur.json"));
        // 玩家枪在原 dispatcher 中跳过 WeaponBlur，原始研究保留，运行资源只导入双手刀光。
        var actions = document["actions"].Where(a => !((string)a["key"]).StartsWith("spear_", StringComparison.Ordinal)).ToArray();
        var sources = new HashSet<string>(actions.SelectMany(a => a["segments"]).Select(s => (string)s["source"]));
        var records = document["records"].Where(r => sources.Contains((string)r["animation"]))
            .ToDictionary(r => (string)r["animation"], r => r, StringComparer.Ordinal);
        var matrices = new Dictionary<string, (Matrix4x4[] Weapon, Matrix4x4[] Base)>();
        var reflect = Matrix4x4.Scale(new Vector3(-1,1,1));
        foreach (var pair in records)
        {
            var samples = pair.Value["samples"];
            var weapon = samples.Select(s => LinkBladeEffectSetup.ReadSourceFrame(s,"weapon")).ToArray();
            var bases = samples.Select(s => LinkBladeEffectSetup.ReadSourceFrame(s,"base")).ToArray();
            for (int block=0;block<weapon.Length/10-1;block++)
            {
                int first=block*10;var a=weapon[first];var b=weapon[first+10];
                for(int k=0;k<10;k++)
                {
                    int i=first+k;float t=k/10f;
                    var position=.5f*(Vector3)weapon[i].GetColumn(3)+.5f*Vector3.Lerp(a.GetColumn(3),b.GetColumn(3),t);
                    weapon[i]=Matrix4x4.TRS(position,Quaternion.Slerp(a.rotation,b.rotation,t),Vector3.one);
                }
            }
            for(int i=0;i<weapon.Length;i++){weapon[i]=reflect*weapon[i]*reflect;bases[i]=reflect*bases[i]*reflect;}
            matrices.Add(pair.Key,(weapon,bases));
        }
        var animations = new List<SwordBlurData.Animation>();
        var set = AssetDatabase.LoadAssetAtPath<CharacterAnimSet>("Assets/GameAsset/Characters/Link/Animations/LinkAnimationSet.asset");
        foreach(var action in actions)
        {
            var segments=action["segments"].ToArray();float total=0,start=float.PositiveInfinity,end=0;
            foreach(var segment in segments)
            {
                float first=(float)segment["startFrame"],last=(float)segment["endFrame"],rate=(float)segment["rate"];
                if(records.TryGetValue((string)segment["source"],out var record))
                {
                    float a=Mathf.Max(first,(float)record["startFrame"]),b=Mathf.Min(last,(float)record["endFrame"]);
                    if(b>a){start=Mathf.Min(start,total+(a-first)/rate);end=Mathf.Max(end,total+(b-first)/rate);}
                }
                total+=(last-first)/rate;
            }
            if(float.IsPositiveInfinity(start))continue;
            string key=(string)action["key"];
            var binding=set.SkillAnimations.Single(b=>b.Key==key);
            if(Mathf.Abs(binding.Clip.length-total/30f)>.001f)throw new InvalidDataException("动作裁剪与WBR计划不同步："+key);
            int count=Mathf.RoundToInt((end-start)*10f);var weapon=new Matrix4x4[count];var bases=new Matrix4x4[count];
            for(int i=0;i<count;i++)
            {
                float frame=start+i/10f,offset=0;
                foreach(var segment in segments)
                {
                    float first=(float)segment["startFrame"],rate=(float)segment["rate"],duration=((float)segment["endFrame"]-first)/rate;
                    if(frame<offset+duration && records.TryGetValue((string)segment["source"],out var record))
                    {
                        var source=matrices[(string)segment["source"]];float index=(first+(frame-offset)*rate-(float)record["startFrame"])*10f;
                        weapon[i]=Sample(source.Weapon,index);bases[i]=Sample(source.Base,index);break;
                    }
                    offset+=duration;
                }
            }
            animations.Add(new SwordBlurData.Animation{Key=key,FrameCount=total,StartFrame=start,EndFrame=end,WeaponFrames=weapon,BaseFrames=bases});
        }
        string path=Target+"/Meshes/Melee/MeleeSwordBlur.asset";LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
        var data=AssetDatabase.LoadAssetAtPath<SwordBlurData>(path);
        if(data==null){data=ScriptableObject.CreateInstance<SwordBlurData>();AssetDatabase.CreateAsset(data,path);}
        data.Animations=animations.ToArray();EditorUtility.SetDirty(data);AssetDatabase.SaveAssetIfDirty(data);return data;
    }

    static Matrix4x4 Sample(Matrix4x4[] frames,float index)
    {
        index=Mathf.Clamp(index,0,frames.Length-1);int a=Mathf.FloorToInt(index),b=Mathf.Min(a+1,frames.Length-1);float t=index-a;
        return Matrix4x4.TRS(Vector3.Lerp(frames[a].GetColumn(3),frames[b].GetColumn(3),t),Quaternion.Slerp(frames[a].rotation,frames[b].rotation,t),Vector3.one);
    }

    static CueBinding Copy(CueBinding source,string key)
    {
        var result=new CueBinding();
        if(source!=null) foreach(var field in typeof(CueBinding).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public))
            field.SetValue(result,field.GetValue(source));
        result.Key=key;return result;
    }

    static void ApplyVariants(JToken variants)
    {
        const string path="Assets/GameAsset/Characters/Link/Prefabs/LinkPlayer.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var serialized=new SerializedObject(root.GetComponent<ActorCueView>());var field=serialized.FindProperty("variants");field.arraySize=variants.Count();
            int i=0;foreach(var row in variants)
            {
                var element=field.GetArrayElementAtIndex(i++);
                element.FindPropertyRelative("EquipmentKey").stringValue=(string)row["equipment"];
                element.FindPropertyRelative("CueKey").stringValue=(string)row["cue"];
                element.FindPropertyRelative("VariantKey").stringValue=(string)row["variant"];
                element.FindPropertyRelative("MinPlanarSpeed").floatValue=(float?)row["minSpeed"]??0f;
                element.FindPropertyRelative("MaxPlanarSpeed").floatValue=(float?)row["maxSpeed"]??0f;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
}
