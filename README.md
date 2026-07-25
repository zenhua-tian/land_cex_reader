# land_cex_reader — 蓝电 LAND .cex 数据读取工具

不依赖 LAND 官方软件 GUI，直接读取蓝电 `.cex` 电池测试数据并导出 CSV / pandas DataFrame。

原理：通过 32 位 C# 桥接程序（`bin/LandCexBridge.exe`）P/Invoke 调用官方 `LANDCex.dll`
（32 位，stdcall），Python 端用 subprocess 调桥接程序完成导出。

## 安装

```bash
git clone <本仓库地址>
cd land_cex_reader
pip install -e .        # 需要 Python >= 3.9 和 pandas
```

也可以不安装，直接设 `PYTHONPATH=src` 使用。

### 准备运行组件（必须，各一次）

1. **复制 `LANDCex.dll`**：该 DLL 是蓝电官方专有组件，本仓库不提供。
   请从你本机安装的 LAND 软件（蓝电电池测试系统）安装目录复制到本仓库 `bin/` 下。
2. **编译桥接程序**（Windows 自带 .NET Framework 编译器，无需额外安装）：

   ```bash
   cd bridge
   /c/Windows/Microsoft.NET/Framework/v4.0.30319/csc.exe -nologo -platform:x86 \
       -out:"..\bin\LandCexBridge.exe" LandCexBridge.cs
   ```

   注意：必须编译为 **x86（32 位）**，且 `LandCexBridge.exe` 与 `LANDCex.dll` 同目录运行。

## 用法

### 命令行

```bash
land-cex-reader <file.cex> --level rec -o out.csv      # pip 安装后
# 或未安装时：
PYTHONPATH=src python -m land_cex_reader <file.cex> --level rec -o out.csv
```

- `--level`：`rec`（逐条记录，默认）/ `step`（工步）/ `cycle`（循环）
- 不指定 `-o` 时输出到 `<文件名>_<level>.csv`

### Python API

```python
from land_cex_reader import read_cex, export_csv

df = read_cex(r"D:\data\sample.cex", level="cycle")   # 直接得到 DataFrame
export_csv(r"D:\data\sample.cex", r"D:\out\rec.csv", level="rec")
```

### 批量汇总多个文件

```bash
python skills/land-cex-reader/scripts/batch_summary.py <文件或目录...>
```

递归搜索 `.cex`，逐文件汇总循环数、主倍率段容量保持率、首圈效率等，结果打印到控制台。

### 桥接程序单独使用

```bash
cd bin
./LandCexBridge.exe dump <file.cex> <out.csv> rec|step|cycle
```

### AI agent skill

`skills/land-cex-reader/` 是给 AI agent（Claude / Codex 等）准备的调用入口，
包含批量汇总脚本与使用约定，配置方法见其中的 `SKILL.md`。

## 目录结构

```
land_cex_reader/
├── bin/
│   ├── LandCexBridge.exe   # 32 位桥接程序（需自行编译，不入库）
│   ├── LANDCex.dll         # 官方 DLL（需自行从 LAND 安装目录复制，不入库）
│   └── README.md
├── bridge/
│   └── LandCexBridge.cs    # 桥接程序源码
├── src/land_cex_reader/    # Python 包（core.py / __main__.py）
├── skills/land-cex-reader/ # AI agent skill（SKILL.md + 批量汇总脚本）
├── column_map.json         # DLL 列 ID → 含义映射表（参考文档）
├── pyproject.toml
└── LICENSE                 # MIT
```

## 数据列说明

CSV 表头为 **中英双语**，格式 `English(中文)`（如 `Voltage_V(电压)`），文件为 UTF-8 with BOM，
Excel 直接打开中文不乱码；pandas 读取时列名即双语全称（如 `df["Voltage_V(电压)"]`）。

无效数据一律导出为空单元格（DLL 哨兵值 -999999 被过滤）。
`SysTime`、`StartTime_s` 等文本时间列会触发 DLL 内部异常，桥接程序探测后自动禁用
（列保留但全空）；时间戳请使用 `SysTimeAsDouble`（Unix 秒）。

### rec 级（逐条记录，列 ID 0x40xx）

| 列 | 含义 | 单位（实测推断） |
|---|---|---|
| Index | 记录序号 | - |
| TestTime_s | 累计测试时间 | s（严格递增） |
| StepTime_s | 工步内时间 | s |
| Current | 电流 | mA（充电为正） |
| Capacity | 容量 | mAh |
| SpeCap | 比容量 | mAh/g |
| SocDod | SOC/DOD | % |
| Voltage_V | 电压 | V |
| Energy | 能量 | mWh |
| SpeEnergy | 比能量 | Wh/kg |
| AuxTemp / AuxVolt | 辅助通道温度/电压 | ℃ / V（无辅助通道为空） |
| SysTimeAsLong / SysTimeAsDouble | 系统时间戳 | Unix 秒 |
| IncubatorTemp | 恒温箱温度 | ℃ |
| Power | 功率 | mW |

### step 级（工步，列 ID 0x20xx）

Index、Mode（工步模式码）、Period_s（工步时长 s）、Capacity、SpeCap、Energy、
Capacitance、SpeEnergy、MedVolt_V（中值电压）、StartVolt_V、EndVolt_V、
ModeAsStr（工步名称文本）、DCIR、StartCurr、EndCurr、MainPara1/2。

### cycle 级（循环，列 ID 0x10xx）

Index（从 0 起，cycle 0 通常为化成段）、CapC/CapD（充/放容量 mAh）、
SpeCapC/SpeCapD（mAh/g）、Effi_pct（库伦效率 %）、EnergyC/EnergyD、
MedVoltC_V/MedVoltD_V、CCCCap/CCCPerc（恒流段容量/占比）、Plat*（平台容量）、
SpeEnergyC/SpeEnergyD（Wh/kg）、EndVoltD_V（放电截止电压）、RetentionD（保持率 %）、
AveDCIR_C/D、PeriodC_s/PeriodD_s（充/放时长 s）。

## 已知注意事项

- 单位以 LAND 导出惯例为准（mA / mAh / mWh），`SpeCap=mAh/g`、`SpeEnergy=Wh/kg`。
- `cycle 0` 不一定是化成段，也可能是正式循环，按需判断（批量汇总默认保留全部循环）。
- cycle 级 `Resistance` 在静置/零电流段可能出现异常大值，使用时过滤。
- 已在两个样品上验证：电压 2.75–4.30 V 合理、时间严格递增、
  循环周期之和与总测试时长一致、与独立解析器电压曲线相关系数 0.978。

## License

本仓库代码以 [MIT](LICENSE) 发布。
注意：`LANDCex.dll` 是蓝电公司的专有组件，不在本仓库授权范围内，请从你合法安装的
LAND 软件中获取，并遵守其自身授权条款。
