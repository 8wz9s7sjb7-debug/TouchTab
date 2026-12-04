# TouchTab

**中文** | [English](README.en.md)

把 Windows 精确式触控板（Precision Touchpad）变成**原生触摸输入**的小工具：开启后触控板不再移动鼠标，而是向系统注入真实的触摸事件，从而支持需要触摸的多指手势、绘图、平板类应用。

单文件 C# 程序，无需安装、无第三方依赖，只要 .NET Framework 4.x（Windows 自带）。

> 本项目由作者提出需求、反复实测与反馈，全部代码由豆包（Doubao）AI 编写完成。

## 功能

- **平板模式**：把触控板原始触点转成系统原生触摸（`CreateSyntheticPointerDevice` / `InjectSyntheticPointerInput`，失败回退 `InitializeTouchInjection`）
- **全局热键**：默认 `Ctrl+Alt+F9`，切换平板模式；点输入框即可直接录制新组合键
- **活动区域**：宽度 / 高度按百分比裁剪，只取触控板中间一块线性映射到整块屏幕，区域外的部分贴到屏幕边缘
- **屏蔽其他指针输入**：进入平板模式时吞掉真实鼠标事件，只放过自己注入的触摸
- **触控小白点**：显示触点落点，可选全屏时自动隐藏
- **测试死区**：只画点不注入，用于标定活动区域；测试期间屏蔽鼠标，方向键调宽高，`ESC` 退出
- **托盘常驻**：关闭窗口缩到托盘，热键照常工作

## 编译

需要 Windows 自带的 .NET Framework 4 编译器，不需要 Visual Studio：

```bat
build.cmd
```

等价的完整命令：

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /platform:x64 ^
  /optimize+ /nowarn:0169,0414 /codepage:65001 /win32manifest:app.manifest ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:TouchTab.exe TouchTab.cs
```

`app.manifest` 必须保留：它声明了管理员权限（注入触摸、装底层钩子需要），并声明 DPI 感知（否则 150% 缩放下界面会被拉伸发糊）。

## 使用

1. 双击 `TouchTab.exe`（会请求管理员权限）
2. 点「开启平板模式」或按热键
3. 想调映射点「设置…」：选目标显示器、调活动区域百分比
4. 调完用「测试死区」验证落点，`ESC` 退出测试

配置文件 `TouchTab.ini` 与 exe 同目录，首次运行自动生成：

| 键 | 说明 |
| --- | --- |
| `Hotkey` | 切换平板模式的组合键，如 `Ctrl+Alt+F9` |
| `BlockOthers` | 进入时是否屏蔽其他指针输入 |
| `ScreenIndex` | 映射到第几个显示器（0 起） |
| `AreaWidth` / `AreaHeight` | 活动区域百分比，20~100，可小数 |
| `ShowDots` | 平板模式下是否显示触控小白点 |
| `HideDotsFullscreen` | 全屏时是否隐藏小白点 |

## 原理

1. `RegisterRawInputDevices` + `RIDEV_INPUTSINK` 收 Precision Touchpad（Usage Page `0x0D` / Usage `0x05`）的 HID 原始报文
2. 按 PTP 报文布局解析每个链接集合的标志字节与 X/Y：标志字节低两位是 `in range` / `contact`，据此判抬手，而不是靠超时猜
3. 归一化后按活动区域裁剪、映射到目标屏幕像素
4. 用 Synthetic Pointer API 注入触摸

## 已知限制

- 只有走触摸消息路径的程序才响应（资源管理器、浏览器、绘图软件等）；**多数游戏不读触摸输入**，平板模式对它们无效
- 需要管理员权限
- 注入的是触摸，不是笔，压感/倾斜不提供

## 许可

MIT