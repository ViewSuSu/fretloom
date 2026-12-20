"""Launch the debug desktop app detached, optionally on a specific route.

Usage: python scripts/launch_app.py [/route] [state.json path]
"""

import os
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
EXE = Path(os.environ.get("FRETLOOM_EXE", str(ROOT / "Fretloom.Desktop" / "bin" / "Debug" / "net10.0" / "Fretloom.Desktop.exe")))

route = sys.argv[1] if len(sys.argv) > 1 else "/"
env = os.environ.copy()
if len(sys.argv) > 2:
    env["FRETLOOM_STATE_PATH"] = sys.argv[2]
log = ROOT / "scripts" / "app.log"
with open(log, "wb") as out:
    subprocess.Popen(
        [str(EXE), f"--route={route}"],
        cwd=str(ROOT),
        env=env,
        stdout=out,
        stderr=subprocess.STDOUT,
        creationflags=subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP,
    )
time.sleep(2.5)
print(f"launched {route} (log: {log})")
