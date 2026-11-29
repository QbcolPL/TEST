from pathlib import Path
import subprocess, sys
root=Path(__file__).resolve().parents[1]
# Testy aplikacji Android (apps/android-hub) uruchamia Gradle: ./gradlew testDebugUnitTest.
checks=[
    [sys.executable, str(root/'tests/source_gate.py')],
    [sys.executable, str(root/'tests/builder_startup_contract.py')],
]
for cmd in checks:
    r=subprocess.run(cmd,cwd=root)
    if r.returncode: raise SystemExit(r.returncode)
print('FULL STATIC GATE: PASS')
