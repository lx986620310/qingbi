# 轻壁 · 轻量桌面壁纸 v1.5

参考小鹅桌面的「换壁纸 + 轮播 + 小工具」思路做的 Windows 轻量桌面壁纸软件：无广告、无弹窗、无捆绑、无需管理员权限。

- 最新版下载：<https://github.com/lx986620310/qingbi/releases/latest>
- 检查更新清单：<https://raw.githubusercontent.com/lx986620310/qingbi/main/update.json>

## v1.5 下载（GitHub Release）

| 文件 | 说明 |
| --- | --- |
| [QingBi-v1.5-Setup.exe](https://github.com/lx986620310/qingbi/releases/download/v1.5/QingBi-v1.5-Setup.exe) | Windows 安装包（推荐）：自动安装到 `%LocalAppData%\Programs\QingBi`，创建桌面/开始菜单快捷方式，并注册卸载项；支持静默参数 `--silent`、`--dir=<路径>`、`--no-run` |
| [QingBi-v1.5-Win.zip](https://github.com/lx986620310/qingbi/releases/download/v1.5/QingBi-v1.5-Win.zip) | 免安装版：解压即用（exe + 壁纸示例 + 精选壁纸 + 使用说明） |
| [QingBi-v1.5-Source.zip](https://github.com/lx986620310/qingbi/releases/download/v1.5/QingBi-v1.5-Source.zip) | 完整源码（含安装器源码） |
| [QingBi-v1.5-Full.zip](https://github.com/lx986620310/qingbi/releases/download/v1.5/QingBi-v1.5-Full.zip) | 全部资料（安装包、Win版、源码、截图、示例壁纸） |

> 附件采用英文文件名以兼容 GitHub Releases。安装包为自研安装向导，未做数字签名，Windows SmartScreen 可能提示「未知发布者」，点「更多信息 → 仍要运行」即可。

## 功能

- **壁纸库（本地）**：添加文件夹 / 添加图片 / 拖拽导入，缩略图网格，一键设为壁纸，收藏星标，仅看收藏筛选，右键定位文件。
- **在线精选**：内置 16 个分类——推荐、必应每日、风景、动漫、游戏、动物、美女专区、汽车、小清新、炫酷、爱情、体育、军事、文字、简约4K、4K专区；推荐页混排 44 张，单分类一次加载 24 张，可「换一批」；点「设为壁纸」自动下载高清原图并设置，支持保存到我的壁纸库；离线显示上次缓存。
- **简约4K**：内置 10 张 3840×2160 简约壁纸，随软件附带，不联网也能用。
- **自动轮播**：5 分钟 / 15 分钟 / 30 分钟 / 1 小时 / 2 小时 / 6 小时 / 每天；来源可选本地壁纸库或必应每日一图；支持随机顺序、立即换一张。
- **铺满方式**：填充 / 适应 / 拉伸 / 居中 / 平铺。
- **图片工具**：上传/拖拽本地图片；画笔涂抹去水印（本地内容识别填充）；AI 高清修复（4K / 2K / 1080P / 放大 2 倍，本地超分 + 锐化 + 色彩增强）；保存 PNG/JPEG/BMP、设为壁纸、对比原图、最多 6 步撤销。全程本地处理不联网。
- **深浅主题**：浅色 / 深色一键切换并记忆。
- **托盘菜单**：显示主界面 / 换一张壁纸 / 暂停轮播 / 打开图片工具箱 / 退出轻壁。
- **检查更新（v1.5 新增）**：侧边栏「↑ 检查更新」或「轮播设置 → 版本与更新 → 检查更新」，并行读取本仓库 `update.json`（jsDelivr / GitHub Raw / GitHub raw 回退）或 GitHub Releases API；有新版本时展示更新说明并可打开下载页面；已是最新时给出提示。只手动检查，不后台自动下载或安装。

## 源码结构

- `src/MainForm.cs`、`UiControls.cs`、`Theme.cs`、`Wallpaper.cs`、`ImageToolsCore.cs`、`ImageToolsPanel.cs`、`UpdateService.cs`、`Program.cs`、`app.manifest`：应用源码（C# / WinForms，.NET Framework 4.x）
- `update.json`：检查更新读取的版本清单（版本号、更新说明、下载地址、安装包大小与 SHA256）
- `versions.json`、`CHANGELOG.md`：版本记录

## 编译

在 Windows 上用 .NET Framework 4.x 自带的 `csc.exe` 编译（把源码目录 `src/` 与 `app.ico` 放在同一目录）：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ `
  /out:轻壁.exe /win32icon:app.ico /win32manifest:src\app.manifest `
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll `
  src\Theme.cs src\UiControls.cs src\Wallpaper.cs src\ImageToolsCore.cs src\ImageToolsPanel.cs src\UpdateService.cs src\MainForm.cs src\Program.cs
```

## 版本记录

- **v1.5**（2026-12-30）：新增「检查更新」——侧边栏与设置页一键检查 GitHub 最新版本，多路回退读取版本清单，发现新版可打开下载页；源码与发布包上线 GitHub。
- **v1.4**（2026-12-30）：新增「美女专区」分类，接入 360 美女模特高清壁纸。
- **v1.3**（2026-12-30）：新增「简约4K」分类与 10 张内置 4K 简约壁纸；4K专区混入简约款。
- **v1.2**（2026-12-30）：移除桌面便签，新增「图片工具」——上传图片、去水印、本地 AI 高清修复等。
- **v1.1**（2026-12-30）：在线精选升级，14 个分类、推荐混排 44 张、单分类 24 张、换一批翻页。
- **v1.0**（2026-12-30）：首个版本，本地壁纸库、必应每日、轮播、深浅主题、托盘。

## 数据位置

- 配置：`%LocalAppData%\QingBi\config.json`
- 图片工具输出：`%LocalAppData%\QingBi\tools\`
- 必应缓存：`%LocalAppData%\QingBi\bing\`
- 在线分类缓存：`%LocalAppData%\QingBi\online\`、`%LocalAppData%\QingBi\online360\`
- 本地壁纸库：`%USERPROFILE%\Pictures\轻壁\`
