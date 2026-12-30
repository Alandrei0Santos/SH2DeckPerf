"""SH2DeckPerf v1.0.0 cross-platform native installer."""

import sys


def launch_gui() -> None:
    if sys.platform == "win32":
        from installer.ui_tk import launch_tk_gui
        launch_tk_gui()
        return

    try:
        from installer.ui_gtk import launch_gtk_gui
    except (ImportError, ValueError):
        from installer.ui_tk import launch_tk_gui
        launch_tk_gui()
        return

    launch_gtk_gui()
