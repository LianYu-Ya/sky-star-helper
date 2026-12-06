# 光遇徽章助手（Sky STAR Helper）

《光·遇》STAR 徽章的 Windows 本地管理工具。C# / .NET 10 / WPF 。

⚠️⚠️⚠️徽章使用功能依靠内存读写，会修改游戏数据，存在封号风险，请自行判断是否使用。⚠️⚠️⚠️

- 本地徽章列表：添加、编辑、删除、批量导入、最近删除恢复
<img width="1120" height="820" alt="image" src="https://github.com/user-attachments/assets/4514d67a-7789-45f1-8bd3-69031c4ea028" />

- 从徽章链接自动识别 SKU，填中文名并匹配图标
<img width="440" height="318" alt="image" src="https://github.com/user-attachments/assets/af348e05-f8b4-4dd6-896b-82523e4e1a9b" />

- 徽章冷却 / 持续时长按文档预填，可自定义；带倒计时与进度显示
- 每个徽章可设全局快捷键（Ctrl / Alt / Win 开头）
<img width="417" height="628" alt="image" src="https://github.com/user-attachments/assets/b04937b0-dced-4288-8396-29e8af0bca17" />
<img width="800" height="57" alt="image" src="https://github.com/user-attachments/assets/0ebb4dea-45a7-4b66-91e4-16e562f10c3d" />

- 快捷轮盘：游戏中快速使用徽章，且附带冷却指示
<img width="1120" height="820" alt="image" src="https://github.com/user-attachments/assets/6ad3c230-d7af-46e4-85e8-f84c47017404" />

- 自动使用：告别手动反复使用，到达定时自动使用
<img width="186" height="122" alt="image" src="https://github.com/user-attachments/assets/0a521146-aa78-4cc4-9c4c-eeab85deae96" />

## 使用

从 [Releases](https://github.com/LianYu-Ya/sky-star-helper/releases) 下载安装包 `sky-star-helper-Setup-*.exe` 安装即可。安装向导默认使用简体中文，也可以改成英文。程序需要管理员权限才能向游戏进程加载模块。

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

产物在 `installer\output\sky-star-helper-Setup-*.exe`。安装脚本带简体中文和英文，中文系统会默认用中文界面。


## 免责声明

徽章使用功能依靠对游戏进程的内存读写实现，会修改游戏运行中的数据。因此产生的账号封禁、限制或其他后果由使用者自行承担，开发者概不负责。
