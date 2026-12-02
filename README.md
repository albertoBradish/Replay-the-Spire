# 回放尖塔 · Replay the Spire

在《杀戮尖塔 2》里重看自己的对局。按当时的抽牌顺序和随机结果复盘一场战斗，找出某次选择花了多久，或把整段经过导出成有声视频和贴吧直播贴图集。

## 开始使用

1. 六个 Windows 游戏版本共用一个安装包：`0.107.1`、`0.111.0`、`0.111.1`、`0.113.0`、`0.113.1`、`0.114.0`。用过早期历史页试玩包的玩家，先在模组菜单停用 `ReplayDesignReview`，新版历史入口由 `SpireReplay` 提供。
2. 将压缩包中的 `SpireReplay` 文件夹解压到游戏的 `mods` 目录，在游戏的模组菜单启用 **Replay the Spire / 回放尖塔**，按游戏提示重启。
3. 开始一局单人游戏，模组会自动录制。对局结束后，在 **图鉴 → 历史记录** 打开这局，选楼层、回合和卡牌，点向右的单箭头 **观看此刻**。返回历史会回到刚选中的楼层和回合。主菜单的 **回放尖塔** 可打开回放库，也能导入他人分享的记录。
4. 从时间线双击一条战斗记录，定位到对应节点。播放条可以暂停、单步、选择回合或楼层，支持 0.5×、1×、2× 和 4×。打开 **保留思考时间** 可以按录制时的决策节奏观看。

停用旧试玩包后，可以从主菜单的回放库阅读旧记录的时间线与统计。旧记录如果列有 `ReplayDesignReview`，重演时会检查当时的模组组合。测试新版播放和导出时，请新录一局。

回放界面随游戏切换语言。模组专用文案提供简体中文、繁体中文、英语、日语和德语；其他语言使用游戏自带的名称和术语，专用文案回退到英语。旧记录缺少模型编号时保留录制时的名称。

**全局卡牌统计** 按卡牌种类汇总抽牌、手动打出、自动打出、实际扣血和获得格挡。剑旁的数字是实际扣除的敌方生命，盾旁的数字是获得的格挡。表头标明每一列的含义，时间线中的图标可以悬停查看完整记录。选中卡牌可展开明细，跳回对应战斗。同名卡牌的多张副本合并统计。收益归属采用游戏报告的直接来源。

## 分享对局

| 想分享的内容 | 在回放库中的操作 | 得到的文件 |
| --- | --- | --- |
| 可在游戏中自由观看的一局 | **导出 → 整局回放文件** | `.spireplay`，接收者用 **导入回放** 打开 |
| 一层战斗或整局视频 | **本层视频** 或 **导出 → 整局视频** | 720p、30 fps、有游戏原声的 MP4 |
| 更清晰的视频 | **导出 → 高清视频 · 1080p** | 1080p、30 fps、有游戏原声的 MP4 |
| 贴吧直播贴 | **生成整局直播贴** | 按顺序排列的游戏截图、可复制的贴文、可离线打开的图集 |
| 只整理一场战斗 | 选择楼层生成截图或决策图集 | 本层图片与时间线 |

图集目录中只有 `index.html`、`index.txt` 和 `images/`。再次导出同一份记录时会校验并打开已有图集；玩家编辑过的贴文会保留，重新生成的图集另存。

游戏完成一局后会自动生成可分享的回放文件。回放库和导出目录位于游戏用户目录内的 `ReplayTheSpire` 与 `ReplayTheSpire/exports`。安装文件夹通常只有模组本体。接收者要在相同游戏构建、相同模组版本与加载顺序下重演战斗；版本不同时仍可阅读时间线与统计。

有声 MP4 使用 Windows 的进程音频采集和 FFmpeg。Windows 10 2004（build 19041）及以上的 64 位系统会在导出时尝试采集游戏原声，已在 Windows 11 实机验证。首次导出时可以在游戏内安装编码器或选择自己的 `ffmpeg.exe`。普通游玩和原生回放无需安装编码器。导出期间会显示楼层和进度，可以取消。游戏已静音时，可选择按静音设置导出，或仅为本次视频以 25% 音量播放并导出原声。[Windows 进程音频采集说明](https://learn.microsoft.com/en-us/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/) · [OBS 的系统兼容说明](https://obsproject.com/kb/application-audio-capture-guide/) · [FFmpeg Windows 构建来源](https://ffmpeg.org/download.html)

## 构建

需要 .NET 9 SDK 与本地 Windows 版《杀戮尖塔 2》安装。PowerShell 中执行以下命令，生成可直接解压到游戏 `mods` 目录的安装包。

```powershell
./scripts/build.ps1 -GameDirectory 'D:/Games/Slay the Spire 2' -Package
dotnet run --project tests/Storage/StorageTests.csproj -c Release
```

发布包以 0.107.1 的游戏程序集为编译基线，写入 `artifacts/universal/`。每个受支持构建使用同一份 DLL；对局重演仍需与录制时的游戏构建和模组组合匹配。开发流程、实机覆盖与性能测量见[开发基线](docs/development.md)和[验收记录](docs/validation.md)。

## English

Replay the Spire records single-player runs in Slay the Spire 2. Open a recorded run in **Compendium → Run History**, select a floor and turn, then choose **Watch moment**. The main-menu **Replay the Spire** entry opens the full library for imports and exports. Pause, step, jump to a decision, review per-card totals, or export a floor or run as a video or illustrated forum post. Share a `.spireplay` file with players on the same game build and mod set.

The six supported Windows game builds use one DLL. Extract `SpireReplay/` to the game's `mods/` directory, enable the mod in-game and restart. Sound MP4 export uses FFmpeg and Windows process audio capture. Source code is licensed under [GPL-3.0-only](LICENSE).
