"""End-to-end checks for the native Windows app (winapp/ -> Freefall.exe).

Builds Freefall.exe with Windows' built-in .NET Framework C# compiler, renders
every window offscreen, and runs a real session against the Python brain.
"""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path

import pytest

pytestmark = pytest.mark.skipif(sys.platform != "win32", reason="Windows-only native app")

ROOT = Path(__file__).resolve().parents[1]
WINAPP = ROOT / "winapp"
EXE = WINAPP / "build" / "Freefall.exe"
CSC = Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe")


@pytest.fixture(scope="module")
def built_exe() -> Path:
    if not CSC.exists():
        pytest.skip(".NET Framework 4.x C# compiler not available")
    proc = subprocess.run(
        ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(WINAPP / "build.ps1")],
        capture_output=True,
        text=True,
        timeout=300,
    )
    assert proc.returncode == 0, proc.stdout + proc.stderr
    assert EXE.exists()
    return EXE


@pytest.mark.parametrize("view", ["popover", "onboarding", "settings", "history"])
@pytest.mark.parametrize("theme", ["light", "dark"])
def test_every_window_builds_and_renders(built_exe: Path, tmp_path: Path, view: str, theme: str) -> None:
    out = tmp_path / f"{view}-{theme}.png"
    proc = subprocess.run([str(built_exe), "--shot", view, str(out), "--theme", theme], timeout=120)
    assert proc.returncode == 0
    assert out.exists() and out.read_bytes()[:8] == b"\x89PNG\r\n\x1a\n"


def test_self_test_runs_a_real_session_against_the_brain(built_exe: Path, tmp_path: Path) -> None:
    if not (ROOT / ".venv" / "Scripts" / "python.exe").exists():
        pytest.skip("Python brain .venv not set up")
    proc = subprocess.run([str(built_exe), "--self-test", str(tmp_path)], timeout=120)
    result = (tmp_path / "selftest-result.txt").read_text(encoding="utf-8")
    assert proc.returncode == 0, result
    assert result.startswith("PASS:"), result
    assert "steps=" in result
