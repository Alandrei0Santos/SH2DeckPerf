"""Native GTK 3 Minimal Wizard UI for SH2DeckPerf v1.0.0 — 1:1 match of the HTML template."""

from __future__ import annotations

import math
import os
import shutil
import subprocess
import threading

import gi

gi.require_version("Gdk", "3.0")
gi.require_version("Gtk", "3.0")
from gi.repository import Gdk, GLib, Gtk, Pango

from installer import backend

CSS = b"""
window, window.sh2-win {
    background-color: #181a20;
    background-image: none;
    color: #f3f4f6;
    font-family: system-ui, "Segoe UI", "Noto Sans", sans-serif;
}
.outer-frame {
    background-color: #181a20;
    background-image: none;
}
headerbar.sh2-header,
headerbar.sh2-header:backdrop {
    background-color: #14161c;
    background-image: none;
    border-bottom: 1px solid #2a2e38;
    box-shadow: none;
    min-height: 44px;
    padding: 0 12px 0 20px;
}
.tb-title {
    color: #f3f4f6;
    font-size: 13px;
    font-weight: 600;
}
.tb-badge {
    background-color: rgba(167, 139, 250, 0.12);
    color: #a78bfa;
    border-radius: 999px;
    padding: 2px 7px;
    font-size: 10.5px;
    font-weight: 700;
}
button.tb-close {
    background-color: transparent;
    background-image: none;
    border: none;
    box-shadow: none;
    border-radius: 7px;
    min-width: 30px;
    min-height: 30px;
    padding: 0;
    color: #9ca3af;
    font-size: 13px;
    font-weight: 600;
}
button.tb-close label {
    color: #9ca3af;
}
button.tb-close:hover {
    background-color: rgba(251, 113, 133, 0.22);
    background-image: none;
}
button.tb-close:hover label {
    color: #fb7185;
}

.wizard {
    background-color: #181a20;
    padding: 20px 28px 22px 28px;
}

.step-bar {
    background-color: #2a2e38;
    min-height: 3px;
    border-radius: 0;
}
.step-bar.active {
    background-color: #a78bfa;
}
.step-bar.done {
    background-color: #34d399;
}
.step-lbl {
    color: #9ca3af;
    font-size: 11.5px;
    font-weight: 400;
    padding-top: 6px;
}
.step-lbl.active {
    color: #f3f4f6;
    font-weight: 600;
}
.step-lbl.done {
    color: #34d399;
    font-weight: 400;
}

.h1 {
    color: #f3f4f6;
    font-size: 22px;
    font-weight: 700;
}
.sub {
    color: #9ca3af;
    font-size: 13.5px;
    font-weight: 400;
}

button.mode-btn {
    background-color: #121318;
    background-image: none;
    border: 1px solid #2a2e38;
    border-radius: 10px;
    box-shadow: none;
    padding: 10px 14px;
    min-height: 0;
    color: #9ca3af;
    font-size: 13.5px;
    font-weight: 600;
}
button.mode-btn label {
    color: #9ca3af;
    font-weight: 600;
}
button.mode-btn.active {
    border-color: #a78bfa;
    background-color: rgba(167, 139, 250, 0.12);
    background-image: none;
}
button.mode-btn.active label {
    color: #f3f4f6;
}
button.mode-btn.uninstall.active {
    border-color: #fb7185;
    background-color: rgba(251, 113, 133, 0.10);
    background-image: none;
}
button.mode-btn.uninstall.active label {
    color: #fb7185;
}

.input-box {
    background-color: #0f1014;
    background-image: none;
    border: 1px solid #2a2e38;
    border-radius: 10px;
    padding: 8px 12px;
}
entry.path-entry {
    background-color: transparent;
    background-image: none;
    border: none;
    box-shadow: none;
    outline: none;
    color: #f3f4f6;
    caret-color: #a78bfa;
    font-family: ui-monospace, monospace;
    font-size: 12.5px;
    min-height: 0;
    padding: 0;
}
entry.path-entry:focus {
    border: none;
    box-shadow: none;
}

.path-status {
    font-size: 12px;
    color: #9ca3af;
}
.path-status.ok {
    color: #34d399;
}
.path-status.err {
    color: #fb7185;
}

.opt-card {
    background-color: transparent;
    background-image: none;
    border: 1px solid #2a2e38;
    border-radius: 10px;
    padding: 9px 14px;
}
.opt-card.on {
    border-color: #a78bfa;
    background-color: rgba(167, 139, 250, 0.12);
}
.opt-card.danger.on {
    border-color: #fb7185;
    background-color: rgba(251, 113, 133, 0.10);
}
.opt-title {
    color: #f3f4f6;
    font-size: 14px;
    font-weight: 700;
}
.opt-desc {
    color: #9ca3af;
    font-size: 12px;
    font-weight: 400;
}

.log-frame {
    background-color: #0f1014;
    border: 1px solid #2a2e38;
    border-radius: 10px;
    min-height: 155px;
}
textview.log-view, textview.log-view text {
    background-color: #0f1014;
    color: #d1d5db;
    font-family: ui-monospace, monospace;
    font-size: 12px;
}

.status-pill {
    background-color: rgba(52, 211, 153, 0.12);
    color: #34d399;
    border-radius: 8px;
    padding: 7px 12px;
    font-size: 12.5px;
    font-weight: 500;
}
.status-pill.err {
    background-color: rgba(251, 113, 133, 0.10);
    color: #fb7185;
}

.code-box {
    background-color: #0f1014;
    border: 1px solid #2a2e38;
    border-radius: 10px;
    padding: 10px 14px;
}
.code-text {
    color: #34d399;
    font-family: ui-monospace, monospace;
    font-size: 12px;
}

.nav {
    border-top: 1px solid #2a2e38;
    padding-top: 16px;
}

button.btn-ghost {
    background-color: #232630;
    background-image: none;
    border: none;
    box-shadow: none;
    border-radius: 9px;
    padding: 10px 20px;
    min-height: 0;
    color: #f3f4f6;
    font-size: 13.5px;
    font-weight: 600;
}
button.btn-ghost label {
    color: #f3f4f6;
    font-weight: 600;
}
button.btn-ghost:hover {
    background-color: #2d313e;
    background-image: none;
}
button.btn-ghost.compact {
    padding: 6px 12px;
    font-size: 13px;
}

button.btn-primary {
    background-color: #a78bfa;
    background-image: none;
    border: none;
    box-shadow: none;
    border-radius: 9px;
    padding: 10px 20px;
    min-height: 0;
    color: #111216;
    font-size: 13.5px;
    font-weight: 600;
}
button.btn-primary label {
    color: #111216;
    font-weight: 600;
}
button.btn-primary:hover {
    background-color: #b79efa;
    background-image: none;
}
button.btn-primary:disabled {
    opacity: 0.45;
}
button.btn-primary.compact {
    padding: 6px 12px;
    font-size: 13px;
}

button.btn-danger {
    background-color: #fb7185;
    background-image: none;
    border: none;
    box-shadow: none;
    border-radius: 9px;
    padding: 10px 20px;
    min-height: 0;
    color: #111216;
    font-size: 13.5px;
    font-weight: 600;
}
button.btn-danger label {
    color: #111216;
    font-weight: 600;
}
button.btn-danger:hover {
    background-color: #fc8b9c;
    background-image: none;
}
button.btn-danger:disabled {
    opacity: 0.45;
}
"""


def _set_cls(widget: Gtk.Widget, cls: str, enabled: bool) -> None:
    ctx = widget.get_style_context()
    if enabled:
        ctx.add_class(cls)
    else:
        ctx.remove_class(cls)


def _rounded_rect(cr, x: float, y: float, w: float, h: float, r: float) -> None:
    r = min(r, w / 2.0, h / 2.0)
    cr.new_sub_path()
    cr.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    cr.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    cr.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    cr.arc(x + r, y + r, r, math.pi, 3 * math.pi / 2)
    cr.close_path()


class OptionCard(Gtk.EventBox):
    """Clickable 1:1 recreation of `<label class="opt">` with Cairo-drawn checkbox."""

    def __init__(self, title: str, desc: str, checked: bool = True, danger: bool = False) -> None:
        super().__init__()
        self.set_visible_window(False)
        self._checked = checked
        self._danger = danger

        self._box = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=12)
        _set_cls(self._box, "opt-card", True)
        if danger:
            _set_cls(self._box, "danger", True)
        self.add(self._box)

        self._chk = Gtk.DrawingArea()
        self._chk.set_size_request(18, 18)
        self._chk.set_valign(Gtk.Align.CENTER)
        self._chk.connect("draw", self._draw_checkbox)
        self._box.pack_start(self._chk, False, False, 0)

        tbox = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=2)
        lbl_t = Gtk.Label(label=title)
        lbl_t.set_xalign(0.0)
        _set_cls(lbl_t, "opt-title", True)
        lbl_d = Gtk.Label()
        lbl_d.set_markup(desc)
        lbl_d.set_xalign(0.0)
        lbl_d.set_line_wrap(True)
        lbl_d.set_max_width_chars(54)
        _set_cls(lbl_d, "opt-desc", True)
        tbox.pack_start(lbl_t, False, False, 0)
        tbox.pack_start(lbl_d, False, False, 0)
        self._box.pack_start(tbox, True, True, 0)

        self.connect("button-press-event", self._on_click)
        self.connect("realize", self._on_realize)
        self._sync_style()

    def _on_realize(self, _w: Gtk.Widget) -> None:
        win = self.get_window()
        if win is not None:
            win.set_cursor(Gdk.Cursor.new_from_name(self.get_display(), "pointer"))

    def _on_click(self, _w: Gtk.Widget, ev: Gdk.EventButton) -> bool:
        if ev.type == Gdk.EventType.BUTTON_PRESS and ev.button == 1:
            self.set_active(not self._checked)
            return True
        return False

    def get_active(self) -> bool:
        return self._checked

    def set_active(self, value: bool) -> None:
        self._checked = bool(value)
        self._sync_style()
        self._chk.queue_draw()

    def _sync_style(self) -> None:
        _set_cls(self._box, "on", self._checked)

    def _draw_checkbox(self, _w: Gtk.DrawingArea, cr) -> bool:
        _rounded_rect(cr, 0.5, 0.5, 17, 17, 4)
        if self._checked:
            if self._danger:
                cr.set_source_rgb(251 / 255, 113 / 255, 133 / 255)
            else:
                cr.set_source_rgb(167 / 255, 139 / 255, 250 / 255)
            cr.fill()
            # Dark checkmark
            cr.set_source_rgb(17 / 255, 18 / 255, 22 / 255)
            cr.set_line_width(2.2)
            cr.set_line_cap(1)   # ROUND
            cr.set_line_join(1)  # ROUND
            cr.move_to(4.6, 9.2)
            cr.line_to(7.8, 12.4)
            cr.line_to(13.4, 5.8)
            cr.stroke()
        else:
            cr.set_source_rgb(18 / 255, 19 / 255, 24 / 255)
            cr.fill_preserve()
            cr.set_source_rgb(75 / 255, 85 / 255, 99 / 255)
            cr.set_line_width(1.2)
            cr.stroke()
        return True


class PillProgressBar(Gtk.DrawingArea):
    """Exact 8px `#262933` pill track with `#a78bfa` rounded fill."""

    def __init__(self) -> None:
        super().__init__()
        self.set_size_request(-1, 8)
        self._fraction = 0.0
        self.connect("draw", self._on_draw)

    def set_fraction(self, frac: float) -> None:
        self._fraction = max(0.0, min(1.0, frac))
        self.queue_draw()

    def _on_draw(self, widget: Gtk.DrawingArea, cr) -> bool:
        w = widget.get_allocated_width()
        h = widget.get_allocated_height()
        _rounded_rect(cr, 0, 0, w, h, h / 2.0)
        cr.set_source_rgb(38 / 255, 41 / 255, 51 / 255)
        cr.fill()
        if self._fraction > 0.0:
            fw = max(h, w * self._fraction)
            _rounded_rect(cr, 0, 0, fw, h, h / 2.0)
            cr.set_source_rgb(167 / 255, 139 / 255, 250 / 255)
            cr.fill()
        return True


class InstallerWindow(Gtk.Window):
    def __init__(self) -> None:
        super().__init__(title="SH2DeckPerf Installer")
        _set_cls(self, "sh2-win", True)
        self.set_resizable(False)
        self.set_default_size(670, 424)
        self.set_position(Gtk.WindowPosition.CENTER)

        self.step = 1
        self.uninstall_mode = False
        self.busy = False
        self.folder_valid = False

        # Native GTK CSD HeaderBar (eliminates KWin duplicate titlebar/X on Wayland)
        header = Gtk.HeaderBar()
        _set_cls(header, "sh2-header", True)
        header.set_show_close_button(False)
        header.set_decoration_layout("")
        header.set_custom_title(Gtk.Box())

        tb_left = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=9)
        tb_left.set_valign(Gtk.Align.CENTER)
        tb_title = Gtk.Label(label="SH2DeckPerf Installer")
        _set_cls(tb_title, "tb-title", True)
        tb_badge = Gtk.Label(label="v1.0.0")
        _set_cls(tb_badge, "tb-badge", True)
        tb_badge.set_valign(Gtk.Align.CENTER)
        tb_left.pack_start(tb_title, False, False, 0)
        tb_left.pack_start(tb_badge, False, False, 0)
        header.pack_start(tb_left)

        btn_close = Gtk.Button(label="✕")
        _set_cls(btn_close, "tb-close", True)
        btn_close.set_valign(Gtk.Align.CENTER)
        btn_close.set_tooltip_text("Close")
        btn_close.connect("clicked", lambda *_: Gtk.main_quit())
        header.pack_end(btn_close)

        self.set_titlebar(header)

        outer = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        _set_cls(outer, "outer-frame", True)
        self.add(outer)

        # Wizard container (holds steps, panes, AND inset nav bar)
        wizard = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        wizard.set_size_request(670, -1)
        _set_cls(wizard, "wizard", True)
        outer.pack_start(wizard, True, True, 0)

        # Step indicator row
        step_grid = Gtk.Grid(column_homogeneous=True, column_spacing=8)
        step_grid.set_margin_bottom(24)
        self.step_bars: list[Gtk.Box] = []
        self.step_lbls: list[Gtk.Label] = []
        for i, name in enumerate(("1. Folder", "2. Options", "3. Apply", "4. Finish")):
            col = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
            bar = Gtk.Box()
            _set_cls(bar, "step-bar", True)
            lbl = Gtk.Label(label=name)
            _set_cls(lbl, "step-lbl", True)
            col.pack_start(bar, False, False, 0)
            col.pack_start(lbl, False, False, 0)
            step_grid.attach(col, i, 0, 1, 1)
            self.step_bars.append(bar)
            self.step_lbls.append(lbl)
        wizard.pack_start(step_grid, False, False, 0)

        self.stack = Gtk.Stack()
        self.stack.set_vhomogeneous(False)
        self.stack.set_hhomogeneous(False)
        self.stack.set_transition_type(Gtk.StackTransitionType.NONE)
        wizard.pack_start(self.stack, True, True, 0)

        # Step 1: Folder
        s1 = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        s1.set_size_request(-1, 245)
        h1 = self._lbl("SH2DeckPerf v1.0.0", "h1")
        h1.set_margin_bottom(6)
        sub1 = self._markup_lbl(
            "Choose install or uninstall, and confirm your <b>Soul Hackers 2</b> folder.",
            "sub",
        )
        sub1.set_margin_bottom(18)
        s1.pack_start(h1, False, False, 0)
        s1.pack_start(sub1, False, False, 0)

        mode_grid = Gtk.Grid(column_homogeneous=True, column_spacing=8)
        mode_grid.set_margin_bottom(16)
        self.btn_mode_install = Gtk.Button(label="Install / Update")
        self.btn_mode_uninstall = Gtk.Button(label="Uninstall & Restore")
        _set_cls(self.btn_mode_install, "mode-btn", True)
        _set_cls(self.btn_mode_install, "active", True)
        _set_cls(self.btn_mode_uninstall, "mode-btn", True)
        _set_cls(self.btn_mode_uninstall, "uninstall", True)
        self.btn_mode_install.connect("clicked", lambda *_: self._set_mode(False))
        self.btn_mode_uninstall.connect("clicked", lambda *_: self._set_mode(True))
        mode_grid.attach(self.btn_mode_install, 0, 0, 1, 1)
        mode_grid.attach(self.btn_mode_uninstall, 1, 0, 1, 1)
        s1.pack_start(mode_grid, False, False, 0)

        input_box = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=8)
        _set_cls(input_box, "input-box", True)
        input_box.set_margin_bottom(10)
        self.entry_dir = Gtk.Entry()
        _set_cls(self.entry_dir, "path-entry", True)
        self.entry_dir.set_placeholder_text("Select your SOUL HACKERS2 folder...")
        self.entry_dir.connect("changed", lambda *_: self._validate_folder())
        btn_browse = Gtk.Button(label="Browse")
        _set_cls(btn_browse, "btn-ghost", True)
        _set_cls(btn_browse, "compact", True)
        btn_browse.connect("clicked", self._on_browse)
        input_box.pack_start(self.entry_dir, True, True, 0)
        input_box.pack_start(btn_browse, False, False, 0)
        s1.pack_start(input_box, False, False, 0)

        self.lbl_folder_status = self._lbl("Detecting Soul Hackers 2…", "path-status", wrap=True)
        s1.pack_start(self.lbl_folder_status, False, False, 0)
        self.stack.add_named(s1, "s1")

        # Step 2: Options (split into separate stack pages so they never sum heights)
        self.box_install_opts = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        h2i = self._lbl("Choose What to Install", "h1")
        h2i.set_margin_bottom(6)
        sub2i = self._lbl(
            "Pick the features you want. Everything runs safely on your own game files with automatic backups.",
            "sub",
            wrap=True,
        )
        sub2i.set_margin_bottom(14)
        self.box_install_opts.pack_start(h2i, False, False, 0)
        self.box_install_opts.pack_start(sub2i, False, False, 0)

        self.opt_core = OptionCard(
            "Performance Mod & Steam Deck Preset",
            "Adds the Steam Deck graphics preset, fixes startup black screens, and smooths movement",
            checked=True,
        )
        self.opt_ui = OptionCard(
            "Sharper Menus & Portraits",
            "Makes text, battle menus, icons, and character art look cleaner on Steam Deck",
            checked=True,
        )
        self.opt_dumpy = OptionCard(
            "Dumpy Ringo / デッカリンゴ",
            "Optional Ringo model tweak you can turn ON or OFF anytime in Gameplay settings",
            checked=True,
        )
        self.opt_launch = OptionCard(
            "Set Up Steam Automatically",
            "Closes Steam for a moment and adds the required Steam Launch Option for you",
            checked=True,
        )
        for card in (self.opt_core, self.opt_ui, self.opt_dumpy, self.opt_launch):
            card.set_margin_bottom(8)
            self.box_install_opts.pack_start(card, False, False, 0)
        self.stack.add_named(self.box_install_opts, "s2_install")

        self.box_uninstall_opts = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        self.box_uninstall_opts.set_size_request(-1, 245)
        h2u = self._lbl("Uninstall & Restore Original Files", "h1")
        h2u.set_margin_bottom(6)
        sub2u = self._lbl(
            "Restores your original game files from backup, removes the mod, and cleans up your Steam launch setting.",
            "sub",
            wrap=True,
        )
        sub2u.set_margin_bottom(18)
        self.opt_remove_bep = OptionCard(
            "Also remove the mod loader (BepInEx)",
            "Leave this unchecked if you use other mods for Soul Hackers 2.",
            checked=False,
            danger=True,
        )
        self.box_uninstall_opts.pack_start(h2u, False, False, 0)
        self.box_uninstall_opts.pack_start(sub2u, False, False, 0)
        self.box_uninstall_opts.pack_start(self.opt_remove_bep, False, False, 0)
        self.stack.add_named(self.box_uninstall_opts, "s2_uninstall")

        # Step 3: Patch
        s3 = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        s3.set_size_request(-1, 245)
        self.lbl_s3_title = self._lbl("Installing SH2DeckPerf…", "h1")
        self.lbl_s3_title.set_margin_bottom(6)
        sub3 = self._lbl("Please keep this window open until it finishes — this may take a minute.", "sub")
        sub3.set_margin_bottom(18)
        self.progress = PillProgressBar()
        self.progress.set_margin_bottom(12)

        log_frame = Gtk.ScrolledWindow()
        _set_cls(log_frame, "log-frame", True)
        log_frame.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.AUTOMATIC)
        self.log_view = Gtk.TextView(editable=False, cursor_visible=False)
        self.log_view.set_wrap_mode(Gtk.WrapMode.WORD_CHAR)
        self.log_view.set_left_margin(14)
        self.log_view.set_right_margin(14)
        self.log_view.set_top_margin(12)
        self.log_view.set_bottom_margin(12)
        _set_cls(self.log_view, "log-view", True)
        self.log_buf = self.log_view.get_buffer()
        log_frame.add(self.log_view)

        s3.pack_start(self.lbl_s3_title, False, False, 0)
        s3.pack_start(sub3, False, False, 0)
        s3.pack_start(self.progress, False, False, 0)
        s3.pack_start(log_frame, True, True, 0)
        self.stack.add_named(s3, "s3")

        # Step 4: Finish (top-aligned in exact index.html order)
        s4 = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=0)
        s4.set_size_request(-1, 245)
        self.lbl_finish_title = self._lbl("You’re All Set!", "h1")
        self.lbl_finish_title.set_margin_bottom(10)

        self.lbl_finish_pill = self._lbl("Completed cleanly.", "status-pill", wrap=True)
        self.lbl_finish_pill.set_margin_bottom(12)

        self.lbl_finish_desc = self._markup_lbl(
            "Launch <b>Soul Hackers 2</b> from Steam. Toggle the <b>Steam Deck</b> preset under Graphics "
            "and <b>Dumpy Ringo</b> under Gameplay.",
            "sub",
        )
        self.lbl_finish_desc.set_margin_bottom(16)

        self.launch_fallback = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=10)
        _set_cls(self.launch_fallback, "code-box", True)
        code_lbl = Gtk.Label(label=backend.LAUNCH_OPT_FULL)
        code_lbl.set_xalign(0.0)
        code_lbl.set_ellipsize(Pango.EllipsizeMode.END)
        _set_cls(code_lbl, "code-text", True)
        btn_copy = Gtk.Button(label="Copy")
        _set_cls(btn_copy, "btn-primary", True)
        _set_cls(btn_copy, "compact", True)
        btn_copy.connect("clicked", self._on_copy)
        self.launch_fallback.pack_start(code_lbl, True, True, 0)
        self.launch_fallback.pack_end(btn_copy, False, False, 0)

        self.log_box = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=10)
        _set_cls(self.log_box, "code-box", True)
        self.lbl_log_path = Gtk.Label(label=backend.get_log_file_path())
        self.lbl_log_path.set_xalign(0.0)
        self.lbl_log_path.set_ellipsize(Pango.EllipsizeMode.START)
        _set_cls(self.lbl_log_path, "opt-desc", True)
        btn_open_log = Gtk.Button(label="Open Log")
        _set_cls(btn_open_log, "btn-ghost", True)
        _set_cls(btn_open_log, "compact", True)
        btn_open_log.connect("clicked", lambda *_: backend.open_log_file())
        self.log_box.pack_start(self.lbl_log_path, True, True, 0)
        self.log_box.pack_end(btn_open_log, False, False, 0)

        s4.pack_start(self.lbl_finish_title, False, False, 0)
        s4.pack_start(self.lbl_finish_pill, False, False, 0)
        s4.pack_start(self.lbl_finish_desc, False, False, 0)
        s4.pack_start(self.launch_fallback, False, False, 0)
        s4.pack_start(self.log_box, False, False, 0)
        self.stack.add_named(s4, "s4")

        # Bottom inset navigation bar
        nav = Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL, spacing=0)
        _set_cls(nav, "nav", True)
        self.btn_back = Gtk.Button(label="Back")
        _set_cls(self.btn_back, "btn-ghost", True)
        self.btn_back.connect("clicked", self._on_back)
        self.btn_next = Gtk.Button(label="Next")
        _set_cls(self.btn_next, "btn-primary", True)
        self.btn_next.connect("clicked", self._on_next)
        nav.pack_start(self.btn_back, False, False, 0)
        nav.pack_end(self.btn_next, False, False, 0)
        wizard.pack_end(nav, False, False, 0)

        detected = backend.detect_game_dir()
        if detected:
            self.entry_dir.set_text(detected)
        self._validate_folder(initial=True)

    @staticmethod
    def _lbl(text: str, cls: str, wrap: bool = False) -> Gtk.Label:
        lbl = Gtk.Label(label=text)
        lbl.set_xalign(0.0)
        if wrap:
            lbl.set_line_wrap(True)
            lbl.set_max_width_chars(62)
        _set_cls(lbl, cls, True)
        return lbl

    @staticmethod
    def _markup_lbl(markup: str, cls: str) -> Gtk.Label:
        lbl = Gtk.Label()
        lbl.set_markup(markup)
        lbl.set_xalign(0.0)
        lbl.set_line_wrap(True)
        lbl.set_max_width_chars(62)
        _set_cls(lbl, cls, True)
        return lbl

    def _on_topbar_press(self, _w: Gtk.Widget, ev: Gdk.EventButton) -> bool:
        if ev.type == Gdk.EventType.BUTTON_PRESS and ev.button == 1:
            self.begin_move_drag(ev.button, int(ev.x_root), int(ev.y_root), ev.time)
            return True
        return False

    def _set_mode(self, uninstall: bool) -> None:
        self.uninstall_mode = uninstall
        _set_cls(self.btn_mode_install, "active", not uninstall)
        _set_cls(self.btn_mode_uninstall, "active", uninstall)
        self._update_step_ui()

    def _validate_folder(self, initial: bool = False) -> None:
        d = self.entry_dir.get_text().strip()
        self.folder_valid = backend.is_valid_game_dir(d)
        _set_cls(self.lbl_folder_status, "ok", False)
        _set_cls(self.lbl_folder_status, "err", False)

        if self.folder_valid:
            inst = backend.is_mod_installed(d)
            if initial and inst:
                self.lbl_folder_status.set_text(
                    "✓ Game found (SH2DeckPerf is already installed — will update)"
                )
            else:
                self.lbl_folder_status.set_text(
                    "✓ Soul Hackers 2 folder found"
                )
            _set_cls(self.lbl_folder_status, "ok", True)
        elif initial and not d:
            self.lbl_folder_status.set_text(
                "Could not find the game automatically. Click Browse to select your SOUL HACKERS2 folder."
            )
        else:
            self.lbl_folder_status.set_text(
                "✗ Please pick the folder containing SOUL HACKERS2.exe."
            )
            _set_cls(self.lbl_folder_status, "err", True)

        if self.step == 1:
            self.btn_next.set_sensitive(self.folder_valid)

    def _on_browse(self, _btn: Gtk.Button) -> None:
        start = self.entry_dir.get_text().strip()
        if not start or not os.path.isdir(start):
            start = os.path.expanduser("~") or "/"

        picked = ""
        kd = shutil.which("kdialog")
        zn = shutil.which("zenity")
        if kd:
            r = subprocess.run(
                [kd, "--title", "Select your SOUL HACKERS2 folder", "--getexistingdirectory", start],
                stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True,
            )
            picked = r.stdout.strip() if r.returncode == 0 else ""
        elif zn:
            r = subprocess.run(
                [zn, "--file-selection", "--directory", "--title=Select your SOUL HACKERS2 folder"],
                stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True,
            )
            picked = r.stdout.strip() if r.returncode == 0 else ""
        else:
            dlg = Gtk.FileChooserNative.new(
                "Select your SOUL HACKERS2 folder", self,
                Gtk.FileChooserAction.SELECT_FOLDER, "Select", "Cancel",
            )
            dlg.set_current_folder(start)
            if dlg.run() == Gtk.ResponseType.ACCEPT:
                picked = dlg.get_filename() or ""
            dlg.destroy()

        if picked:
            self.entry_dir.set_text(picked)

    def _update_step_ui(self) -> None:
        if self.step == 2:
            self.stack.set_visible_child_name("s2_uninstall" if self.uninstall_mode else "s2_install")
        else:
            self.stack.set_visible_child_name(f"s{self.step}")
        for i in range(4):
            idx = i + 1
            for c in ("active", "done"):
                _set_cls(self.step_bars[i], c, False)
                _set_cls(self.step_lbls[i], c, False)
            if idx < self.step:
                _set_cls(self.step_bars[i], "done", True)
                _set_cls(self.step_lbls[i], "done", True)
            elif idx == self.step:
                _set_cls(self.step_bars[i], "active", True)
                _set_cls(self.step_lbls[i], "active", True)

        self.btn_back.set_visible(self.step == 2)
        self.btn_next.set_visible(True)

        _set_cls(self.btn_next, "btn-danger", False)
        _set_cls(self.btn_next, "btn-primary", True)

        if self.step == 1:
            self.btn_next.set_label("Next")
            self.btn_next.set_sensitive(self.folder_valid)
        elif self.step == 2:
            self.btn_next.set_label("Uninstall" if self.uninstall_mode else "Install")
            if self.uninstall_mode:
                _set_cls(self.btn_next, "btn-primary", False)
                _set_cls(self.btn_next, "btn-danger", True)
            self.btn_next.set_sensitive(True)
        elif self.step == 3:
            self.lbl_s3_title.set_text(
                "Restoring Original Files…" if self.uninstall_mode else "Installing SH2DeckPerf…"
            )
            self.btn_next.set_label("Next")
            self.btn_next.set_sensitive(False)
        elif self.step == 4:
            self.btn_next.set_label("Close")
            self.btn_next.set_sensitive(True)

        self.resize(670, 1)

    def _on_back(self, _btn: Gtk.Button) -> None:
        if not self.busy and self.step > 1:
            self.step -= 1
            self._update_step_ui()

    def _on_next(self, _btn: Gtk.Button) -> None:
        if self.busy:
            return
        if self.step == 1:
            if not self.folder_valid:
                return
            self.step = 2
            self._update_step_ui()
        elif self.step == 2:
            self.step = 3
            self._update_step_ui()
            self._start_op()
        elif self.step == 4:
            Gtk.main_quit()

    def _on_copy(self, btn: Gtk.Button) -> None:
        cb = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
        cb.set_text(backend.LAUNCH_OPT_FULL, -1)
        btn.set_label("Copied!")

    def _emit_ui(self, msg: str, pct: int) -> None:
        def _apply() -> bool:
            if pct >= 0:
                self.progress.set_fraction(pct / 100.0)
            end = self.log_buf.get_end_iter()
            self.log_buf.insert(end, msg + "\n")
            end = self.log_buf.get_end_iter()
            self.log_view.scroll_to_iter(end, 0.0, False, 0.0, 1.0)
            return False

        GLib.idle_add(_apply)

    def _start_op(self) -> None:
        self.busy = True
        self.log_buf.set_text("")
        self.progress.set_fraction(0.0)

        game_dir = self.entry_dir.get_text().strip()
        is_uninst = self.uninstall_mode
        core = self.opt_core.get_active()
        ui = self.opt_ui.get_active()
        dumpy = self.opt_dumpy.get_active()
        launch_opt = self.opt_launch.get_active()
        rem_bep = self.opt_remove_bep.get_active()

        def worker() -> None:
            try:
                if is_uninst:
                    status = backend.run_uninstall(game_dir, rem_bep, self._emit_ui)
                else:
                    status = backend.run_install(game_dir, core, ui, dumpy, launch_opt, self._emit_ui)
                ok, text = True, status
            except Exception as exc:
                ok, text = False, str(exc)

            def _done() -> bool:
                self.busy = False
                _set_cls(self.lbl_finish_pill, "err", not ok)
                if not ok:
                    self.lbl_finish_title.set_text("Something Went Wrong")
                    self.lbl_finish_pill.set_text(text)
                    self.lbl_finish_desc.set_text(
                        "Details were saved to the log file below. You can open it to see what happened."
                    )
                    self.lbl_log_path.set_text(backend.get_log_file_path())
                    self.launch_fallback.set_visible(False)
                    self.log_box.set_visible(True)
                elif is_uninst:
                    self.lbl_finish_title.set_text("Original Files Restored")
                    self.lbl_finish_pill.set_text(text)
                    self.lbl_finish_desc.set_text(
                        "Soul Hackers 2 is back to normal. You can safely close this installer."
                    )
                    self.launch_fallback.set_visible(False)
                    self.log_box.set_visible(False)
                else:
                    need_manual_launch_opt = (not launch_opt) or (not text.startswith("✓"))
                    self.lbl_finish_title.set_text("You’re All Set!")
                    self.lbl_finish_pill.set_text(text)
                    if need_manual_launch_opt:
                        self.lbl_finish_desc.set_markup(
                            "Paste the Launch Option below into <b>Soul Hackers 2 → Properties → "
                            "Launch Options</b> in Steam, then launch the game!"
                        )
                    else:
                        self.lbl_finish_desc.set_markup(
                            "Launch <b>Soul Hackers 2</b> from Steam. Pick the <b>Steam Deck</b> preset "
                            "under Graphics and toggle <b>Dumpy Ringo</b> under Gameplay."
                        )
                    self.launch_fallback.set_visible(need_manual_launch_opt)
                    self.log_box.set_visible(False)
                self.step = 4
                self._update_step_ui()
                return False

            GLib.idle_add(_done)

        threading.Thread(target=worker, daemon=True).start()


def launch_gtk_gui() -> None:
    provider = Gtk.CssProvider()
    provider.load_from_data(CSS)
    Gtk.StyleContext.add_provider_for_screen(
        Gdk.Screen.get_default(), provider, Gtk.STYLE_PROVIDER_PRIORITY_USER
    )
    win = InstallerWindow()
    win.connect("destroy", Gtk.main_quit)
    win.show_all()
    win._update_step_ui()
    Gtk.main()
