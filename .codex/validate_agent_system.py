"""Совместимый запуск validate_agent_system.py из каталога .codex."""

import runpy
import sys
from pathlib import Path

if __name__ == "__main__":
    tools = Path(__file__).resolve().parents[1] / "tools"
    sys.path.insert(0, str(tools))
    runpy.run_path(str(tools / "validate_agent_system.py"), run_name="__main__")
