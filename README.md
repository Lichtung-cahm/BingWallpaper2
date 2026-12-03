# 必应每日壁纸 · BingWallpaper2

BingWallpaper2 是一款 Windows 桌面壁纸工具。它能获取 Bing 每日图片，按设定时间更新桌面壁纸，也能浏览最近 30 天的图片并选一张设为壁纸。

## 下载与运行

1. 在 [GitHub Releases](https://github.com/Lichtung-cahm/BingWallpaper2/releases/latest) 下载 Windows ZIP。
2. 将整个压缩包解压到一个文件夹，双击 `必应每日壁纸.exe`。请保留同目录的 DLL 和 `Assets` 文件夹。
3. 在主界面点「设为壁纸」应用当天的图片。顶部「相册」可按日期查看最近 30 天的图片，选中后也能设为壁纸。

`AutoRunning.exe` 是开机换图的辅助程序，运行时会设置一次壁纸。日常使用请打开 `必应每日壁纸.exe`。运行需要 Windows 和 .NET Framework 4.7.2 或更高版本。

## 自动更换壁纸

| 设置项 | 行为 |
| --- | --- |
| 开机自动启动（主程序） | 登录 Windows 后启动主程序。保持程序在后台运行，即可按设定时间换图。 |
| 开机自动设置壁纸 | 登录 Windows 后更换一次壁纸。 |
| 点击关闭按钮最小化至托盘 | 点击窗口关闭按钮后将程序留在后台。可从托盘图标重新打开主界面。 |

开机选项默认关闭，按当前 Windows 用户配置。后台运行时，如果休眠错过设定时间，程序会在恢复后尝试更新。

## 固定、暂停和撤销

- 在相册里勾选「固定这张壁纸」再点击「设为壁纸」，即可保留选中的图片。主界面的「更多」和托盘菜单可固定当前桌面或解除固定。
- 从托盘菜单可以暂停或恢复自动换图。暂停和固定分别保存，两项都解除后才会恢复定时和开机换图。手动换图可随时使用。
- 「撤销上一次换图」可恢复最近一次换图前保存的图片。托盘菜单也会显示上次成功换图的时间。

## 图片与设置

- 主界面可调整图片分辨率和壁纸显示方式。「更多」提供近期图片批量下载和打开图片目录。
- 默认图片目录是 `%LOCALAPPDATA%\BingWallpaper2\Image`，可以在设置中更改。
- 相册使用 Bing 中国版的近期记录，并通过 [Bing Wallpaper Archive](https://github.com/npanuhin/Bing-Wallpaper-Archive) 补齐较早日期。图片从 Bing 加载，预览会显示已提供的图片署名。

## 从源码构建

在 Windows 上安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，然后在仓库根目录执行以下命令。

```powershell
dotnet build BingWallpaper2/BingWallpaper2.sln --configuration Release
dotnet test BingWallpaper2/BingWallpaper2.sln --configuration Release --no-build
```

输出目录为 `BingWallpaper2/Release/`。源码以 [AGPL-3.0](LICENSE) 发布。
