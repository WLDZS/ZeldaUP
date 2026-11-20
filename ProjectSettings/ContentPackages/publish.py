import argparse
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import re
import shlex
import struct
import subprocess
import sys
import tarfile
import zlib


PACKAGE = "BattleContent"
POINTER = PACKAGE + ".version"
AOT_FOLDER = "Assets/GameAsset/AotMetadata/"
AOT_MARKER = AOT_FOLDER + "BuildGuid.txt"
AOT_BUILD_GUID_FILE = "AotBuildGuid.txt"
HOT_UPDATE_DLL = "Assets/GameAsset/HotUpdate/HotUpdate.dll.bytes"
BUILD_TARGETS = {
    "android": (13,),
    "ios": (9,),
    "linux": (24,),
    "mac": (2,),
    "windows": (5, 19),
}
REQUIRED_ASSETS = {
    HOT_UPDATE_DLL,
    "Assets/GameAsset/Scenes/Login.unity",
    "Assets/GameAsset/Scenes/Lobby.unity",
    "Assets/GameAsset/Scenes/BattleRoyale01.unity",
}
CONTENT_LAYOUTS = {
    "v2": {"Assets/Resources/ActorPrefabs.asset", "Packages/com.zelda.shared/Resources/Configs/PhysicsLayers.json"},
    "v4": {"Assets/GameAsset/ActorPrefabs.asset", "Packages/com.zelda.shared/Configs/PhysicsLayers.json"},
}

# Staging stays private until every staged file and public name has been checked.
INSTALL = r"""
set -eu
platform=$1
target=$2
pointer=BattleContent.version
current="$target/$pointer"
umask 022
stage=$(mktemp -d "$HOME/.zelda-content.XXXXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
trap 'exit 1' HUP INT TERM

fail() { printf '%s\n' "$1" >&2; exit 1; }

check_target() {
    for directory in "$(dirname "$target")" "$target"; do
        [ ! -L "$directory" ] && { [ ! -e "$directory" ] || [ -d "$directory" ]; } ||
            fail "无效的发布目录：$directory"
    done
    [ ! -L "$current" ] && { [ ! -e "$current" ] || [ -f "$current" ]; } ||
        fail "无效的公开版本文件：$current"
}

check_target
if [ -f "$current" ]; then cp -- "$current" "$stage/.previous"; fi
tar -xmf - -C "$stage" --no-same-owner
(cd "$stage" && sha256sum --check --strict --quiet .checksums)

exec 9>"$HOME/.zelda-content-$platform.lock"
flock -x 9
check_target
if [ -f "$current" ] && cmp -s -- "$stage/$pointer" "$current"; then
    : # An identical version can safely be retried.
elif [ -f "$current" ] && [ -f "$stage/.previous" ]; then
    cmp -s -- "$stage/.previous" "$current" || fail "上传期间公开版本已变化，请重新发布。"
elif [ -f "$current" ] || [ -f "$stage/.previous" ]; then
    fail "上传期间公开版本已变化，请重新发布。"
fi

mkdir -p -- "$target"
[ "$(stat -c %d "$stage")" = "$(stat -c %d "$target")" ] ||
    fail "暂存目录和发布目录不在同一文件系统。"

for source in "$stage"/*; do
    name=${source##*/}
    [ "$name" != "$pointer" ] || continue
    output="$target/$name"
    [ ! -L "$output" ] || fail "公开文件不能是符号链接：$name"
    if [ -e "$output" ]; then
        [ -f "$output" ] && cmp -s -- "$source" "$output" ||
            fail "已发布文件内容冲突，请使用新版本号：$name"
    fi
done
for source in "$stage"/*; do
    name=${source##*/}
    [ "$name" != "$pointer" ] || continue
    output="$target/$name"
    if [ ! -e "$output" ]; then ln -- "$source" "$output"; fi
done
if ! cmp -s -- "$stage/$pointer" "$current"; then
    touch -- "$stage/$pointer"
    mv -Tf -- "$stage/$pointer" "$current"
fi
"""


def regular_file(directory, name):
    path = directory / name
    if path.is_symlink() or not path.is_file():
        raise ValueError(f"缺少构建文件或文件不是常规文件：{name}")
    return path


def bundle_sha256(path, expected_hash, expected_crc, expected_size):
    md5 = hashlib.md5()
    sha256 = hashlib.sha256()
    size = crc = 0
    with path.open("rb") as bundle:
        for chunk in iter(lambda: bundle.read(1024 * 1024), b""):
            size += len(chunk)
            crc = zlib.crc32(chunk, crc)
            md5.update(chunk)
            sha256.update(chunk)
    if (md5.hexdigest(), crc, size) != (expected_hash, expected_crc, expected_size):
        raise ValueError(f"Bundle 的哈希、CRC 或文件大小不匹配：{path.name}")
    return sha256.hexdigest()


def validate_package(platform, directory):
    version_data = regular_file(directory, POINTER).read_bytes()
    if not re.fullmatch(rb"[A-Za-z0-9][A-Za-z0-9._-]*", version_data):
        raise ValueError("BattleContent.version 包含无效版本号。")
    version = version_data.decode("ascii")
    prefix = f"{PACKAGE}_{version}"
    report = json.loads(regular_file(directory, prefix + ".report").read_text(encoding="utf-8-sig"))
    summary = report["Summary"]
    if summary["BuildTarget"] not in BUILD_TARGETS[platform]:
        raise ValueError(f"构建报告的目标平台与 {platform} 不匹配。")
    if (summary["BuildPackageName"], summary["BuildPackageVersion"], summary["BuildPipeline"],
        summary["BuildBundleType"], summary["FileNameStyle"]) != (PACKAGE, version, "ScriptableBuildPipeline", 2, 0):
        raise ValueError("构建报告的包名、版本或构建方式不匹配。")

    manifest_name, hash_name = prefix + ".bytes", prefix + ".hash"
    manifest = regular_file(directory, manifest_name).read_bytes()
    manifest_hash = regular_file(directory, hash_name).read_bytes()
    if struct.pack("<I", zlib.crc32(manifest)).hex().encode("ascii") != manifest_hash:
        raise ValueError("资源清单 CRC 与 .hash 文件不匹配。")

    report_assets, report_bundles = report["AssetInfos"], report["BundleInfos"]
    assets = {asset["AssetPath"]: asset["MainBundleName"] for asset in report_assets}
    layouts = [channel for channel, paths in CONTENT_LAYOUTS.items() if paths.issubset(assets)]
    aot_assets = {path for path in assets if path.startswith(AOT_FOLDER)}
    dll_assets = {path for path in assets if path.lower().endswith(".dll.bytes")} - aot_assets
    if (len(assets) != len(report_assets) or len(assets) != summary["MainAssetTotalCount"]
        or not REQUIRED_ASSETS.issubset(assets) or len(layouts) != 1
        or dll_assets != {HOT_UPDATE_DLL}
        or list(assets.values()).count(assets[HOT_UPDATE_DLL]) != 1):
        raise ValueError("构建报告缺少首包所需资源，或未包含唯一的 HotUpdate.dll.bytes。")
    build_guid_path = directory / AOT_BUILD_GUID_FILE
    if aot_assets or build_guid_path.exists():
        build_guid = regular_file(directory, AOT_BUILD_GUID_FILE).read_text(encoding="ascii")
        if platform != "android" or not re.fullmatch(r"[0-9a-f]{32}", build_guid):
            raise ValueError("资源构建的 APK 标识无效。")
        if (AOT_MARKER not in aot_assets or len(aot_assets) < 2
            or any(not re.fullmatch(r"[^/]+\.dll\.bytes", path[len(AOT_FOLDER):])
                   for path in aot_assets - {AOT_MARKER})
            or {path for path, bundle in assets.items() if bundle == assets[AOT_MARKER]} != aot_assets):
            raise ValueError("构建报告缺少 APK 标识、AOT 元数据或对应的独立 Bundle。")
        channel = "v3-" + build_guid
    else:
        channel = layouts[0]
        if platform == "android" and channel == "v4":
            raise ValueError("新版 Android 资源包需要配套的 APK AOT 元数据。")
    bundle_files = {}
    bundle_records = {}
    for bundle in report_bundles:
        file_hash = bundle["FileHash"]
        file_name = bundle["FileName"]
        if not re.fullmatch(r"[0-9a-f]{32}", file_hash) or file_name != file_hash + ".bundle" or bundle["Encrypted"]:
            raise ValueError(f"构建报告包含无效的内容寻址 Bundle：{file_name}")
        info = file_hash, bundle["FileCrc"], bundle["FileSize"]
        if file_name in bundle_files and bundle_files[file_name] != info:
            raise ValueError(f"构建报告的 Bundle 记录冲突：{file_name}")
        bundle_records[bundle["BundleName"]] = info
        bundle_files[file_name] = info
    if (not bundle_records or len(bundle_records) != len(report_bundles)
        or summary["AllBundleTotalCount"] != len(bundle_records)
        or summary["AllBundleTotalSize"] != sum(info[2] for info in bundle_records.values())
        or not set(assets.values()).issubset(bundle_records)):
        raise ValueError("构建报告的 Bundle 记录不一致。")

    hashes = {
        name: hashlib.sha256(data).hexdigest()
        for name, data in ((POINTER, version_data), (manifest_name, manifest), (hash_name, manifest_hash))
    }
    expected = set(hashes) | bundle_files.keys()
    actual = {path.name for path in directory.iterdir() if path.suffix.lower() in {".bundle", ".bytes", ".hash", ".version"}}
    if expected != actual:
        raise ValueError(f"发布文件列表不匹配。缺少 {sorted(expected - actual)}，多出 {sorted(actual - expected)}。")
    for name, info in bundle_files.items():
        hashes[name] = bundle_sha256(regular_file(directory, name), *info)
    return version, hashes, channel


def add_file(archive, name, size, stream):
    entry = tarfile.TarInfo(name)
    entry.size = size
    entry.mode = 0o644
    archive.addfile(entry, stream)


def publish(platform, directory, alias, target, hashes):
    remote_command = shlex.join(["sh", "-c", INSTALL, "publish", platform, target])
    command = [
        "ssh", "-o", "BatchMode=yes", "-o", "StrictHostKeyChecking=yes",
        "-o", "UpdateHostKeys=no", "-o", "ConnectTimeout=10", "-o", "ServerAliveInterval=15",
        "-o", "ServerAliveCountMax=3", alias, remote_command,
    ]
    check_data = "".join(f"{digest}  {name}\n" for name, digest in hashes.items()).encode("ascii")
    with subprocess.Popen(command, stdin=subprocess.PIPE) as connection:
        try:
            with tarfile.open(fileobj=connection.stdin, mode="w|") as archive:
                for name in hashes:
                    path = regular_file(directory, name)
                    with path.open("rb") as stream:
                        add_file(archive, name, path.stat().st_size, stream)
                add_file(archive, ".checksums", len(check_data), io.BytesIO(check_data))
            connection.stdin.close()
        except BrokenPipeError:
            pass
        if connection.wait() != 0:
            raise ValueError("服务器未确认发布成功。")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("platform", choices=sorted(BUILD_TARGETS))
    parser.add_argument("package_directory", type=Path)
    parser.add_argument("ssh_alias")
    parser.add_argument("remote_directory")
    args = parser.parse_args()
    try:
        if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]*", args.ssh_alias):
            raise ValueError("SSH 别名无效。")
        if (not re.fullmatch(r"(/[A-Za-z0-9][A-Za-z0-9._-]*)+", args.remote_directory)
            or PurePosixPath(args.remote_directory).parent.name != args.platform):
            raise ValueError("远端发布目录与目标平台不一致。")
        version, hashes, channel = validate_package(args.platform, args.package_directory)
        if PurePosixPath(args.remote_directory).name != channel:
            raise ValueError("远端目录与资源包对应的 APK 不匹配。")
        print(f"已校验 {args.platform} {version} 的 {len(hashes)} 个发布文件，正在上传。", flush=True)
        publish(args.platform, args.package_directory, args.ssh_alias, args.remote_directory, hashes)
        print(f"已发布 {args.platform} {version}。", flush=True)
        return 0
    except (OSError, ValueError, KeyError, TypeError) as error:
        print(f"发布失败：{error}", file=sys.stderr, flush=True)
        return 1


if __name__ == "__main__":
    sys.exit(main())
