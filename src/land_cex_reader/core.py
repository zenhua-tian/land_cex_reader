"""核心逻辑：调用 32 位桥接程序 LandCexBridge.exe 导出 .cex 数据。

桥接程序与 LANDCex.dll 必须位于同一目录（默认 <项目根>/bin）。
桥接程序会把 DLL 内部会崩溃的列（如 SysTime 文本时间列）自动禁用，
对应列在 CSV 中保留为空列。
"""
from __future__ import annotations

import subprocess
import tempfile
from pathlib import Path

import pandas as pd

PROJECT_ROOT = Path(__file__).resolve().parents[2]
BIN_DIR = PROJECT_ROOT / "bin"
BRIDGE_EXE = BIN_DIR / "LandCexBridge.exe"

LEVELS = ("rec", "step", "cycle")


class BridgeError(RuntimeError):
    """桥接程序执行失败。"""


def _check_bridge() -> None:
    if not BRIDGE_EXE.exists():
        raise BridgeError(f"找不到桥接程序: {BRIDGE_EXE}，请先编译 bridge/LandCexBridge.cs")
    if not (BIN_DIR / "LANDCex.dll").exists():
        raise BridgeError(f"找不到 LANDCex.dll: {BIN_DIR / 'LANDCex.dll'}")


def export_csv(cex_path: str | Path, out_csv: str | Path, level: str = "rec") -> Path:
    """把 .cex 文件指定层级导出为 CSV，返回 CSV 路径。

    level: "rec"（逐条记录）/ "step"（工步）/ "cycle"（循环）。
    """
    level = level.lower()
    if level not in LEVELS:
        raise ValueError(f"level 必须是 {LEVELS} 之一，收到: {level!r}")
    cex_path = Path(cex_path).resolve()
    if not cex_path.is_file():
        raise FileNotFoundError(cex_path)
    out_csv = Path(out_csv).resolve()
    out_csv.parent.mkdir(parents=True, exist_ok=True)
    _check_bridge()

    proc = subprocess.run(
        [str(BRIDGE_EXE), "dump", str(cex_path), str(out_csv), level],
        cwd=str(BIN_DIR),  # DLL 按 exe 工作目录加载
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    if proc.returncode != 0 or not out_csv.exists():
        raise BridgeError(
            f"桥接导出失败 (exit={proc.returncode})\nstdout: {proc.stdout}\nstderr: {proc.stderr}"
        )
    return out_csv


def read_cex(cex_path: str | Path, level: str = "rec") -> pd.DataFrame:
    """读取 .cex 文件，返回 pandas DataFrame（经临时 CSV 中转）。"""
    with tempfile.TemporaryDirectory(prefix="land_cex_") as tmp:
        csv_path = export_csv(cex_path, Path(tmp) / "dump.csv", level=level)
        return pd.read_csv(csv_path)
