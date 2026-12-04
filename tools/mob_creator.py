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
        level_span, number_span, pool_chance_summary, stat_span, write_level_table,
    )
else:
    from mob_bake import (
        DIFFICULTIES, MAX_LEVEL, PLAYER_COUNTS, MobCatalog, base_mob_label, mob_sheet,
        level_span, number_span, pool_chance_summary, stat_span, write_level_table,
    )


def open_editor(catalog):
    import tkinter as tk
    from tkinter import filedialog, messagebox, ttk

    class Editor:
        def __init__(self, root):
            self.root = root
            self.mobs = []
            self.suggested_level = ""
            self.saved_sheet = None
            self.picker = None
            self.picker_anchor = None
            self.picker_rows = None
            self.editing_item = None
            self.new_draft = None
            self.edit_start = None
            root.title("Sanctuary Mob Creator")
            root.minsize(900, 600)
            root.protocol("WM_DELETE_WINDOW", self.close)
            style = ttk.Style(root)
            style.configure("Title.TLabel", font=("TkDefaultFont", 17, "bold"))
            style.configure("AbilitySchool.TLabel", font=("TkDefaultFont", 10, "bold"))

            main = ttk.Frame(root, padding=(20, 12))
            main.pack(fill="both", expand=True)
            main.columnconfigure(1, weight=1)
            main.rowconfigure(0, weight=1)
            form = ttk.Frame(main, width=360)
            form.grid(row=0, column=0, sticky="nsew", padx=(0, 24))
            plan = ttk.Frame(main)
            plan.grid(row=0, column=1, sticky="nsew")
            plan.columnconfigure(0, weight=1)
            plan.rowconfigure(3, weight=1)

            form_actions = ttk.Frame(form)
            form_actions.pack(side="bottom", anchor="w", pady=(6, 0))
            self.add_button = ttk.Button(form_actions, text="Add monster", command=self.commit_monster)
            self.add_button.pack(side="left", padx=(0, 8))
            self.cancel_edit_button = ttk.Button(form_actions, text="Cancel", command=self.finish_edit)

            self.form_title = ttk.Label(form, text="Monster", style="Title.TLabel")
            self.form_title.pack(anchor="w", pady=(0, 8))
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
            self.base_names = {base: label for label, base in self.base_types.items()}
            self.base_field = ttk.Frame(form)
            self.base_input = ttk.Entry(self.base_field, textvariable=self.base, width=38)
            self.base_input.pack(side="left", fill="x", expand=True)
            ttk.Button(self.base_field, text="▾", width=3, command=self.pick_base).pack(side="right")
            self.base_input.bind("<Down>", self.pick_base)
            self.base_input.bind("<Return>", self.accept_base)
            self.base_input.bind("<Escape>", self.dismiss_base)
            self.base_input.bind("<Tab>", self.dismiss_base)
            self.field(form, "Base mob", self.base_field)

            self.looks = {"Base mob appearance": None}
            self.looks.update((key.replace("-", " ").title(), key) for key in catalog.appearances)
            self.appearance = tk.StringVar(value="Base mob appearance")
            self.field(form, "Appearance", self.selector(form, self.appearance, tuple(self.looks)))

            row = ttk.Frame(form)
            row.pack(fill="x")
            difficulty_field = ttk.Frame(row)
            difficulty_field.pack(side="left", fill="x", expand=True, padx=(0, 12))
            level_field = ttk.Frame(row)
            level_field.pack(side="left", padx=(0, 12))
            maximum_field = ttk.Frame(row)
            maximum_field.pack(side="left", padx=(0, 12))
            players_field = ttk.Frame(row)
            players_field.pack(side="left")
            self.difficulty = tk.StringVar(value="Normal")
            self.field(difficulty_field, "Difficulty", self.selector(difficulty_field, self.difficulty, tuple(DIFFICULTIES), width=11))
            self.level = tk.StringVar()
            self.field(level_field, "Min level", ttk.Spinbox(
                level_field, textvariable=self.level, from_=1, to=MAX_LEVEL, width=5,
            ))
            self.maximum_level = tk.StringVar()
            self.field(maximum_field, "Max level", ttk.Spinbox(
                maximum_field, textvariable=self.maximum_level, from_=1, to=MAX_LEVEL, width=5,
            ))
            self.players = tk.IntVar(value=1)
            self.field(players_field, "Players", self.selector(players_field, self.players, PLAYER_COUNTS, width=5))
            self.spawn_chance = tk.StringVar()
            self.field(form, "Spawn chance (%)", ttk.Entry(form, textvariable=self.spawn_chance, width=8))

            self.ability_rows = [(school, name) for school, names in sorted(catalog.abilities_by_school.items())
                                 for name in sorted(names, key=str.casefold)]
            self.ability_choices = set()
            self.ability_button = ttk.Button(form, text="Choose abilities ▾", command=self.pick_abilities)
            self.field(form, "Skills / spells", self.ability_button)
            self.selected_abilities = tk.StringVar()
            ttk.Label(form, textvariable=self.selected_abilities, wraplength=340).pack(anchor="w")

            self.notes = tk.Text(form, width=35, height=3, wrap="word", undo=True, font="TkDefaultFont")
            self.field(form, "Notes", self.notes)
            self.preview = tk.StringVar()
            ttk.Label(form, textvariable=self.preview, wraplength=340).pack(anchor="w", pady=(2, 0))

            self.form_fields = {
                "name": self.name, "baseMob": self.base, "appearance": self.appearance,
                "difficulty": self.difficulty, "level": self.level, "maximumLevel": self.maximum_level,
                "players": self.players, "spawnChancePercent": self.spawn_chance,
            }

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
            for key, label, width in (("name", "Monster", 133), ("level", "Level", 61),
                                       ("difficulty", "Difficulty", 96), ("players", "Players", 60),
                                       ("hp", "HP", 104), ("chance", "Chance", 62)):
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
            self.edit_button = ttk.Button(bar, text="Edit", command=self.edit_monster, state="disabled")
            self.edit_button.pack(side="left", padx=(0, 8))
            self.remove_button = ttk.Button(bar, text="Remove selected", command=self.remove_monster, state="disabled")
            self.remove_button.pack(side="left")
            self.save_button = ttk.Button(bar, text="Save Markdown…", command=self.save, state="disabled")
            self.save_button.pack(side="right")
            self.notice = tk.StringVar()
            ttk.Label(plan, textvariable=self.notice, wraplength=410).grid(row=6, column=0, sticky="w", pady=(8, 0))

            self.table.bind("<<TreeviewSelect>>", lambda _: self.update_plan_buttons())
            root.bind("<Button-1>", self.dismiss_outside, add=True)
            root.bind("<Configure>", self.position_picker, add=True)
            self.base.trace_add("write", self.base_changed)
            self.difficulty.trace_add("write", self.update_default_level)
            self.level.trace_add("write", self.refresh_preview)
            self.maximum_level.trace_add("write", self.refresh_preview)
            self.players.trace_add("write", self.refresh_preview)
            self.spawn_chance.trace_add("write", self.refresh_preview)
            self.name.trace_add("write", self.refresh_preview)
            self.title.trace_add("write", lambda *_: self.notice.set(""))
            self.refresh_preview()
            self.name_input.focus_set()

        @staticmethod
        def field(parent, label, widget):
            ttk.Label(parent, text=label).pack(anchor="w", pady=(0, 2))
            widget.pack(fill="x", pady=(0, 6))

        def selector(self, parent, variable, choices, **options):
            label = tk.StringVar()
            def update_label(*_):
                label.set(f"{variable.get()} ▾")

            button = ttk.Button(parent, textvariable=label, **options)
            button.configure(command=lambda: self.show_picker(button, choices, {variable.get()}, variable.set))
            variable.trace_add("write", update_label)
            update_label()
            return button

        def pick_base(self, event=None):
            if self.picker_anchor is self.base_field:
                if event is None:
                    self.close_picker()
                else:
                    self.picker_rows.focus_set()
            else:
                self.show_picker(self.base_field, self.base_matches(), {self.base.get()}, self.base.set,
                                 focus_return=self.base_input)
            return "break"

        def accept_base(self, _event):
            if self.picker_anchor is self.base_field:
                choice = self.picker_rows.get("active")
                self.close_picker()
                self.base.set(choice)
                return "break"

        def dismiss_base(self, _event):
            if self.picker_anchor is self.base_field:
                self.close_picker()

        def pick_abilities(self):
            if self.picker_anchor is self.ability_button:
                self.close_picker()
                return
            panel = self.open_picker(self.ability_button)
            canvas = tk.Canvas(panel, width=self.ability_button.winfo_width() - 20, height=245, highlightthickness=0)
            scrollbar = ttk.Scrollbar(panel, orient="vertical", command=canvas.yview)

            def done(_event=None):
                self.close_picker()
                self.ability_button.focus_set()
                return "break"

            footer = ttk.Button(panel, text="Done", command=done)
            footer.bind("<Escape>", done)
            footer.pack(side="bottom", anchor="e", padx=8, pady=6)
            scrollbar.pack(side="right", fill="y")
            canvas.pack(side="left", fill="both", expand=True)
            canvas.configure(yscrollcommand=scrollbar.set)
            choices = ttk.Frame(canvas, padding=(8, 4))
            contents = canvas.create_window(0, 0, window=choices, anchor="nw")
            choices.bind("<Configure>", lambda _: canvas.configure(scrollregion=canvas.bbox("all")))
            canvas.bind("<Configure>", lambda event: canvas.itemconfigure(contents, width=event.width))

            def wheel(event):
                direction = -1 if event.num == 4 or (event.num != 5 and event.delta > 0) else 1
                canvas.yview_scroll(direction * 3, "units")
                return "break"

            def reveal(event):
                top = event.widget.winfo_y()
                total = choices.winfo_height()
                first, last = canvas.yview()
                bottom = top + event.widget.winfo_height()
                if bottom <= first * total:
                    canvas.yview_moveto(top / total)
                elif top >= last * total:
                    canvas.yview_moveto((bottom - canvas.winfo_height()) / total)

            def changed(name, selected):
                if selected.get():
                    self.ability_choices.add(name)
                else:
                    self.ability_choices.discard(name)
                self.refresh_abilities()

            current_school = None
            scroll_widgets = [choices, canvas]
            for school, name in self.ability_rows:
                if school != current_school:
                    heading = ttk.Label(choices, text=school, style="AbilitySchool.TLabel")
                    heading.pack(anchor="w", pady=(6, 1))
                    scroll_widgets.append(heading)
                    current_school = school
                selected = tk.BooleanVar(value=name in self.ability_choices)
                check = ttk.Checkbutton(choices, text=name, variable=selected,
                                        command=lambda name=name, selected=selected: changed(name, selected))
                check.pack(anchor="w", fill="x")
                check.bind("<FocusIn>", reveal)
                check.bind("<Escape>", done)
                scroll_widgets.append(check)
            for widget in scroll_widgets:
                for event in ("<MouseWheel>", "<Button-4>", "<Button-5>"):
                    widget.bind(event, wheel)
            self.display_picker()
            first_check = next((widget for widget in choices.winfo_children() if isinstance(widget, ttk.Checkbutton)), footer)
            first_check.focus_set()

        def open_picker(self, anchor):
            self.close_picker()
            # An in-window panel follows the editor on every monitor and scales with it.
            self.picker_anchor = anchor
            self.picker = ttk.Frame(self.root, relief="solid", borderwidth=1)
            return self.picker

        def display_picker(self):
            self.picker.update_idletasks()
            self.position_picker()
            self.picker.lift()

        def show_picker(self, anchor, choices, selected, choose, *, focus_return=None, keep_focus=False):
            if not choices or (self.picker_anchor is anchor and not keep_focus):
                self.close_picker()
                return
            panel = self.open_picker(anchor)
            rows = tk.Listbox(panel, height=min(len(choices), 10), exportselection=False,
                              selectmode="browse", activestyle="dotbox")
            self.picker_rows = rows
            rows.pack(side="left", fill="both", expand=True)
            scrollbar = ttk.Scrollbar(panel, command=rows.yview)
            scrollbar.pack(side="right", fill="y")
            rows.configure(yscrollcommand=scrollbar.set)
            rows.insert("end", *choices)
            index = next((index for index, value in enumerate(choices) if value in selected), 0)
            rows.selection_set(index)
            rows.activate(index)
            rows.see(index)

            def finish(_event=None):
                active = rows.curselection()
                self.close_picker()
                if active:
                    choose(choices[active[0]])
                (focus_return or anchor).focus_set()
                return "break"

            def cancel(_event=None):
                self.close_picker()
                (focus_return or anchor).focus_set()
                return "break"

            rows.bind("<ButtonRelease-1>", finish)
            rows.bind("<Return>", finish)
            rows.bind("<Escape>", cancel)
            self.display_picker()
            if not keep_focus:
                rows.focus_set()

        def position_picker(self, event=None):
            if self.picker is None or event is not None and event.widget is not self.root:
                return
            anchor = self.picker_anchor
            x = y = 0
            widget = anchor
            while widget is not self.root:
                x += widget.winfo_x()
                y += widget.winfo_y()
                widget = widget.master
            width = min(self.root.winfo_width(), max(anchor.winfo_width(), self.picker.winfo_reqwidth()))
            bottom = y + anchor.winfo_height()
            room_below = self.root.winfo_height() - bottom
            show_above = room_below < self.picker.winfo_reqheight() and y > room_below
            height = min(y if show_above else room_below, self.picker.winfo_reqheight())
            self.picker.place(x=min(x, self.root.winfo_width() - width), y=y - height if show_above else bottom,
                              width=width, height=max(1, height))

        def dismiss_outside(self, event):
            if self.picker is None:
                return
            widget = event.widget
            while widget is not None:
                if widget in (self.picker, self.picker_anchor):
                    return
                widget = widget.master
            self.close_picker()

        def close_picker(self):
            if self.picker is not None:
                self.picker.destroy()
                self.picker = self.picker_anchor = self.picker_rows = None

        def current_base(self):
            label = self.base.get().strip()
            return self.base_types.get(label, label)

        def base_matches(self):
            label = self.base.get().strip()
            if not label or label in self.base_types:
                return self.base_labels
            term = label.casefold()
            matches = [option for option in self.base_labels if term in option.casefold()
                       or term in self.base_types[option].casefold()]
            return sorted(matches, key=lambda option: not option.casefold().startswith(term))

        def base_changed(self, *_):
            if self.root.focus_get() is self.base_input:
                if self.base.get().strip() not in self.base_types:
                    self.show_picker(self.base_field, self.base_matches(), set(), self.base.set, keep_focus=True)
                else:
                    self.dismiss_base(None)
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
            return [name for _, name in self.ability_rows if name in self.ability_choices]

        def refresh_abilities(self):
            names = self.chosen_abilities()
            summary = ", ".join(names[:3])
            if len(names) > 3:
                summary += f" and {len(names) - 3} more"
            self.selected_abilities.set(summary)

        def draft(self, name, abilities=(), notes=""):
            try:
                level = int(self.level.get())
            except ValueError:
                raise ValueError(f"Enter a whole level from 1 to {MAX_LEVEL}") from None
            maximum = self.maximum_level.get().strip()
            try:
                maximum_level = int(maximum) if maximum else None
            except ValueError:
                raise ValueError("Enter a whole maximum level, or leave it blank") from None
            return catalog.bake(name, self.current_base(), level, self.difficulty.get(), abilities, notes,
                                maximum_level=maximum_level, players=self.players.get(),
                                spawn_chance=self.spawn_chance.get(),
                                appearance=self.looks[self.appearance.get()])

        def refresh_preview(self, *_):
            try:
                draft = self.draft("Preview")
            except ValueError as exc:
                self.preview.set(str(exc) if self.current_base() else "Choose a base mob to preview its stats")
                self.add_button.configure(state="disabled")
                return
            life = stat_span(draft, lambda stats: stats["life"])
            defense = stat_span(draft, lambda stats: stats["defense"])
            experience = stat_span(draft, lambda stats: stats["experience"])
            summary = f"{life} HP · {defense} defense · {experience} XP"
            if "A1" in draft["stats"]["attacks"]:
                rows = draft.get("levelStats", {"single": draft}).values()
                attacks = [row["stats"]["attacks"]["A1"] for row in rows]
                damage = number_span(min(attack["minDamage"] for attack in attacks),
                                     max(attack["maxDamage"] for attack in attacks))
                summary += f"\nPrimary damage {damage}"
            self.preview.set(summary)
            self.add_button.configure(state="normal" if self.name.get().strip() else "disabled")

        @staticmethod
        def table_values(mob):
            chance = mob.get("spawnChancePercent")
            return (
                mob["name"], level_span(mob), mob["difficulty"], mob["players"],
                stat_span(mob, lambda stats: stats["life"]),
                "" if chance is None else f"{chance}%",
            )

        def commit_monster(self):
            self.close_picker()
            mob = self.draft(self.name.get(), self.chosen_abilities(), self.notes.get("1.0", "end-1c"))
            if self.editing_item is None:
                self.mobs.append(mob)
                item = self.table.insert("", "end", values=self.table_values(mob))
                self.name.set("")
                self.notes.delete("1.0", "end")
                self.notes.edit_reset()
                self.ability_choices.clear()
                self.refresh_abilities()
            else:
                item = self.editing_item
                self.mobs[self.table.index(item)] = mob
                self.table.item(item, values=self.table_values(mob))
                self.finish_edit()
                self.table.selection_set(item)
            self.table.see(item)
            self.notice.set("")
            self.update_pool_total()
            self.update_plan_buttons()
            self.name_input.focus_set()

        def form_state(self):
            return {key: field.get() for key, field in self.form_fields.items()} | {
                "abilities": self.chosen_abilities(), "customAbility": self.notes.get("1.0", "end-1c"),
            }

        def load_form(self, state):
            for key, field in self.form_fields.items():
                field.set(state[key])
            self.ability_choices = set(state["abilities"])
            self.refresh_abilities()
            self.notes.delete("1.0", "end")
            self.notes.insert("1.0", state["customAbility"])
            self.notes.edit_reset()
            self.refresh_preview()

        def edit_monster(self):
            items = self.table.selection()
            if not items or self.editing_item is not None:
                return
            self.close_picker()
            (item,) = items
            mob = self.mobs[self.table.index(item)]
            self.new_draft = self.form_state()
            self.editing_item = item
            self.table.configure(selectmode="none")
            appearance = next(label for label, key in self.looks.items() if key == mob.get("appearance"))
            self.load_form(mob | {
                "baseMob": self.base_names[mob["baseMob"]], "appearance": appearance,
                "maximumLevel": mob.get("maximumLevel", ""), "spawnChancePercent": mob.get("spawnChancePercent", ""),
            })
            self.edit_start = self.form_state()
            self.form_title.configure(text="Edit monster")
            self.add_button.configure(text="Save changes")
            self.cancel_edit_button.pack(side="left")
            self.update_plan_buttons()
            self.name_input.focus_set()

        def finish_edit(self):
            self.close_picker()
            self.editing_item = None
            self.load_form(self.new_draft)
            self.new_draft = self.edit_start = None
            self.table.configure(selectmode="browse")
            self.form_title.configure(text="Monster")
            self.add_button.configure(text="Add monster")
            self.cancel_edit_button.pack_forget()
            self.update_plan_buttons()
            self.name_input.focus_set()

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
            selection_state = "normal" if self.table.selection() and self.editing_item is None else "disabled"
            self.edit_button.configure(state=selection_state)
            self.remove_button.configure(state=selection_state)
            self.save_button.configure(state="normal" if self.mobs else "disabled")

        def draft_pending(self):
            current = self.form_state()
            if self.editing_item is not None and current != self.edit_start:
                return True
            form = self.new_draft if self.editing_item is not None else current
            return bool(form["name"].strip() or form["customAbility"].strip() or form["abilities"])

        def save(self):
            if self.draft_pending() and not messagebox.askokcancel(
                "Monster in the form",
                "Save the spawn plan as it stands? Changes still in the form will stay out of this export.",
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
