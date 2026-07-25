# bin/ — 运行时二进制目录

本目录需要两个文件，**均不在 Git 仓库中**，需自行准备：

| 文件 | 来源 |
|---|---|
| `LANDCex.dll` | 蓝电官方专有 DLL。因授权原因本仓库不提供，请从你本机安装的 LAND 软件目录复制。 |
| `LandCexBridge.exe` | 由 `bridge/LandCexBridge.cs` 编译，编译命令见根目录 README。 |

两者必须同目录，且桥接程序必须编译为 32 位（x86）。
