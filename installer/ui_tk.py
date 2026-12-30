"""Tkinter Minimal Wizard UI for SH2DeckPerf v1.0.0 — 1:1 match of the HTML template."""

from __future__ import annotations

import threading
import tkinter as tk
from tkinter import filedialog, ttk

from installer import backend

BG_CARD = "#181a20"
BG_TITLE = "#14161c"
BG_MODE = "#121318"
BG_INPUT = "#0f1014"
BORDER = "#2a2e38"
ACCENT = "#a78bfa"
ACCENT_BG = "#29273a"
GREEN = "#34d399"
GREEN_BG = "#1b2e2c"
DANGER = "#fb7185"
DANGER_BG = "#2e232a"
TEXT = "#f3f4f6"
MUTED = "#9ca3af"
GHOST = "#232630"


class TkInstallerWindow:
    def __init__(self, root: tk.Tk) -> None:
        self.root = root
        self.root.title("SH2DeckPerf Installer")
        self.root.overrideredirect(True)
        self.root.configure(bg=BG_CARD)
        w, h = 670, 468
        sx = (root.winfo_screenwidth() - w) // 2
        sy = (root.winfo_screenheight() - h) // 2
        self.root.geometry(f"{w}x{h}+{sx}+{sy}")

        self.step = 1
        self.uninstall_mode = False
        self.busy = False
        self._drag_x = 0
        self._drag_y = 0

        style = ttk.Style()
        try:
            style.theme_use("clam")
        except tk.TclError:
            pass
        style.configure("SH2.Horizontal.TProgressbar", troughcolor="#262933", background=ACCENT,
                        bordercolor="#262933", lightcolor=ACCENT, darkcolor=ACCENT, thickness=8)

        outer = tk.Frame(root, bg=BG_CARD, highlightbackground=BORDER, highlightthickness=1)
        outer.pack(fill="both", expand=True)

        # Custom draggable titlebar (NO purple dot, v1.0.0 badge, 30x30 ✕ button)
        topbar = tk.Frame(outer, bg=BG_TITLE, height=44)
        topbar.pack(fill="x")
        topbar.pack_propagate(False)
        topbar.bind("<ButtonPress-1>", self._start_drag)
        topbar.bind("<B1-Motion>", self._on_drag)

        tb_left = tk.Frame(topbar, bg=BG_TITLE)
        tb_left.pack(side="left", padx=20)
        tb_left.bind("<ButtonPress-1>", self._start_drag)
        tb_left.bind("<B1-Motion>", self._on_drag)

        lbl_title = tk.Label(tb_left, text="SH2DeckPerf Installer", bg=BG_TITLE, fg=TEXT,
                             font=("Segoe UI", 10, "bold"))
        lbl_title.pack(side="left")
        lbl_title.bind("<ButtonPress-1>", self._start_drag)
        lbl_title.bind("<B1-Motion>", self._on_drag)

        lbl_badge = tk.Label(tb_left, text="v1.0.0", bg=ACCENT_BG, fg=ACCENT,
                             font=("Segoe UI", 8, "bold"), padx=7, pady=1)
        lbl_badge.pack(side="left", padx=(9, 0))

        btn_close = tk.Button(topbar, text="✕", bg=BG_TITLE, fg=MUTED,
                              activebackground=DANGER_BG, activeforeground=DANGER,
                              relief="flat", bd=0, width=3, font=("Segoe UI", 10),
                              command=root.destroy)
        btn_close.pack(side="right", padx=12, pady=7)

        tk.Frame(outer, bg=BORDER, height=1).pack(fill="x")

        # Wizard container (holds steps, panes, AND inset nav bar)
        self.wizard = tk.Frame(outer, bg=BG_CARD, padx=28, pady=20)
        self.wizard.pack(fill="both", expand=True)

        self.steps_row = tk.Frame(self.wizard, bg=BG_CARD)
        self.steps_row.pack(fill="x", pady=(0, 24))
        self.step_bars: list[tk.Frame] = []
        self.step_lbls: list[tk.Label] = []
        for i, name in enumerate(("1. Folder", "2. Options", "3. Apply", "4. Finish")):
            col = tk.Frame(self.steps_row, bg=BG_CARD)
            col.pack(side="left", fill="x", expand=True, padx=(0 if i == 0 else 4, 0 if i == 3 else 4))
            bar = tk.Frame(col, bg=BORDER, height=3)
            bar.pack(fill="x")
            lbl = tk.Label(col, text=name, bg=BG_CARD, fg=MUTED, font=("Segoe UI", 9))
            lbl.pack(pady=(6, 0))
            self.step_bars.append(bar)
            self.step_lbls.append(lbl)

        self.content = tk.Frame(self.wizard, bg=BG_CARD)
        self.content.pack(fill="both", expand=True)

        tk.Frame(self.wizard, bg=BORDER, height=1).pack(fill="x", side="bottom", pady=(0, 16))
        nav = tk.Frame(self.wizard, bg=BG_CARD)
        nav.pack(fill="x", side="bottom")

        self.btn_back = tk.Button(nav, text="Back", bg=GHOST, fg=TEXT, relief="flat", bd=0,
                                  font=("Segoe UI", 10, "bold"), padx=20, pady=8, command=self._on_back)
        self.btn_next = tk.Button(nav, text="Next", bg=ACCENT, fg="#111216", relief="flat", bd=0,
                                  font=("Segoe UI", 10, "bold"), padx=20, pady=8, command=self._on_next)
        self.btn_next.pack(side="right")

        self.dir_var = tk.StringVar(value=backend.detect_game_dir())
        self.core_var = tk.BooleanVar(value=True)
        self.ui_var = tk.BooleanVar(value=True)
        self.dumpy_var = tk.BooleanVar(value=True)
        self.remove_bep_var = tk.BooleanVar(value=False)
        self.finish_ok = True
        self.finish_msg = ""

        self._render_step()

    def _start_drag(self, event: tk.Event) -> None:
        self._drag_x = event.x_root - self.root.winfo_x()
        self._drag_y = event.y_root - self.root.winfo_y()

    def _on_drag(self, event: tk.Event) -> None:
        self.root.geometry(f"+{event.x_root - self._drag_x}+{event.y_root - self._drag_y}")

    def _clear(self) -> None:
        for w in self.content.winfo_children():
            w.destroy()

    def _update_step_dots(self) -> None:
        for i in range(4):
            idx = i + 1
            if idx < self.step:
                self.step_bars[i].configure(bg=GREEN)
                self.step_lbls[i].configure(fg=GREEN, font=("Segoe UI", 9))
            elif idx == self.step:
                self.step_bars[i].configure(bg=ACCENT)
                self.step_lbls[i].configure(fg=TEXT, font=("Segoe UI", 9, "bold"))
            else:
                self.step_bars[i].configure(bg=BORDER)
                self.step_lbls[i].configure(fg=MUTED, font=("Segoe UI", 9))

    def _opt_card(self, parent: tk.Widget, title: str, desc: str, var: tk.BooleanVar, danger: bool = False) -> None:
        active_bg = DANGER_BG if danger else ACCENT_BG
        active_bd = DANGER if danger else ACCENT

        card = tk.Frame(parent, bg=active_bg if var.get() else BG_CARD,
                        highlightbackground=active_bd if var.get() else BORDER,
                        highlightthickness=1, padx=14, pady=11, cursor="hand2")
        card.pack(fill="x", pady=(0, 9))

        cv = tk.Canvas(card, width=18, height=18, bg=card["bg"], highlightthickness=0, cursor="hand2")
        cv.pack(side="left", padx=(0, 12))

        tbox = tk.Frame(card, bg=card["bg"], cursor="hand2")
        tbox.pack(side="left", fill="x", expand=True)
        lt = tk.Label(tbox, text=title, bg=card["bg"], fg=TEXT, font=("Segoe UI", 10, "bold"), anchor="w")
        lt.pack(fill="x")
        ld = tk.Label(tbox, text=desc, bg=card["bg"], fg=MUTED, font=("Segoe UI", 9), anchor="w")
        ld.pack(fill="x")

        def draw() -> None:
            on = var.get()
            bg = active_bg if on else BG_CARD
            bd = active_bd if on else BORDER
            card.configure(bg=bg, highlightbackground=bd)
            cv.configure(bg=bg)
            tbox.configure(bg=bg)
            lt.configure(bg=bg)
            ld.configure(bg=bg)
            cv.delete("all")
            if on:
                cv.create_rectangle(1, 1, 17, 17, fill=active_bd, outline=active_bd)
                cv.create_line(4, 9, 8, 13, 14, 5, fill="#111216", width=2.2)
            else:
                cv.create_rectangle(1, 1, 17, 17, fill=BG_MODE, outline="#4b5563")

        def toggle(_e=None) -> None:
            var.set(not var.get())
            draw()

        for w in (card, cv, tbox, lt, ld):
            w.bind("<Button-1>", toggle)
        draw()

    def _render_step(self) -> None:
        self._clear()
        self._update_step_dots()

        if self.step == 1:
            self.btn_back.pack_forget()
            self.btn_next.configure(text="Next", bg=ACCENT, fg="#111216")
            tk.Label(self.content, text="SH2DeckPerf v1.0.0", bg=BG_CARD, fg=TEXT,
                     font=("Segoe UI", 16, "bold")).pack(anchor="w")
            tk.Label(self.content, text="Choose install or uninstall, and confirm your Soul Hackers 2 folder.",
                     bg=BG_CARD, fg=MUTED, font=("Segoe UI", 10)).pack(anchor="w", pady=(6, 18))

            mf = tk.Frame(self.content, bg=BG_CARD)
            mf.pack(fill="x", pady=(0, 16))
            b1 = tk.Button(mf, text="Install / Update", relief="flat", bd=0, pady=10,
                           font=("Segoe UI", 10, "bold"),
                           bg=ACCENT_BG if not self.uninstall_mode else BG_MODE,
                           fg=TEXT if not self.uninstall_mode else MUTED,
                           highlightbackground=ACCENT if not self.uninstall_mode else BORDER,
                           highlightthickness=1,
                           command=lambda: self._set_mode(False))
            b2 = tk.Button(mf, text="Uninstall & Restore", relief="flat", bd=0, pady=10,
                           font=("Segoe UI", 10, "bold"),
                           bg=DANGER_BG if self.uninstall_mode else BG_MODE,
                           fg=DANGER if self.uninstall_mode else MUTED,
                           highlightbackground=DANGER if self.uninstall_mode else BORDER,
                           highlightthickness=1,
                           command=lambda: self._set_mode(True))
            b1.pack(side="left", fill="x", expand=True, padx=(0, 4))
            b2.pack(side="left", fill="x", expand=True, padx=(4, 0))

            pf = tk.Frame(self.content, bg=BG_INPUT, highlightbackground=BORDER,
                          highlightthickness=1, padx=12, pady=8)
            pf.pack(fill="x", pady=(0, 10))
            ent = tk.Entry(pf, textvariable=self.dir_var, bg=BG_INPUT, fg=TEXT,
                           insertbackground=ACCENT, relief="flat", font=("Consolas", 10))
            ent.pack(side="left", fill="x", expand=True, padx=(0, 8))
            tk.Button(pf, text="Browse", bg=GHOST, fg=TEXT, relief="flat", bd=0,
                      font=("Segoe UI", 9, "bold"), padx=12, pady=5,
                      command=self._on_browse).pack(side="right")

            self.lbl_status = tk.Label(self.content, text="", bg=BG_CARD, font=("Segoe UI", 9))
            self.lbl_status.pack(anchor="w")
            self.dir_var.trace_add("write", lambda *_: self._validate())
            self._validate()
        elif self.step == 2:
            self.btn_back.pack(side="left")
            self.btn_next.configure(text="Uninstall" if self.uninstall_mode else "Install",
                                    bg=DANGER if self.uninstall_mode else ACCENT,
                                    state="normal")
            if self.uninstall_mode:
                tk.Label(self.content, text="Uninstall & Restore Original Files", bg=BG_CARD, fg=TEXT,
                         font=("Segoe UI", 16, "bold")).pack(anchor="w")
                tk.Label(self.content,
                         text="Restores your original game files from backup and removes the mod.",
                         bg=BG_CARD, fg=MUTED, wraplength=600, justify="left",
                         font=("Segoe UI", 10)).pack(anchor="w", pady=(6, 18))
                self._opt_card(
                    self.content,
                    "Also remove the mod loader (BepInEx)",
                    "Leave this unchecked if you use other mods for Soul Hackers 2.",
                    self.remove_bep_var,
                    danger=True,
                )
            else:
                tk.Label(self.content, text="Choose What to Install", bg=BG_CARD, fg=TEXT,
                         font=("Segoe UI", 16, "bold")).pack(anchor="w")
                tk.Label(self.content,
                         text="Pick the features you want. Everything runs safely on your own game files with automatic backups.",
                         bg=BG_CARD, fg=MUTED, wraplength=600, justify="left",
                         font=("Segoe UI", 10)).pack(anchor="w", pady=(6, 18))
                self._opt_card(self.content, "Performance Mod & Steam Deck Preset",
                               "Adds the Steam Deck graphics preset, fixes startup black screens, and smooths movement",
                               self.core_var)
                self._opt_card(self.content, "Sharper Menus & Portraits",
                               "Makes text, battle menus, icons, and character art look cleaner on Steam Deck",
                               self.ui_var)
                self._opt_card(self.content, "Dumpy Ringo / デッカリンゴ",
                               "Optional Ringo model tweak you can turn ON or OFF anytime in Gameplay settings",
                               self.dumpy_var)
        elif self.step == 3:
            self.btn_back.pack_forget()
            self.btn_next.configure(text="Next", state="disabled")
            tk.Label(self.content,
                     text="Restoring Original Files…" if self.uninstall_mode else "Installing SH2DeckPerf…",
                     bg=BG_CARD, fg=TEXT, font=("Segoe UI", 16, "bold")).pack(anchor="w")
            tk.Label(self.content, text="Please keep this window open until it finishes — this may take a minute.",
                     bg=BG_CARD, fg=MUTED, font=("Segoe UI", 10)).pack(anchor="w", pady=(6, 18))
            self.prog = ttk.Progressbar(self.content, maximum=100, value=0,
                                        style="SH2.Horizontal.TProgressbar")
            self.prog.pack(fill="x", pady=(0, 12))
            log_frame = tk.Frame(self.content, bg=BG_INPUT, highlightbackground=BORDER, highlightthickness=1)
            log_frame.pack(fill="both", expand=True)
            self.log = tk.Text(log_frame, bg=BG_INPUT, fg="#d1d5db", relief="flat", bd=0,
                               padx=14, pady=12, font=("Consolas", 9), height=10, state="disabled")
            self.log.pack(fill="both", expand=True)
            self._start_op()
        elif self.step == 4:
            self.btn_back.pack_forget()
            self.btn_next.configure(text="Close", bg=ACCENT, state="normal")
            if not self.finish_ok:
                title = "Something Went Wrong"
                desc = f"Details were saved to: {backend.get_log_file_path()}"
                pill_bg, pill_fg = DANGER_BG, DANGER
            elif self.uninstall_mode:
                title, desc = "Original Files Restored", "Soul Hackers 2 is back to normal. You can safely close this installer."
                pill_bg, pill_fg = GREEN_BG, GREEN
            else:
                title = "You’re All Set!"
                desc = ("Launch Soul Hackers 2 from Steam. Pick the Steam Deck preset under "
                        "Graphics and toggle Dumpy Ringo under Gameplay.")
                pill_bg, pill_fg = GREEN_BG, GREEN

            tk.Label(self.content, text=title, bg=BG_CARD, fg=TEXT,
                     font=("Segoe UI", 16, "bold")).pack(anchor="w", pady=(0, 10))
            tk.Label(self.content, text=self.finish_msg, bg=pill_bg, fg=pill_fg,
                     padx=12, pady=7, anchor="w", wraplength=600, justify="left",
                     font=("Segoe UI", 9)).pack(fill="x", pady=(0, 12))
            tk.Label(self.content, text=desc, bg=BG_CARD, fg=MUTED,
                     wraplength=600, justify="left", font=("Segoe UI", 10)).pack(anchor="w")
            if not self.finish_ok:
                tk.Button(self.content, text="Open Log", bg=GHOST, fg=TEXT, relief="flat", bd=0,
                          font=("Segoe UI", 9, "bold"), padx=14, pady=6,
                          command=backend.open_log_file).pack(anchor="w", pady=(12, 0))

    def _set_mode(self, uninstall: bool) -> None:
        self.uninstall_mode = uninstall
        self._render_step()

    def _validate(self) -> None:
        d = self.dir_var.get().strip()
        valid = backend.is_valid_game_dir(d)
        if valid:
            inst = backend.is_mod_installed(d)
            self.lbl_status.configure(
                text=("✓ Game found (SH2DeckPerf is already installed — will update)"
                      if inst else "✓ Soul Hackers 2 folder found"),
                fg=GREEN,
            )
        elif not d:
            self.lbl_status.configure(
                text="Could not find the game automatically. Click Browse to select your SOUL HACKERS2 folder.",
                fg=MUTED,
            )
        else:
            self.lbl_status.configure(
                text="✗ Please pick the folder containing SOUL HACKERS2.exe.",
                fg=DANGER,
            )
        self.btn_next.configure(state="normal" if valid else "disabled")

    def _on_browse(self) -> None:
        picked = filedialog.askdirectory(title="Select your SOUL HACKERS2 folder")
        if picked:
            self.dir_var.set(picked)

    def _on_back(self) -> None:
        if not self.busy and self.step > 1:
            self.step -= 1
            self._render_step()

    def _on_next(self) -> None:
        if self.busy:
            return
        if self.step == 1 and backend.is_valid_game_dir(self.dir_var.get()):
            self.step = 2
            self._render_step()
        elif self.step == 2:
            self.step = 3
            self._render_step()
        elif self.step == 4:
            self.root.destroy()

    def _emit_ui(self, msg: str, pct: int) -> None:
        def _apply() -> None:
            if pct >= 0:
                self.prog["value"] = max(0, min(100, pct))
            self.log.configure(state="normal")
            self.log.insert("end", msg + "\n")
            self.log.see("end")
            self.log.configure(state="disabled")

        self.root.after(0, _apply)

    def _start_op(self) -> None:
        self.busy = True
        d = self.dir_var.get().strip()
        is_uninst = self.uninstall_mode
        core, ui, dumpy = self.core_var.get(), self.ui_var.get(), self.dumpy_var.get()
        rem_bep = self.remove_bep_var.get()

        def worker() -> None:
            try:
                status = backend.run_uninstall(d, rem_bep, self._emit_ui) if is_uninst else \
                    backend.run_install(d, core, ui, dumpy, False, self._emit_ui)
                ok, text = True, status
            except Exception as exc:
                ok, text = False, str(exc)

            def _done() -> None:
                self.busy = False
                self.finish_ok = ok
                self.finish_msg = text
                self.step = 4
                self._render_step()

            self.root.after(0, _done)

        threading.Thread(target=worker, daemon=True).start()


def launch_tk_gui() -> None:
    root = tk.Tk()
    TkInstallerWindow(root)
    root.mainloop()
