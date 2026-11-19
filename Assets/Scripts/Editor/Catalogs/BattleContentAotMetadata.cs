using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HybridCLR;
using HybridCLR.CodeGen.AOT;
using HybridCLR.Meta;
using HybridCLR.Mod;
using UnityEditor.Build;
using Zelda.Client;

namespace Zelda.Editor.Catalogs
{
    internal static class BattleContentAotMetadata
    {
        internal static string[] SelectAssemblies(string aotAssemblyDirectory, string hotUpdateAssemblyDirectory)
        {
            string hotUpdateName = ClientContent.HotUpdateAssemblyName;
            string hotUpdateDll = Path.Combine(hotUpdateAssemblyDirectory, hotUpdateName + ".dll");
            if (!File.Exists(hotUpdateDll))
                throw new BuildFailedException($"找不到目标平台编译的 {hotUpdateDll}。");

            string archive = Path.GetFullPath(aotAssemblyDirectory);
            if (!Directory.Exists(archive))
                throw new BuildFailedException($"找不到 APK 对应的裁剪后 AOT 程序集存档 {archive}。");

            var hotUpdateNames = new List<string> { hotUpdateName };
            var resolver = new CombinedAssemblyResolver(
                new FixedSetAssemblyResolver(hotUpdateAssemblyDirectory, hotUpdateNames),
                new PathAssemblyResolver(archive));
            var analyzer = new AOTReferenceAnalyzer(new AOTReferenceAnalyzer.Options
            {
                Collector = new AssemblyReferenceDeepCollector(resolver, hotUpdateNames),
                MaxIterationCount = Math.Min(20, SettingsUtil.HybridCLRSettings.maxGenericReferenceIteration),
            });
            analyzer.Run();

            string[] assemblies = analyzer.AotGenericTypes.Select(type => type.Type.Module.Name.ToString())
                .Concat(analyzer.AotGenericMethods.Select(method => method.Method.Module.Name.ToString()))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .Select(name => Path.Combine(archive, name))
                .ToArray();

            if (assemblies.Length == 0)
                throw new BuildFailedException("HybridCLR 没有找到当前 HotUpdate.dll 所需的 AOT 补充元数据。");
            foreach (string assembly in assemblies)
            {
                if (!File.Exists(assembly))
                    throw new BuildFailedException($"APK 的 AOT 程序集存档缺少 {assembly}。");
            }

            return assemblies;
        }
    }
}
