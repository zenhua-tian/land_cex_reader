#!/usr/bin/env python3
"""批量读取蓝电 .cex 文件关键数据并汇总（默认只打印到控制台，不导出数据）。

用法:
    python batch_summary.py <文件或目录> [更多路径...] [--save 汇总.csv]

目录会递归搜索 *.cex。--save 仅在用户明确要求导出汇总结果时使用。

land_cex_reader 包的定位顺序：
1. 已 pip install（含 pip install -e <仓库根目录>）→ 直接可用；
2. 环境变量 LAND_CEX_READER_HOME 指向仓库根目录；
3. 本脚本位于仓库内 skills/land-cex-reader/scripts/ 时，自动定位仓库根目录。
"""
from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path


def _ensure_package() -> None:
    try:
        import land_cex_reader  # noqa: F401
        return
    except ImportError:
        pass
    candidates = []
    home = os.environ.get("LAND_CEX_READER_HOME")
    if home:
        candidates.append(Path(home) / "src")
    # 仓库内布局：<repo>/skills/land-cex-reader/scripts/batch_summary.py
    candidates.append(Path(__file__).resolve().parents[3] / "src")
    for src in candidates:
        if (src / "land_cex_reader").is_dir():
            sys.path.insert(0, str(src))
            return
    sys.exit(
        "找不到 land_cex_reader 包：请先 pip install -e <仓库根目录>，"
        "或设置环境变量 LAND_CEX_READER_HOME 指向仓库根目录"
    )


_ensure_package()

import pandas as pd
from land_cex_reader import read_cex


def find_cex(paths: list[str]) -> list[Path]:
    files: list[Path] = []
    for raw in paths:
        p = Path(raw)
        if p.is_dir():
            files.extend(sorted(p.rglob("*.cex")))
        elif p.is_file():
            files.append(p)
        else:
            print(f"[跳过] 不存在: {p}", file=sys.stderr)
    return files


def col(df: pd.DataFrame, prefix: str) -> str | None:
    """按英文前缀匹配双语列名（如 'SpeCapD' 命中 'SpeCapD(放电比容量)'）。"""
    for c in df.columns:
        if c == prefix or c.startswith(prefix + "("):
            return c
    return None


def series(df: pd.DataFrame, prefix: str) -> pd.Series:
    c = col(df, prefix)
    if c is None:
        return pd.Series(dtype=float)
    return pd.to_numeric(df[c], errors="coerce")


def summarize_one(path: Path) -> dict:
    row: dict = {"文件": path.name}
    try:
        df = read_cex(path, level="cycle")
        end_v = series(df, "EndVoltD_V")
        per_d = series(df, "PeriodD_s")
        # 优先比容量；未设活性物质质量时 SpeCap 全为 0，退回绝对容量
        spec_d_all = series(df, "SpeCapD")
        if (spec_d_all > 0).any():
            cap_c, cap_d, unit = series(df, "SpeCapC"), spec_d_all, "比容量_mAh/g"
        else:
            cap_c, cap_d, unit = series(df, "CapC"), series(df, "CapD"), "容量_mAh"
        eff = series(df, "Effi_pct")
        valid = df.index[cap_d > 0]
        row["循环数"] = len(df)
        if len(valid):
            # 倍率分段：放电电流密度 = 容量/时长。取占比最高的倍率段（如 1C 长循环段），
            # 保持率只在该段内计算，避免把 0.1C 活化圈等其它倍率混进来
            rate = cap_d.loc[valid] / (per_d.loc[valid] / 3600)
            rate = rate[rate > 0]
            if len(rate) > 2:
                dom = rate.round(-1).mode().iloc[0]
                seg = rate[(rate >= dom * 0.85) & (rate <= dom * 1.15)].index
            else:
                dom, seg = (rate.median() if len(rate) else None), valid
            if dom:
                row["主倍率_mA/g"] = round(dom, 1)
            row["主倍率段圈数"] = len(seg)
            # 段首取前 3 圈中位数：排除换倍率过渡圈（如 0.1C→1C 首圈异常偏低）
            first = cap_d.loc[seg].iloc[:3].median()
            last = cap_d.loc[seg].iloc[-1]
            row[f"段首放电{unit}"] = round(first, 2)
            row[f"段末放电{unit}"] = round(last, 2)
            if pd.notna(first) and first:
                row["保持率_%"] = round(last / first * 100, 2)
            row["首圈效率_%"] = round(eff.loc[valid].iloc[0], 2)
            # 用中位数而非平均：首圈（可能是化成/补电段）效率异常时不被拉偏，且不从统计中删循环
            row["中位效率_%"] = round(eff.loc[valid].median(), 2)
            if len(end_v):
                row["放电截止电压_V"] = round(end_v.loc[valid].median(), 3)
    except Exception as exc:  # 单个文件失败不中断批量
        row["错误"] = str(exc).splitlines()[0][:80]
    return row


def main() -> int:
    ap = argparse.ArgumentParser(description="批量读取蓝电 .cex 关键数据并汇总")
    ap.add_argument("paths", nargs="+", help=".cex 文件或包含 .cex 的目录（递归搜索）")
    ap.add_argument("--save", help="把汇总表保存为 CSV（仅在用户要求导出时使用）")
    args = ap.parse_args()

    files = find_cex(args.paths)
    if not files:
        print("未找到 .cex 文件", file=sys.stderr)
        return 1

    rows = []
    for i, f in enumerate(files, 1):
        print(f"[{i}/{len(files)}] 读取 {f.name} ...", file=sys.stderr)
        rows.append(summarize_one(f))

    table = pd.DataFrame(rows)
    with pd.option_context("display.max_columns", None, "display.width", 250):
        print(table.to_string(index=False))

    if args.save:
        table.to_csv(args.save, index=False, encoding="utf-8-sig")
        print(f"汇总已保存: {args.save}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
