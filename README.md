# 妖灵音律

吉星派对的 CesiumLoader 音游 Mod。支持四轨自制谱、长按、试听、速度和偏移调节，以及分难度保存最高分和通关成就。

## 安装

从 Releases 下载压缩包，解压到 AstralParty_ModLoader/mods 下，保留 YaolingRhythm 文件夹。更新前请备份自己的配置。

**运行需要 Windows 和与 CesiumLoader SDK 4.5.1 兼容的加载器。** 从 v0.5.11 开始，完整发布包包含 Bundles 游戏资源、6 首原版歌曲、试听和 24 张原版谱面。当前仅显示 4K 的 EZ 和 HD，共 12 张。无需另装旧版客户端或编辑 Depot.txt。自定义歌曲和个人成绩不随包分发，覆盖更新时请保留自己的 Songs 目录。源码仓库不含资源，从源码构建时可沿用完整发布包的 Bundles 和 Builtin。

## 游玩

按 / 打开或关闭音游，选曲页按 R 刷新。默认按键为 D、F、J、K，可在游戏按键设置底部修改。按 P 暂停。v0.5.12 起同档位固定下落速度，x5 走完整条轨道约 1.2 秒，x10 约 0.6 秒。BPM 只影响节拍动画。偏移每次变化 5 ms，正值让音符晚到，点击中间归零。

## 导入 osu!mania 4K

安装 Python 3.9 或更高版本。双击 YaolingOsu 下的拖拽导入.exe，拖入 .osz、.osu 或文件夹。单张谱面需要配套音频。可将 FFmpeg 加入 PATH 或放在工具旁，用于音频转码和截取试听。

一键扫描和监听工具读取 sources.txt，每行一个目录。只导入原生 4K，按音符数配对 EZ 和 HD，自动跳过重复谱面。暂不转换变速特效、独立打击音和故事板。

## 构建

使用 .NET SDK 构建，SDKDir 指向 CesiumLoader.SDK.dll 所在目录，GameRefs 指向游戏引用程序集目录，UnityRefs 指向 Unity UI、TMP 和动画等引用程序集目录。编译后将 DLL 放到 YaolingRhythm 目录。用 Windows .NET Framework 编译器在 YaolingRhythm/YaolingOsu 下构建导入工具。

~~~powershell
dotnet build src -c Release "-p:SDKDir=$env:SDKDir" "-p:GameRefs=$env:GameRefs" "-p:UnityRefs=$env:UnityRefs"
Set-Location YaolingRhythm/YaolingOsu
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /codepage:65001 /target:winexe /out:拖拽导入.exe DropForm.cs
~~~

