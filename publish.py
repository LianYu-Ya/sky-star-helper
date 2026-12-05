"""发布 WPF 版本：python publish.py

输出到 dist/光遇徽章助手 2.0，并把 sky_hook.dll、配置、徽章列表和说明
一起复制进去。
"""

from __future__ import annotations

import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
OUT = ROOT / "dist" / "光遇徽章助手 2.0"
DOTNET = Path(r"C:\Users\Administrator\.dotnet10\dotnet.exe")


def main() -> int:
    dotnet = str(DOTNET) if DOTNET.exists() else "dotnet"
    if OUT.exists():
        shutil.rmtree(OUT, ignore_errors=True)
    OUT.mkdir(parents=True, exist_ok=True)

    args = [
        dotnet, "publish",
        str(ROOT / "src" / "SkyBadge" / "SkyBadge.csproj"),
        "-c", "Release",
        "-r", "win-x64",
        "--self-contained", "true",
        "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:EnableCompressionInSingleFile=true",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-o", str(OUT),
    ]
    print("running:", " ".join(args))
    subprocess.run(args, check=True)

    for name in ("sky_hook.dll", "config.json", "badges.txt",
                 "使用说明.txt"):
        shutil.copy2(ROOT / name, OUT / name)
    assets = OUT / "Assets"
    assets.mkdir(exist_ok=True)
    shutil.copy2(ROOT / "src" / "SkyBadge" / "Assets" / "app.ico",
                 assets / "app.ico")
    icons = ROOT / "src" / "SkyBadge" / "Assets" / "BadgeIcons"
    if icons.exists():
        shutil.copytree(icons, OUT / "Assets" / "BadgeIcons", dirs_exist_ok=True)

    built_exe = OUT / "SkyBadge.exe"
    friendly_exe = OUT / "光遇徽章助手 2.0.exe"
    if built_exe.exists():
        if friendly_exe.exists():
            friendly_exe.unlink()
        built_exe.rename(friendly_exe)
    print("published:", OUT)
    return 0


if __name__ == "__main__":
    sys.exit(main())
