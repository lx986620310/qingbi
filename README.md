# 轻壁 · 轻量桌面壁纸 v1.7

Windows 轻量桌面壁纸软件：无广告、无弹窗、无捆绑、无需管理员权限。

- 开源主页：<https://github.com/lx986620310/qingbi>
- 最新版下载：<https://github.com/lx986620310/qingbi/releases/latest>

## v1.7 更新

- **客户端内一键更新**：检查到新版本后，点「立即更新」即可在当前客户端下载新版安装包，自动校验文件大小和 SHA256，下载完成后自动关闭轻壁、静默覆盖安装到当前目录并重新启动新版，无需打开浏览器去网站下载。
- 更新失败会自动重试、校验失败自动丢弃，不会安装损坏或被篡改的安装包；若更新清单只提供发布页链接，仍会自动回退到浏览器打开。
- 检查更新优先使用 GitHub Raw 主线路，避免 CDN 旧缓存导致检查到旧版本。

## 壁纸版权说明（v1.6 重点）

**软件内置与在线展示的每一张壁纸，均为 CC0 公共领域或原创 AI 生成，免费、可商用、无需署名：**

- **随软件附带的 18 张精选壁纸（`精选壁纸/`）**：由本项目用 AI 生成并整理，作者放弃全部权利，以 CC0 1.0 公共领域贡献；包括 10 张 3840×2160 简约壁纸与 8 张 1920×1080 分类壁纸（雪山、银河、建筑、红狐、人像、跑车、樱花、霓虹）。
- **在线精选**：只请求 Openverse API，并强制 `license=cc0,pdm`，仅显示 CC0 与公共领域（Public Domain Mark）图片；接口不可用或触发频率限制时自动回退到上述随软件附带的原创 CC0 壁纸。
- **已移除必应每日一图、360 壁纸等第三方版权图库**，并会在启动时清理旧版留下的必应 / 360 缓存，不再下载或展示非 CC0 图片。
- 用户自己添加的本地图片 / 自己上传到图片工具的图片，版权归用户本人所有，软件只在本地处理、不上传。
- 随软件附带的 4 张 `壁纸示例/` 同样为 AI 生成的原创 CC0 壁纸。

## 功能

- **壁纸库（本地）**：添加文件夹 / 添加图片 / 拖拽导入，缩略图网格，一键设为壁纸，收藏星标，仅看收藏筛选，右键定位文件。
- **精选壁纸（全部免版权）**：12 个分类——推荐、风景、自然、动物、美女专区、汽车、小清新、炫酷、星空、建筑、简约4K、4K专区；在线部分为 Openverse CC0 / 公共领域图片，离线时显示原创 CC0 壁纸。点「设为壁纸」自动下载原图并设置，支持保存到壁纸库；「换一批」切换批次。
- **自动轮播**：5 分钟 / 15 分钟 / 30 分钟 / 1 小时 / 2 小时 / 6 小时 / 每天；来源可选本地壁纸库或在线精选（CC0 免版权）；支持随机顺序、立即换一张。
- **铺满方式**：填充（推荐）/ 适应 / 拉伸 / 居中 / 平铺。
- **图片工具**：上传/拖拽本地图片；画笔涂抹去水印（本地内容识别填充）；AI 高清修复（4K / 2K / 1080P / 放大 2 倍，本地超分 + 锐化 + 色彩增强）；保存 PNG/JPEG/BMP、设为壁纸、对比原图、最多 6 步撤销。全程本地处理不联网。
- **打赏支持（v1.6 新增）**：侧边栏「♥ 打赏支持」或「轮播设置 → 支持作者 → 打赏支持」，弹窗内可分别设置微信 / 支付宝收款码图片（只保存在本机 `%LocalAppData%\QingBi\donate_wechat.png`、`donate_alipay.png`），也可把同名图片放到程序目录随软件分发；打赏全凭自愿，不影响任何功能。
- **检查更新**：侧边栏「↑ 检查更新」或「轮播设置 → 版本与更新 → 检查更新」；优先读取 GitHub Raw 的 `update.json`（GitHub raw / Releases API / jsDelivr 多路回退）；有新版本时在客户端内一键下载、自动校验并覆盖安装，安装完成后自动重启新版。只手动检查，不后台自动更新。
- **深浅主题 / 托盘菜单 / 开机自启**：均保留。

![打赏支持](src/shot_donate.png)

## 源码结构

- `src/MainForm.cs`、`UiControls.cs`、`Theme.cs`、`Wallpaper.cs`、`OnlineCc0.cs`、`DonateForm.cs`、`ImageToolsCore.cs`、`ImageToolsPanel.cs`、`UpdateService.cs`、`Program.cs`、`app.manifest`
- `update.json`：检查更新读取的版本清单（版本号、更新说明、下载地址、安装包大小与 SHA256）
- `versions.json`、`CHANGELOG.md`：版本记录

## 编译

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /optimize+ `
  /out:轻壁.exe /win32icon:app.ico /win32manifest:src\app.manifest `
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll `
  src\Theme.cs src\UiControls.cs src\Wallpaper.cs src\OnlineCc0.cs src\DonateForm.cs src\ImageToolsCore.cs src\ImageToolsPanel.cs src\UpdateService.cs src\MainForm.cs src\Program.cs
```

## 安装与卸载

- 安装：双击 `轻壁-v1.7-安装包.exe`，选择安装位置和选项，点「立即安装」；默认装到 `%LocalAppData%\Programs\QingBi`，不需要管理员权限。
- 卸载：Windows「设置 → 应用 → 已安装的应用」找到「轻壁 · 轻量桌面壁纸」点卸载，或运行安装目录下的 `uninstall.exe`；`图片\轻壁` 壁纸库始终保留。
- 说明：安装包为自研安装向导，未做数字签名，Windows SmartScreen 可能提示「未知发布者」，点「更多信息 → 仍要运行」即可。

## v1.7 下载

- `QingBi-v1.7-Setup.exe`：Windows 安装包（推荐）
- `QingBi-v1.7-Win.zip`：免安装版
- `QingBi-v1.7-Source.zip`：完整源码
- `QingBi-v1.7-Full.zip`：全部资料

## 版本记录

- v1.5：新增检查更新，源码与发布包上线 GitHub。
- v1.6（2026-12-30）：新增打赏支持；移除必应 / 360 壁纸，改为 Openverse CC0 / 公共领域 + 18 张原创 AI CC0 壁纸，启动清理旧缓存。
- v1.7（2026-12-30）：检查更新升级为客户端内一键下载、校验并自动覆盖安装，安装后自动重启新版。