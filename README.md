# 光遇徽章助手（Sky STAR Helper）

《光·遇》STAR 徽章的 Windows 本地管理工具。C# / .NET 10 / WPF 重写版。

- 本地徽章列表：添加、编辑、删除、批量导入、最近删除恢复
- 从徽章链接自动识别 SKU，填中文名并匹配图标
- 徽章冷却 / 持续时长按文档预填，可自定义；带倒计时与进度显示
- 每个徽章可设全局快捷键（Ctrl / Alt / Win 开头，冲突会提示）
- 一键使用：注入模块后由游戏执行对应徽章
- 常驻托盘，可设置关闭窗口时退出或缩到托盘
- 浅色 / 深色 / 跟随系统外观

## 使用

从 [Releases](https://github.com/LianYu-Ya/sky-star-helper/releases) 下载安装包 `SkyBadge-Setup-*.exe` 安装即可。程序需要管理员权限才能向游戏进程加载模块。

首次启动需要先同意免责声明。

## 从源码构建

需要 .NET 10 SDK。

```powershell
dotnet build src\SkyBadge\SkyBadge.csproj -c Release
```

单文件发布：

```powershell
dotnet publish src\SkyBadge\SkyBadge.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o dist
```

## 打包安装程序

需要 [Inno Setup 6](https://jrsoftware.org/isinfo.php)。

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
ISCC.exe installer\SkyBadge.iss
```

产物在 `installer\output\SkyBadge-Setup-*.exe`。

## 数据位置

默认数据目录是程序目录，也可以在设置里更改。徽章名单、使用次数、图标选择都保存在本地，不联网。

## 免责声明

徽章使用功能依靠对游戏进程的内存读写实现，会修改游戏运行中的数据。因此产生的账号封禁、限制或其他后果由使用者自行承担，开发者概不负责。
