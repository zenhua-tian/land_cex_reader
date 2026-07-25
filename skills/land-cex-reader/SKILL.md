# land-cex-reader — 蓝电 LAND .cex 数据读取 Skill

通过 32 位 C# 桥接程序调用官方 `LANDCex.dll` 读取 .cex 数据，由 Python 封装调用。
本 skill 是调用入口，运行环境为仓库根目录（含 `src/`、`bin/`），下文记作 `<REPO_ROOT>`。

## 首次配置（一次性）

1. 按仓库根 README 完成安装：`pip install -e .`、复制 `LANDCex.dll` 到 `bin/`、编译桥接程序。
2. 把本 skill 目录复制到你的 agent skills 目录。
3. 若未 `pip install`，设置环境变量 `LAND_CEX_READER_HOME` 指向 `<REPO_ROOT>`
   （`scripts/batch_summary.py` 在仓库内原位置运行时无需任何配置）。

## 最重要原则：默认不导出数据

- **用户没有明确要求时，不要把数据落地导出**（不写 CSV、不画图）。
- 读取与汇总一律用 `read_cex()`（内存中返回 DataFrame，临时文件自动清理）。
- 只有用户明确说"导出 / 保存 CSV / 画图"时，才用 `export_csv()` 或 CLI 导出，导出后接论文画图 skill 出图。

## 运行环境

- Python：任意装了 pandas 的 Python ≥ 3.9（推荐在仓库根目录 `pip install -e .`）
- 桥接程序：`<REPO_ROOT>/bin/LandCexBridge.exe`（与 LANDCex.dll 同目录，x86）
- 重新编译桥接（一般不需要）：见 `<REPO_ROOT>/README.md`

## 用法

### 单文件读取（默认方式，不落盘）

已 `pip install` 时直接 import；否则先加路径：

```python
import sys, os
sys.path.insert(0, os.path.join(os.environ["LAND_CEX_READER_HOME"], "src"))
from land_cex_reader import read_cex

df = read_cex(r"D:\data\sample.cex", level="cycle")   # rec / step / cycle
```

### 批量汇总（给用户大批 .cex 文件时的标准动作）

```bash
python <本skill目录>/scripts/batch_summary.py <文件或目录...>
```

- 目录会递归搜索所有 `.cex`；逐文件读 cycle 级。保持率**只按主倍率段计算**：
  按放电电流密度（容量/时长）聚类，取占比最高的倍率段（如 1C 长循环段），
  段首取该段前 3 圈中位数（排除换倍率过渡圈），段末取该段最后一圈。
- 汇总列：循环数、主倍率、主倍率段圈数、段首/段末放电容量、保持率、首圈效率、
  中位效率（比均值抗首圈异常）、放电截止电压。
- 优先报告比容量（mAh/g）；文件未设活性物质质量时 SpeCap 全为 0，自动回退为绝对容量（mAh），
  列名随之变为 `首圈放电容量_mAh` 等。
- 结果**打印到控制台**，直接在回复里给用户整理成表；不要主动 `--save` 存文件。

### 导出 CSV（仅用户明确要求时）

```python
from land_cex_reader import export_csv
export_csv(r"D:\data\sample.cex", r"D:\out\sample_cycle.csv", level="cycle")
```

或 CLI（pip 安装后）：`land-cex-reader <file.cex> --level cycle -o out.csv`

## 数据层级与关键列（CSV/DataFrame 表头为中英双语 `English(中文)`）

| 层级 | 粒度 | 关键列 |
| --- | --- | --- |
| rec | 逐条记录 | `TestTime_s(测试时间)`、`Current(电流)`、`Voltage_V(电压)`、`SpeCap(比容量)` |
| step | 工步 | `Mode(模式)`、`ModeAsStr(工步名称)`、`StartVolt_V(起始电压)`、`EndVolt_V(截止电压)` |
| cycle | 循环 | `SpeCapC(充电比容量)`、`SpeCapD(放电比容量)`、`Effi_pct(库伦效率)`、`RetentionD(容量保持率)`、`EndVoltD_V(放电截止电压)` |

## 注意事项

- 单位按 LAND 惯例：mA / mAh / mWh；比容量 mAh/g，比能量 Wh/kg，时间 s。
- cycle 级 Index 0 **不一定是化成段**（也可能是正式循环），批量汇总默认保留全部循环，
  只剔除容量为 0 的不完整循环；用户明确要求剔除化成才按 Index 过滤。
- 无效数据是空单元格；`SysTime(系统时间)`、`StartTime_s(开始时间)` 两列因 DLL 缺陷恒为空，
  时间戳用 `SysTimeAsDouble(系统时间戳)`（Unix 秒）。
- 完整列说明见 `<REPO_ROOT>/README.md`。
- 已在 sample_034_1（551 循环）与 s8303-0W-1111_016_7（271 循环）两个样品上验证，
  与独立解析器电压曲线相关系数 0.978。
