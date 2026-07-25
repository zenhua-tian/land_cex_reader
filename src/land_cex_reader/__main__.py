"""命令行入口：

    python -m land_cex_reader <file.cex> [--level rec|step|cycle] [-o out.csv]

不指定 -o 时输出到 <file 同目录>/<文件名>_<level>.csv。
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

from .core import LEVELS, BridgeError, export_csv


def main(argv: list[str] | None = None) -> int:
    # Windows 中文控制台默认 GBK，保证中文报错不乱码
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")
        except Exception:
            pass
    parser = argparse.ArgumentParser(
        prog="land_cex_reader",
        description="读取蓝电 LAND .cex 电池测试数据并导出 CSV（不依赖官方软件）",
    )
    parser.add_argument("cex", help=".cex 数据文件路径")
    parser.add_argument("--level", choices=LEVELS, default="rec", help="导出层级（默认 rec）")
    parser.add_argument("-o", "--out", help="输出 CSV 路径（默认 <文件名>_<level>.csv）")
    args = parser.parse_args(argv)

    cex = Path(args.cex)
    out = Path(args.out) if args.out else cex.with_name(f"{cex.stem}_{args.level}.csv")
    try:
        csv_path = export_csv(cex, out, level=args.level)
    except (BridgeError, FileNotFoundError, ValueError) as exc:
        print(f"错误: {exc}", file=sys.stderr)
        return 1
    print(f"已导出: {csv_path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
