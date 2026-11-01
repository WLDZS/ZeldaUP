using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Zelda.Protocol
{
    public static class ConfigFingerprint
    {
        /// <summary>服务器从磁盘读取全部 JSON，再交给统一的指纹算法。</summary>
        public static string Compute(string directory)
        {
            return Compute(GetFiles(directory).Select(file => new KeyValuePair<string, string>(
                Path.GetRelativePath(directory, file), File.ReadAllText(file))));
        }

        /// <summary>根据配置的相对路径与 JSON 内容计算指纹，不依赖配置的存储位置。</summary>
        public static string Compute(IEnumerable<KeyValuePair<string, string>> configs)
        {
            var files = configs
                .Select(file => new KeyValuePair<string, string>(file.Key.Replace('\\', '/'), file.Value))
                .OrderBy(file => file.Key, StringComparer.Ordinal)
                .ToArray();
            using (var content = new MemoryStream())
            using (var writer = new BinaryWriter(content, Encoding.UTF8, leaveOpen: true))
            using (var hash = SHA256.Create())
            {
                writer.Write(files.Length);
                foreach (var file in files)
                {
                    // BinaryWriter 会记录字符串长度，避免不同文件的内容拼接后产生歧义。
                    writer.Write(file.Key);
                    writer.Write(NormalizeJson(file.Value));
                }
                writer.Flush();
                content.Position = 0;
                return BitConverter.ToString(hash.ComputeHash(content)).Replace("-", "");
            }
        }

        /// <summary>只读取 JSON；使用相对路径的固定排序，不依赖磁盘枚举顺序或本机语言。</summary>
        public static string[] GetFiles(string directory)
        {
            return Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
                .Where(file => string.Equals(Path.GetExtension(file), ".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => Path.GetRelativePath(directory, file).Replace('\\', '/'), StringComparer.Ordinal)
                .ToArray();
        }

        private static string NormalizeJson(string json) => json.TrimStart('\uFEFF').Replace("\r\n", "\n");
    }
}
