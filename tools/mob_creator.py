#!/usr/bin/env python3
"""Open Sanctuary's desktop editor for monster spawn plans."""

import argparse
from collections import Counter
from pathlib import Path
import sys
from tempfile import NamedTemporaryFile

if __package__:
    from .mob_bake import (
        DIFFICULTIES, MAX_LEVEL, PLAYER_COUNTS, MobCatalog, base_mob_label, mob_sheet,
        parse_spawn_chance, pool_chance_summary, write_level_table,
    )
else:
    from mob_bake import (
        DIFFICULTIES, MAX_LEVEL, PLAYER_COUNTS, MobCatalog, base_mob_label, mob_sheet,
        parse_spawn_chance, pool_chance_summary, write_level_table,
    )


def open_editor(catalog):
    import tkinter as tk
    from tkinter import filedialog, messagebox, simpledialog, ttk

    class Editor:
        def __init__(self, root):
            self.root = root
            self.mobs = []
            self.suggested_level = ""
            self.saved_sheet = None
            root.title("Sanctuary Mob Creator")
            root.minsize(900, 600)
            root.protocol("WM_DELETE_WINDOW", self.close)
            style = ttk.Style(root)
            style.configure("Title.TLabel", font=("TkDefaultFont", 17, "bold"))

            main = ttk.Frame(root, padding=20)
            main.pack(fill="both", expand=True)
            main.columnconfigure(1, weight=1)
            main.rowconfigure(0, weight=1)
            form = ttk.Frame(main, width=360)
            form.grid(row=0, column=0, sticky="nsew", padx=(0, 24))
            plan = ttk.Frame(main)
            plan.grid(row=0, column=1, sticky="nsew")
            plan.columnconfigure(0, weight=1)
            plan.rowconfigure(3, weight=1)

            ttk.Label(form, text="Monster", style="Title.TLabel").pack(anchor="w", pady=(0, 12))
            self.name = tk.StringVar()
            self.name_input = ttk.Entry(form, textvariable=self.name)
            self.field(form, "Name", self.name_input)

            labels = Counter(base_mob_label(base) for base in catalog.bases)
            self.base_types = {}
            for base in catalog.bases:
                label = base_mob_label(base)
                if labels[label] > 1:
                    label = f"{label} ({base})"
                self.base_types[label] = base
            self.base_labels = sorted(self.base_types, key=str.casefold)
            self.base = tk.StringVar()
            self.base_input = ttk.Combobox(form, textvariable=self.base, values=self.base_labels, width=38)
            self.field(form, "Base mob", self.base_input)

            self.looks = {"Base mob appearance": None}
            self.looks.update((key.replace("-", " ").title(), key) for key in catalog.appearances)
            self.appearance = tk.StringVar(value="Base mob appearance")
            self.field(form, "Appearance", ttk.Combobox(
                form, textvariable=self.appearance, values=tuple(self.looks), state="readonly",
            ))

            row = ttk.Frame(form)
            row.pack(fill="x")
            difficulty_field = ttk.Frame(row)
            difficulty_field.pack(side="left", fill="x", expand=True, padx=(0, 12))
            level_field = ttk.Frame(row)
            level_field.pack(side="left", padx=(0, 12))
            players_field = ttk.Frame(row)
            players_field.pack(side="left")
            self.difficulty = tk.StringVar(value="Normal")
            self.field(difficulty_field, "Difficulty", ttk.Combobox(
                difficulty_field, textvariable=self.difficulty, values=tuple(DIFFICULTIES),
                state="readonly", width=14,
            ))
            self.level = tk.StringVar()
            self.field(level_field, "Level", ttk.Spinbox(
                level_field, textvariable=self.level, from_=1, to=MAX_LEVEL, width=7,
            ))
            self.players = tk.IntVar(value=1)
            self.field(players_field, "Players", ttk.Combobox(
                players_field, textvariable=self.players, values=PLAYER_COUNTS, state="readonly", width=5,
            ))
            self.spawn_chance = tk.StringVar()
            self.field(form, "Spawn chance (%)", ttk.Entry(form, textvariable=self.spawn_chance, width=8))

            picker = ttk.Menubutton(form, text="Choose abilities")
            menu = tk.Menu(picker, tearoff=False)
            self.ability_choices = {}
            for school, names in sorted(catalog.abilities_by_school.items()):
                submenu = tk.Menu(menu, tearoff=False)
                for index, name in enumerate(sorted(names, key=str.casefold)):
                    selected = tk.BooleanVar()
                    self.ability_choices[name] = selected
                    submenu.add_checkbutton(label=name, variable=selected, command=self.refresh_abilities,
                                            columnbreak=index > 0 and index % 18 == 0)
                menu.add_cascade(label="Weapon specials" if school == "Weapon" else school, menu=submenu)
            picker.configure(menu=menu)
            self.field(form, "Skills / spells", picker)
            self.selected_abilities = tk.StringVar()
            ttk.Label(form, textvariable=self.selected_abilities, wraplength=340).pack(anchor="w")

            self.custom = tk.Text(form, width=35, height=3, wrap="word", undo=True, font="TkDefaultFont")
            self.field(form, "Custom ability", self.custom)
            self.preview = tk.StringVar()
            ttk.Label(form, textvariable=self.preview, wraplength=340).pack(anchor="w", pady=(4, 12))
            self.add_button = ttk.Button(form, text="Add monster", command=self.add_monster)
            self.add_button.pack(anchor="w")

            ttk.Label(plan, text="Spawn plan", style="Title.TLabel").grid(row=0, column=0, sticky="w", pady=(0, 12))
            ttk.Label(plan, text="Sheet title").grid(row=1, column=0, sticky="w", pady=(0, 4))
            self.title = tk.StringVar()
            ttk.Entry(plan, textvariable=self.title).grid(row=2, column=0, sticky="ew", pady=(0, 12))
            listing = ttk.Frame(plan)
            listing.grid(row=3, column=0, sticky="nsew")
            listing.columnconfigure(0, weight=1)
            listing.rowconfigure(0, weight=1)
            self.table = ttk.Treeview(listing, columns=("name", "level", "difficulty", "players", "hp", "chance"),
                                      show="headings", selectmode="browse")
            for key, label, width in (("name", "Monster", 155), ("level", "Level", 52),
                                       ("difficulty", "Difficulty", 96), ("players", "Players", 60),
                                       ("hp", "HP", 75), ("chance", "Chance", 62)):
                self.table.heading(key, text=label)
                self.table.column(key, width=width, stretch=key == "name",
                                  anchor="w" if key in ("name", "difficulty") else "e")
            self.table.grid(row=0, column=0, sticky="nsew")
            scroll = ttk.Scrollbar(listing, command=self.table.yview)
            self.table.configure(yscrollcommand=scroll.set)
            scroll.grid(row=0, column=1, sticky="ns")

            self.pool_total = tk.StringVar()
            self.pool_total_label = ttk.Label(plan, textvariable=self.pool_total)
            self.pool_total_label.grid(row=4, column=0, sticky="w", pady=(8, 0))
            self.pool_total_label.grid_remove()
            bar = ttk.Frame(plan)
            bar.grid(row=5, column=0, sticky="ew", pady=(12, 0))
            self.chance_button = ttk.Button(bar, text="Set chance…", command=self.edit_chance, state="disabled")
            self.chance_button.pack(side="left", padx=(0, 8))
            self.remove_button = ttk.Button(bar, text="Remove selected", command=self.remove_monster, state="disabled")
            self.remove_button.pack(side="left")
            self.save_button = ttk.Button(bar, text="Save Markdown…", command=self.save, state="disabled")
            self.save_button.pack(side="right")
            self.notice = tk.StringVar()
            ttk.Label(plan, textvariable=self.notice, wraplength=410).grid(row=6, column=0, sticky="w", pady=(8, 0))

            self.table.bind("<<TreeviewSelect>>", lambda _: self.update_plan_buttons())
            self.base.trace_add("write", self.base_changed)
            self.difficulty.trace_add("write", self.update_default_level)
            self.level.trace_add("write", self.refresh_preview)
            self.players.trace_add("write", self.refresh_preview)
            self.spawn_chance.trace_add("write", self.refresh_preview)
            self.name.trace_add("write", self.refresh_preview)
            self.title.trace_add("write", lambda *_: self.notice.set(""))
            self.refresh_preview()
            self.name_input.focus_set()

        @staticmethod
        def field(parent, label, widget):
            ttk.Label(parent, text=label).pack(anchor="w", pady=(0, 4))
            widget.pack(fill="x", pady=(0, 10))

        def current_base(self):
            label = self.base.get().strip()
            return self.base_types.get(label, label)

        def base_changed(self, *_):
            label = self.base.get().strip()
            term = label.casefold()
            choices = self.base_labels
            if label not in self.base_types:
                choices = [
                    option for option in choices if term in option.casefold()
                    or term in self.base_types[option].casefold()
                ]
            self.base_input.configure(values=choices)
            self.update_default_level()

        def update_default_level(self, *_):
            profiles = catalog.bases.get(self.current_base(), {})
            suggestion = str(profiles.get(self.difficulty.get(), {}).get("level") or "")
            current = self.level.get().strip()
            if not current or current == self.suggested_level:
                self.level.set(suggestion)
            self.suggested_level = suggestion
            self.refresh_preview()

        def chosen_abilities(self):
            return [name for name, selected in self.ability_choices.items() if selected.get()]

        def refresh_abilities(self):
            names = self.chosen_abilities()
            summary = ", ".join(names[:3])
            if len(names) > 3:
                summary += f" and {len(names) - 3} more"
            self.selected_abilities.set(summary)

        def draft(self, name, abilities=(), custom=""):
            try:
                level = int(self.level.get())
            except ValueError:
                raise ValueError(f"Enter a whole level from 1 to {MAX_LEVEL}") from None
            return catalog.bake(name, self.current_base(), level, self.difficulty.get(), abilities, custom,
                                players=self.players.get(), spawn_chance=self.spawn_chance.get(),
                                appearance=self.looks[self.appearance.get()])

        def refresh_preview(self, *_):
            try:
                draft = self.draft("Preview")
            except ValueError as exc:
                self.preview.set(str(exc) if self.current_base() else "Choose a base mob to preview its stats")
                self.add_button.configure(state="disabled")
                return
            stats = draft["stats"]
            summary = f'{stats["life"]:,} HP · {stats["defense"]:,} defense · {stats["experience"]:,} XP'
            attack = stats["attacks"].get("A1")
            if attack:
                summary += f'\nPrimary damage {attack["minDamage"]}–{attack["maxDamage"]}'
            self.preview.set(summary)
            self.add_button.configure(state="normal" if self.name.get().strip() else "disabled")

        def add_monster(self):
            mob = self.draft(self.name.get(), self.chosen_abilities(), self.custom.get("1.0", "end-1c"))
            self.mobs.append(mob)
            chance = mob.get("spawnChancePercent")
            item = self.table.insert("", "end", values=(
                mob["name"], mob["level"], mob["difficulty"], mob["players"], f'{mob["stats"]["life"]:,}',
                "" if chance is None else f"{chance}%",
            ))
            self.table.see(item)
            self.name.set("")
            self.custom.delete("1.0", "end")
            self.custom.edit_reset()
            for selected in self.ability_choices.values():
                selected.set(False)
            self.refresh_abilities()
            self.notice.set("")
            self.update_pool_total()
            self.update_plan_buttons()
            self.name_input.focus_set()

        def edit_chance(self):
            (item,) = self.table.selection()
            mob = self.mobs[self.table.index(item)]
            value = simpledialog.askstring(
                "Set spawn chance", f'{mob["name"]}\nEnter a whole percentage from 1 to 100, or leave it blank.',
                initialvalue=str(mob.get("spawnChancePercent", "")), parent=self.root,
            )
            if value is None:
                return
            try:
                chance = parse_spawn_chance(value)
            except ValueError as exc:
                messagebox.showerror("Invalid spawn chance", str(exc), parent=self.root)
                return
            if chance is None:
                mob.pop("spawnChancePercent", None)
            else:
                mob["spawnChancePercent"] = chance
            self.table.set(item, "chance", "" if chance is None else f"{chance}%")
            self.notice.set("")
            self.update_pool_total()

        def remove_monster(self):
            (item,) = self.table.selection()
            del self.mobs[self.table.index(item)]
            self.table.delete(item)
            self.notice.set("")
            self.update_pool_total()
            self.update_plan_buttons()

        def update_pool_total(self):
            total = pool_chance_summary(self.mobs)
            self.pool_total.set(total)
            if total:
                self.pool_total_label.grid()
            else:
                self.pool_total_label.grid_remove()

        def update_plan_buttons(self):
            selection_state = "normal" if self.table.selection() else "disabled"
            self.chance_button.configure(state=selection_state)
            self.remove_button.configure(state=selection_state)
            self.save_button.configure(state="normal" if self.mobs else "disabled")

        def draft_pending(self):
            return bool(self.name.get().strip() or self.custom.get("1.0", "end-1c").strip() or self.chosen_abilities())

        def save(self):
            if self.draft_pending() and not messagebox.askokcancel(
                "Monster in the form",
                "This monster is still in the form. Save the monsters already added to the spawn plan?",
                parent=self.root,
            ):
                return
            path = filedialog.asksaveasfilename(
                parent=self.root, title="Save mob sheet", initialfile="mob-sheet.md",
                defaultextension=".md", filetypes=(("Markdown", "*.md"),),
            )
            if not path:
                return
            destination = Path(path)
            sheet = mob_sheet(self.title.get(), self.mobs, catalog.source_commit)
            pending = None
            try:
                with NamedTemporaryFile(mode="w", encoding="utf-8", newline="\n", dir=destination.parent,
                                        delete=False) as output:
                    pending = Path(output.name)
                    output.write(sheet)
                pending.replace(destination)
            except OSError as exc:
                if pending is not None:
                    pending.unlink(missing_ok=True)
                messagebox.showerror("Could not save the mob sheet", str(exc), parent=self.root)
                return
            self.saved_sheet = sheet
            self.notice.set(f"Saved {destination.name}")

        def close(self):
            changed = self.mobs and self.saved_sheet != mob_sheet(self.title.get(), self.mobs, catalog.source_commit)
            if (self.draft_pending() or changed) and not messagebox.askokcancel(
                "Close mob creator", "There are unsaved monsters. Close the editor?", parent=self.root,
            ):
                return
            self.root.destroy()

    try:
        root = tk.Tk()
    except tk.TclError as exc:
        raise OSError(f"Could not open the desktop window ({exc})") from exc
    Editor(root)
    root.mainloop()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--build-level-table", metavar="MONLVL.TXT", type=Path,
                        help="Refresh the editor’s level factors from the pinned Diablo II source")
    args = parser.parse_args()
    try:
        if args.build_level_table:
            write_level_table(args.build_level_table)
        else:
            open_editor(MobCatalog())
    except (ImportError, KeyError, OSError, ValueError) as exc:
        print(f"Mob creator: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
