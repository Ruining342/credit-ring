# 余额环

在 Windows 版 Mira 的对话输入框旁查看个人剩余额度。小圆环会跟随窗口移动，打字时焦点留在输入框里。按[官方插件目录规范](https://github.com/mirasim-ai/mira-plugins)开发。

## 使用

1. 在 Mira 右侧的「应用」里打开「个人额度 · 余额环」。
2. 点击「开启浮层」，在 Mira 询问时允许本次本机操作。回到对话，输入框右下角会出现小圆环。
3. 悬停看剩余、已用和总额度，单击刷新，右键关闭。重启 Mira 后可从插件页再次开启，也可直接运行本目录的 pro.mira/CreditRing.exe。不会添加开机启动项。
4. 如果工具栏过窄，请收起侧栏。窗口最小化、切换到其他应用或找不到输入框时，浮层会隐藏。

## 读数

显示 Mira 个人额度，不含空间额度或本机模型账号限额。前台显示时约每 10 秒读取一次，实际变动时间取决于 Mira 更新额度的时间。按 Mira 返回的剩余比例绘图，金额从百分之一额度换算，最多显示四位小数。过期或异常数据用灰色横线表示。

## 本机权限和兼容性

- `host:run` 用于启动随插件提供的 Windows 程序。浮层通过 Windows 辅助功能接口定位输入框和按钮，并读取相邻一个像素的亮度来匹配深浅主题。
- `host:service` 用于让插件页面通过本机服务读取个人额度、开启或关闭浮层。Mira 可能会要求你确认开关操作。

本机程序只调用 Mira 命令行的 `getRelay` 和 `contribGet`。详情页会核对账号标识。浮层显示本机账号的额度，能看到屏幕的人也能看到余额，请仅在个人电脑上使用。插件不读取聊天正文，不保存账号信息或余额，不向外部服务发送数据。

优先使用 MIRASIM_HOST_PORT，未设置时连接本机的 4970 端口。Mira 改动输入框结构或桌面端口后可能需要调整。更新或卸载前请右键关闭浮层并在 Mira 暂停该插件，避免 Windows 占用程序文件。

## 源码和测试

仓库内附 `pro.mira/CreditRing.exe` 及其源码 `src/CreditRing.cs`。如需自行构建，请在安装 .NET Framework 4.8 的电脑上，用 Windows PowerShell 从仓库根目录运行以下命令。

```powershell
.\build.ps1
.\tests\check.ps1
& "$HOME\.mirasim\bin\mirasim-publish.exe" plugin check .
```
