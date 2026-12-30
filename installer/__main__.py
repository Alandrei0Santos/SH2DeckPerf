"""Entry point for `python3 -m installer` and frozen Windows executables."""

import multiprocessing
import sys

# Disable UnityPyBoost C extension (refcount/heap corruption bug in UnityPy 1.26.x causes SIGSEGV)
sys.modules["UnityPy.UnityPyBoost"] = None


def _cli_emit(msg: str, pct: int) -> None:
    if sys.stdout is not None:
        prefix = f"[{pct}%] " if pct >= 0 else ""
        print(f"{prefix}{msg}", flush=True)


if __name__ == "__main__":
    multiprocessing.freeze_support()

    if len(sys.argv) >= 2 and sys.argv[1] == "--run-patcher":
        from installer import patch_all
        sys.exit(patch_all.main(sys.argv[2:]))

    if len(sys.argv) >= 3 and sys.argv[1] == "--cli-install":
        from installer import backend
        backend.run_install(sys.argv[2], True, True, True, False, _cli_emit)
        sys.exit(0)

    if len(sys.argv) >= 3 and sys.argv[1] == "--cli-uninstall":
        from installer import backend
        backend.run_uninstall(sys.argv[2], False, _cli_emit)
        sys.exit(0)

    from installer import launch_gui
    launch_gui()
