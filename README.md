<a id="zh"></a>

# 战雷涂装管理器 · WTSkinManager

**简体中文** · [English](#en)　|　[下载最新版](https://github.com/Nchoneko/WTSkinManager/releases/latest) · [更新日志](CHANGELOG.md) · [反馈问题](https://github.com/Nchoneko/WTSkinManager/issues)

在 Windows 上为《战争雷霆》安装和管理自定义涂装与语音包。一个压缩包里有多个国家的同型载具时，可以对照图标、载具 ID 和目标目录，只安装勾选的部分。

**v1.0.0.5 · WinUI 3**　[安装与升级](#install-zh) · [导入涂装](#import-zh) · [涂装管理](#skins-zh) · [语音包](#voice-zh) · [设置与图标包](#settings-zh) · [构建](#build)

![涂装管理的国家筛选、搜索栏和三辆示例载具](docs/winui/skins.png)

> 涂装管理截图来自 v1.0.0.3，其他页面截图来自 v1.0.0.2。载具图标包单独下载。项目与 Gaijin Entertainment 无隶属关系。

<a id="install-zh"></a>

## 安装与升级

1. 在 [GitHub Releases](https://github.com/Nchoneko/WTSkinManager/releases/latest) 下载 **`WTSkinManager.exe`**。支持 Windows 10 2004 及以上或 Windows 11 x64，安装包包含 .NET 10 和 Windows App SDK 运行时。
2. 如需校验，在下载目录运行 `certutil -hashfile WTSkinManager.exe SHA256`，与同一版的 `WTSkinManager.exe.sha256` 比对。`updates.dat` 是更新日志，无需手动安装。
3. 升级前关闭管理器，核对安装器识别的原目录。原地升级保留配置。根目录的 `WTSkinManager.exe` 用于启动，`app` 存放运行时，`data` 默认存放用户数据。
4. 首次启动请阅读[用户协议](USER_AGREEMENT.md)。在 **设置 → 使用偏好 → 游戏目录** 自动检测或手动选择 War Thunder 根目录。选择包含 `UserSkins` 的上一级目录。

**单实例与覆盖安装**　重复启动会唤回同一 Windows 会话中的管理器。升级前请先完成导入。安装器会请求关闭目标目录中的管理器，退出后等待 1 秒再继续。若提示文件被占用，请关闭占用程序后重试，不要跳过运行库文件。

**旧版检测不到更新？** 部分手动安装的旧版缺少发布日期。请从 [GitHub 正式发布页](https://github.com/Nchoneko/WTSkinManager/releases/latest) 下载 `WTSkinManager.exe`，关闭管理器后在原目录升级。自 v1.0.0.4 起，缺少安装发布日期时会使用内嵌的 UTC 构建时间。手动检查时会分别提示网络、限流和发布信息读取错误。

**检查更新**　检查结果缓存 1 分钟。可在「设置 → 更新与日志」开启启动检查，或手动检查、下载安装包并在校验通过后启动安装。3.9.36 及后续版本按正式版发布日期检查，同版本不会重复提示。3.9.35 及更早版本请手动升级。

<a id="import-zh"></a>

## 导入涂装

![导入队列中四架 F-35A 只有两架已勾选，另外两架缺少目标文件夹](docs/winui/import.png)

1. 从侧栏打开 [War Thunder Live](https://live.warthunder.com/feed/all/) 或 [WTliker](https://wtliker.com/) 获取涂装。在「导入涂装」拖入 ZIP 或已解压的文件夹，也可以用右上角按钮选择。支持多个包排队、移除单个包、清空列表和取消识别。
2. 选中左侧包，核对文件数、大小和已选载具。程序根据 `.blk` 和目录结构识别载具。悬停可查看预览、等级、各模式分房权重和上次导入时间，显示内容取决于可用数据。识别有误时，用「指定载具」搜索名称或 ID，也可输入 ID。
3. **缺少文件夹**时，可在游戏内为该载具创建涂装模板，然后点击「刷新文件夹」。也可在使用偏好中选择每次询问、自动创建或关闭创建。仍无目标目录的项目会跳过。
4. 勾选载具，点「导入选中」。确认页可修改或还原涂装文件夹名、核对目标路径，遇到同名可选自动改名、备份后覆盖或跳过。关闭导入前备份后，覆盖选项不可用。
5. 查看进度、结果和跳过的文件。可取消导入，等待停止和恢复完成。下次启动若检测到未完成的操作，可按提示恢复，并在 `recovery` 中保留恢复前的文件。

**导入限制**　每个涂装包最多 5,000 个文件，单文件最大 512 MiB，解压后合计最多 4 GiB。涂装文件夹名最多 64 个字符。

例如，给德国 F-35A 安装名为 `Winter` 的涂装，目标为 `UserSkins/template_f_35a_germany/Winter/`。同一载具可以保留多个涂装子目录。点击「打开 UserSkins」可直接检查结果。

<a id="skins-zh"></a>

## 涂装管理

- 打开「全部国家」查看各国载具数量，选择科技树国家后即可在该范围内搜索。刷新时会保留所选国家，若该国已没有载具则回到「全部国家」。
- 按载具名称、国家、目录或涂装名搜索。卡片随窗口宽度排列，最多四列，显示图标、简称、全名、国家、目录和涂装数量。简体中文优先使用科技树简称。遇到同名载具，请核对国家标记和目录 ID。
- 点击卡片，在右侧勾选一项或多项涂装，打开文件夹、备份或删除。删除需要确认，备份成功后才会删除选中项。手动调整磁盘目录后点击「刷新」。
- 在 **设置 → 使用偏好** 打开备份目录或查看导入日志。手动恢复前先保留当前文件，再将备份中的涂装放回对应载具目录并刷新。请另外保存重要文件。

<a id="voice-zh"></a>

## 语音包

![语音包页面展示按基名归组的两张来源未知卡片](docs/winui/voices.png)

| 操作 | 实际行为 |
| --- | --- |
| 导入 | 在语音包页面拖入 ZIP 或 `.bank`。同一 ZIP 按包管理，文件平铺至 `sound/mod`。跳过以 `#` 开头或含 `READ_ME` 的说明包。同名可跳过、备份后覆盖或取消。 |
| 查看 | 刷新扫描磁盘。没有导入记录时，`X.bank` 与 `X.assets.bank` 合为一张「来源未知」卡片。可看大小、文件数、状态，打开所在文件夹。 |
| 停用或恢复 | 禁用会将文件移到程序数据目录的 `voice-disabled`，卡片保留。可筛选「全部 / 已禁用」。重新启用遇到同名文件会停止，避免覆盖。重新导入已禁用的包会保持禁用。下次启动游戏生效。 |
| 更改信息 | 编辑显示名、简介、封面和来源链接。封面支持 PNG、JPG、JPEG、WebP，最大 5 MB。填写 `live.warthunder.com` 的 HTTPS 链接可获取封面和简介，支持重新抓取、清除封面和恢复自动。手动内容优先，改名不改磁盘文件。 |
| 删除 | 确认后先备份再删除，已禁用的包也可删除。 |

**全局开关与单包开关分开管理。** 首次进入时，程序可检查游戏根目录 `config.blk` 的 `sound` 段。`enable_mod:b=yes` 和 `fmod_sound_enable:b=yes` 都需要开启。仅在确认「备份并修改」后写入配置。可以拒绝，在「设置 → 界面设置」关闭检测或重置提示。关闭检测不会关闭游戏模组，也不会阻止导入。

<a id="settings-zh"></a>

## 设置与图标包

<details>
<summary>查看设置截图</summary>

![界面设置中的主题、缩放、动画、语言和语音包检测](docs/winui/settings.png)

</details>

| 分区 | 可用功能 |
| --- | --- |
| 界面设置 | 暗夜琥珀、军绿战术、冷蓝夜航、纸白四种主题，75%–150% 缩放、动画、中英文切换、语音配置检测与提示重置 |
| 使用偏好 | 游戏目录、导入前备份、保留最近 1–50 份自动备份、缺失目录策略、程序目录、备份及导入日志 |
| 发布者签名 | 查看、补装或移除当前用户的受信任发布者证书。仅在了解并信任证书来源时安装。安装证书不会为未签名的程序添加签名。 |
| 更新与日志 | 启动检查、手动更新、发布页、上次检查时间、更新日志和更早版本 |
| 涂装包下载 | 下载入口、导入或删除载具图标包、查看图标包状态 |
| 关于 | 版本信息、问题反馈、开源协议。支付宝和微信赞助码直接并排显示，窄窗口自动上下排列。 |

**卡片没有图片？** 载具图标包约 291 MB，单独分发。下载后如有外层压缩包，请解压到得到 `vehicles.zip` 为止。进入「设置 → 涂装包下载」，拖入或选择这个 ZIP。没有图标包时显示占位图，仍可导入涂装。

[百度网盘](https://pan.baidu.com/s/1DMcRFAl16eaxmwVnKb-lEA?pwd=bedy) · [夸克网盘](https://pan.quark.cn/s/dad0fa59501a) · [123 云盘](https://1816316610.share.123pan.cn/123pan/mqhqVv-QiRG3?pwd=ilAq#) · [Google Drive](https://drive.google.com/file/d/1Xgo_oAew1j6c37l1pP0UnnIR8sXJ6fiU/view?usp=sharing)

[返回顶部](#zh) · [构建与许可](#build)

---

<a id="en"></a>

# WTSkinManager

[简体中文](#zh) · **English**　|　[Download](https://github.com/Nchoneko/WTSkinManager/releases/latest) · [Changelog in Chinese](CHANGELOG.md) · [Report an issue](https://github.com/Nchoneko/WTSkinManager/issues)

Manage custom War Thunder skins and voice packs on Windows. When a ZIP contains skins for several variants, check the vehicle ID, nation badge and destination before choosing which ones to install.

**v1.0.0.5 · WinUI 3**　[Install](#install-en) · [Import](#import-en) · [Manage skins](#skins-en) · [Voice packs](#voice-en) · [Settings](#settings-en) · [Build](#build)

<a id="install-en"></a>

## Install or upgrade

1. Download **`WTSkinManager.exe`** from [GitHub Releases](https://github.com/Nchoneko/WTSkinManager/releases/latest). Windows 10 version 2004 or later or Windows 11 x64 is required. The installer includes .NET 10 and the Windows App SDK runtime.
2. To verify the download, run `certutil -hashfile WTSkinManager.exe SHA256` and compare the result with `WTSkinManager.exe.sha256` from the same release. The app reads release notes from `updates.dat` automatically.
3. Close the manager before upgrading and check the installation path detected by setup. In-place upgrades preserve settings. Launch `WTSkinManager.exe` from the installation root. Runtime files live in `app` and user data defaults to `data`.
4. Read the [user agreement](USER_AGREEMENT.md). Under **Settings → Preferences**, auto-detect or select the War Thunder root folder containing `UserSkins`. Switch languages under **Settings → Appearance → Language**.

**Single instance and upgrades**　Launching the manager again restores the existing window in the same Windows session. Finish imports before upgrading. Setup asks the manager in the target folder to close and waits one second after it exits. If files are still in use, close the application holding them and retry. Do not skip runtime files.

**Update missing?** Some older manual installations lack a release date. Download `WTSkinManager.exe` from [Releases](https://github.com/Nchoneko/WTSkinManager/releases/latest), close the manager and install in the same folder. Starting with v1.0.0.4, the app falls back to its embedded UTC build time. Manual checks distinguish connection errors, rate limits and unreadable release data.

Checks reuse cached results for one minute. Enable startup checks or open **Updates and logs** to check manually, download a verified update and launch setup. From 3.9.36 onward, update checks use stable release dates and skip the current version. Upgrade manually from 3.9.35 or earlier.

<a id="import-en"></a>

## Import skins

![Two of four F-35A variants selected in a sample import](docs/winui/import.png)

1. Find skins through the [War Thunder Live](https://live.warthunder.com/feed/all/) or [WTliker](https://wtliker.com/) sidebar links. Drop ZIPs or extracted folders into **Import skins**, or use the file and folder pickers. Queue multiple packages, remove individual entries, clear the list or cancel scanning.
2. Select a package to review its size, files and vehicle matches. Detection uses `.blk` names and folder structure. Hover for a preview, rank, mode-specific battle ratings and previous import time when available. To correct a match, search by name or ID or enter an ID manually.
3. For missing folders, create a template in the game and refresh the folder list. Preferences can prompt, create folders automatically or leave them missing. Targets still missing at import time are skipped.
4. Check the vehicles to install. Review destinations, edit or reset folder names, and choose automatic renaming, backup before overwrite or skipping for conflicts. Disabling backups removes the overwrite option.
5. Review progress and skipped files. If you cancel, wait for recovery to finish. After an interruption, the next launch can offer to restore files and keep the current copies under `recovery`.

**Import limits**　Each skin package can contain up to 5,000 files, 512 MiB per file and 4 GiB total uncompressed. Skin folder names are limited to 64 characters.

For example, `UserSkins/template_f_35a_germany/Winter/` holds one skin for the German F-35A. Each vehicle can have several skin folders. Use **Open UserSkins** to inspect the result.

<a id="skins-en"></a>

## Manage skins

![Nation filter and search with three sample vehicles](docs/winui/skins.png)

Use **All nations** to see vehicle counts and filter by tech tree. Search applies within the selected nation. Refresh keeps the selection unless the nation has no vehicles left.

Search by vehicle, nation, folder or skin name. The grid fits up to four columns. Cards show the icon, title, full name, nation, folder and skin count. Simplified Chinese prefers tech-tree names. Check the nation symbol and folder ID to distinguish variants.

Select a card and check one or more skins on the right. Open the folder, back up selections or confirm deletion. The manager backs up selected skins before removing them. Refresh after external changes. **Preferences** provides access to backups and the import log. To restore manually, preserve your current files, copy the backed-up skin to its vehicle folder and refresh.

<a id="voice-en"></a>

## Voice packs

![Two sample voice packs grouped by base filename](docs/winui/voices.png)

- Drop a ZIP or individual `.bank` files into **Voice packs**. A ZIP is managed as one pack. Banks go directly into `sound/mod`. Names starting with `#` or containing `READ_ME` are skipped. On conflicts, skip, back up and overwrite, or cancel.
- Refresh to rescan. Untracked `X.bank` and `X.assets.bank` appear together as an unknown-source card. Inspect size, file count and status or open the containing folder.
- Filter by **All** or **Disabled**. Disabling moves files to `voice-disabled` in app data. Re-enabling stops on filename conflicts. Reimporting a disabled pack keeps it disabled. Restart the game to apply changes. Confirming deletion backs up the pack first, including disabled packs.
- Edit the display name, description, cover and source link. Cover files can be PNG, JPG, JPEG or WebP up to 5 MB. Use an HTTPS link on `live.warthunder.com` to fetch a preview. Refetch, clear the cover or restore automatic values. Manual fields take priority. Display names do not rename files.

**Game-wide sound mods** require both `enable_mod:b=yes` and `fmod_sound_enable:b=yes` in the `sound` block of `config.blk`. On first visit, the app can check these values and offer to back up and edit the file. It only writes after confirmation. Decline, reset the prompt or disable checks under **Appearance**. This preference does not toggle sound mods or block imports.

<a id="settings-en"></a>

## Settings and vehicle icons

<details>
<summary>View the Appearance page</summary>

![Theme, zoom, language, animation and voice checks](docs/winui/settings.png)

</details>

| Section | Controls |
| --- | --- |
| Appearance | Amber Night, Military Green, Cold Blue or Paper White, 75%–150% zoom, animations, language and voice checks |
| Preferences | Game folder, overwrite backups, retention of 1–50 automatic backups, missing folders, program folder, backups and import log |
| Publisher | Inspect, install or remove a trusted publisher certificate for the current user. Only trust a verified source. Installing a certificate does not sign unsigned software. |
| Updates and logs | Startup and manual checks, release page, last check and version history |
| Icon packs | Download links, status, import and removal |
| About | Version, feedback, and license. Alipay and WeChat support codes appear side by side and stack on narrow screens. |

**Missing vehicle pictures?** Download the separate icon pack (about 291 MB) from [Google Drive](https://drive.google.com/file/d/1Xgo_oAew1j6c37l1pP0UnnIR8sXJ6fiU/view?usp=sharing), [Baidu](https://pan.baidu.com/s/1DMcRFAl16eaxmwVnKb-lEA?pwd=bedy), [Quark](https://pan.quark.cn/s/dad0fa59501a) or [123 Pan](https://1816316610.share.123pan.cn/123pan/mqhqVv-QiRG3?pwd=ilAq#). Extract any outer archive, then drop or select `vehicles.zip` under **Settings → Icon packs**. Skin imports work with placeholder images too.

---

<a id="build"></a>

## 从源码构建 / Build from source

Windows x64 · .NET 10 SDK · Inno Setup 6 ([构建脚本 / Build script](winui/build-installer.ps1))

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File winui/build-installer.ps1 -OutputDir out/winui-local
```

- Inno Setup 需包含简体中文语言文件。每次使用新的输出目录，生成安装包、SHA-256 文件和更新日志。`build/build.ps1` 用于旧版 WinForms。
- Include Simplified Chinese language files in Inno Setup. Use a fresh output folder for the installer, checksum and release notes. `build/build.ps1` builds the legacy WinForms client.

**发布约定 / Release policy**　每版使用新的四段版本号、标签和正式 Release，以新的 UTC 发布时间触发更新。仅替换附件不会触发提示。从 v1.0.0.2 起，新增日志仅用简体中文。

Use a new four-part version, tag and stable release with a later UTC publication time. Replacing assets alone does not trigger an update. New release notes are in Simplified Chinese only.

## 数据、许可与使用范围 / Data, licensing and scope

- [Apache License 2.0](LICENSE) · [第三方声明 / Third-party notices](NOTICE) · [用户协议 / User agreement](USER_AGREEMENT.md)
- 载具 ID 与名称参考 [War-Thunder-Datamine](https://github.com/gszabi99/War-Thunder-Datamine)，等级、分房权重和图标资料参考 [War Thunder Wiki](https://wiki.warthunder.com/)。数据以游戏内为准。Vehicle IDs and names use the datamine project. Ranks, battle ratings and icon references use the Wiki. In-game data takes precedence.
- 载具图标包不随安装包、源码或 GitHub Release 分发。截图中的游戏素材归各权利人所有，不适用代码许可。Vehicle artwork belongs to its respective owners and is excluded from the code license. The icon pack is distributed separately.
- 本工具会写入程序数据、`UserSkins`、`sound/mod`，并可在用户确认后修改 `config.blk`。请另行备份重要文件。Keep independent backups. The app writes to its data folder, skin and sound mod directories, and can edit `config.blk` with confirmation.
- War Thunder 是 Gaijin Entertainment 的商标。本项目为独立第三方工具。War Thunder is a trademark of Gaijin Entertainment. This independent project is not affiliated with or endorsed by Gaijin Entertainment.

[简体中文](#zh) · [English](#en)
