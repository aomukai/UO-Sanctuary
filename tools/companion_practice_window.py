"""The launcher's isolated companion practice window."""

from dataclasses import dataclass
import os
from pathlib import Path
from queue import Empty, SimpleQueue
from threading import Event, Thread
import tkinter as tk
from tkinter import filedialog, messagebox, ttk
from tkinter.scrolledtext import ScrolledText
import webbrowser

from .companion_practice import (
    CHAT_TOKENS, KEY_NAME, Model, Ollama, OpenRouter, PracticeError, SCENES, chat_messages, memory_report,
    sample_transcript,
)
from .companion_live import configured_model, tested_model


CHECK_LABELS = {
    False: "Routine exchange",
    True: "Meaningful exchange",
}


@dataclass(frozen=True)
class CheckResult:
    passed: bool
    error: str = ""


class PracticeWindow(tk.Toplevel):
    def __init__(self, parent, config, language, *, guided=False):
        super().__init__(parent)
        self.title("Sanctuary · AI settings")
        self.minsize(680, 450)
        self.config_file = config
        self.language = language
        settings = config.read()["ai"]
        self.provider = "local" if settings.get("provider") == "local" else "online"
        self.key_path = tk.StringVar(self, settings.get("openrouter_key_file", ""))
        self.connection_key = settings.get("openrouter_key", "")
        self.saved_models = {"online": settings.get("model", ""), "local": settings.get("local_model", "")}
        self.model_id = tk.StringVar(self, self.saved_models.get(self.provider, ""))
        self.service = tk.StringVar(self, self.client().service)
        self.status = tk.StringVar(self)
        self.extra_room = tk.BooleanVar(self, settings.get("extra_room", False))
        self.live_enabled = tk.BooleanVar(self, settings.get("live_enabled", False))
        self.live_test = settings.get("live_test")
        scene = next((scene for scene in SCENES if scene.label == settings.get("scene")), SCENES[0])
        self.scene_name = tk.StringVar(self, scene.label)
        self.catalogue = {}
        self.transcript = []
        self.session = None
        self.results = SimpleQueue()
        self.pending = None
        self.pending_handlers = None
        self.sample_checks = {}
        self.memory_checks = {}
        self.close_id = None
        self.connection_dialog = None
        self.model_query = ""

        body = ttk.Frame(self, padding=18)
        body.pack(fill="both", expand=True)
        body.columnconfigure(1, weight=1)
        body.rowconfigure(4, weight=1)
        ttk.Label(body, text="Talk freely with Grind", font=("TkDefaultFont", 13, "bold")).grid(
            row=0, columnspan=3, sticky="w")
        ttk.Label(body, text="Service").grid(row=1, column=0, sticky="w", pady=(9, 0))
        ttk.Label(body, textvariable=self.service).grid(row=1, column=1, sticky="w", padx=8, pady=(9, 0))
        ttk.Button(body, text="Connection settings…", command=self.connection_setup).grid(
            row=1, column=2, sticky="ew", pady=(9, 0))
        ttk.Label(body, text="Model").grid(row=2, column=0, sticky="w", pady=(7, 0))
        model_field = ttk.Frame(body)
        model_field.grid(row=2, column=1, sticky="ew", padx=8, pady=(7, 0))
        self.model_entry = ttk.Entry(model_field, textvariable=self.model_id)
        self.model_entry.pack(side="left", fill="x", expand=True)
        self.model_entry.bind("<KeyRelease>", self.filter_models)
        self.model_entry.bind("<<Paste>>", lambda _: self.after_idle(self.filter_models))
        self.model_entry.bind("<Down>", self.focus_model_list)
        self.model_entry.bind("<Escape>", self.close_model_picker)
        self.model_entry.bind("<Return>", self.apply_model_entry)
        self.model_picker_button = ttk.Button(model_field, text="Browse models", command=self.toggle_model_picker)
        self.model_picker_button.pack(side="left", padx=(6, 0))
        self.model_picker = ttk.Frame(body)
        self.model_picker.grid(row=3, column=1, sticky="ew", padx=8, pady=(4, 0))
        self.model_list = tk.Listbox(self.model_picker, height=6, exportselection=False)
        self.model_list.pack(side="left", fill="both", expand=True)
        scroll = ttk.Scrollbar(self.model_picker, orient="vertical", command=self.model_list.yview)
        scroll.pack(side="right", fill="y")
        self.model_list.configure(yscrollcommand=scroll.set)
        self.model_list.bind("<ButtonRelease-1>", self.choose_model)
        self.model_list.bind("<Return>", self.choose_model)
        self.model_list.bind("<Escape>", self.close_model_picker)
        self.model_picker.grid_remove()
        self.output_option = ttk.Checkbutton(body, text="More output room", variable=self.extra_room)
        self.output_option.grid(row=2, column=2, sticky="w", pady=(7, 0))
        if not self.extra_room.get():
            self.output_option.grid_remove()
        chat = ttk.Frame(body)
        chat.grid(row=4, columnspan=3, sticky="nsew", pady=(12, 0))
        scenes = ttk.Frame(chat)
        scenes.pack(fill="x", pady=(0, 8))
        ttk.Label(scenes, text="Setting").pack(side="left")
        self.scene_choice = ttk.Combobox(scenes, values=[scene.label for scene in SCENES],
                                         textvariable=self.scene_name, state="readonly")
        self.scene_choice.pack(side="left", fill="x", expand=True, padx=8)
        chat_body = ttk.Frame(chat)
        chat_body.pack(fill="both", expand=True)
        picture = Path(__file__).resolve().parents[1] / "art" / "player-ui" / "portrait-npc-grindhrodisson.png"
        try:
            image = tk.PhotoImage(file=picture, master=self)
            self.portrait = image.subsample(max(1, image.width() // 110))
            ttk.Label(chat_body, image=self.portrait).pack(side="left", anchor="n", padx=(0, 10))
        except tk.TclError:
            pass
        self.history = self.text_area(chat_body, 10)
        self.history.pack(side="left", fill="both", expand=True)
        self.add_text(self.history, "Type a message to talk to Grind in the selected setting.")
        input_row = ttk.Frame(chat)
        input_row.pack(fill="x", pady=(8, 0))
        self.message = ttk.Entry(input_row)
        self.message.pack(side="left", fill="x", expand=True)
        self.message.bind("<Return>", lambda _: self.send_message())
        self.send_button = ttk.Button(input_row, text="Send", command=self.send_message)
        self.send_button.pack(side="left", padx=(7, 0))
        actions = ttk.Frame(body)
        actions.grid(row=5, columnspan=3, sticky="ew", pady=(12, 0))
        self.evaluate_button = ttk.Button(actions, text="Evaluate model", command=self.evaluate)
        self.evaluate_button.pack(side="left")
        ttk.Checkbutton(actions, text="In-game conversations", variable=self.live_enabled,
                        command=self.toggle_in_game).pack(side="left", padx=8)
        self.save_button = ttk.Button(actions, text="Save", command=self.save)
        self.save_button.pack(side="right")
        self.cancel = ttk.Button(actions, text="Cancel request", command=self.cancel_request, state="disabled")
        self.check_panel = ttk.LabelFrame(body, text="Standard memory tests", padding=(9, 5))
        self.check_panel.grid(row=6, columnspan=3, sticky="ew", pady=(9, 0))
        self.check_badges = {}
        for row, (expected, title) in enumerate(CHECK_LABELS.items()):
            ttk.Label(self.check_panel, text=f"{title}:").grid(row=row, column=0, sticky="w")
            badge = ttk.Label(self.check_panel)
            badge.grid(row=row, column=1, sticky="w", padx=(7, 0))
            self.check_badges[expected] = badge
        self.check_panel.grid_remove()
        self.memory_button = ttk.Button(body, text="Memory from your conversation", command=self.preview_memory)
        self.memory_button.grid(row=7, columnspan=3, sticky="w", pady=(8, 0))
        self.memory_button.grid_remove()
        self.practice_details = self.text_area(body, 3)
        self.practice_details.grid(row=8, columnspan=3, sticky="ew", pady=(4, 0))
        self.practice_details.grid_remove()
        ttk.Label(body, textvariable=self.status, wraplength=635).grid(row=9, columnspan=3, sticky="w", pady=(9, 0))
        self.model_id.trace_add("write", self.selection_changed)
        self.scene_name.trace_add("write", self.selection_changed)
        self.extra_room.trace_add("write", self.selection_changed)
        self.protocol("WM_DELETE_WINDOW", self.close)
        self.bind("<Escape>", self.close_on_escape)
        self.poll_id = self.after(75, self.poll)
        self.message.focus_set()
        self.setup_id = None
        if guided or (self.provider != "local" and not (self.connection_key or self.key_path.get() or os.environ.get(KEY_NAME))):
            self.setup_id = self.after_idle(self.connection_setup)
        else:
            self.refresh_models()

    @staticmethod
    def text_area(parent, height):
        return ScrolledText(parent, height=height, width=55, wrap="word", state="disabled", padx=9, pady=8)

    @staticmethod
    def add_text(widget, text, replace=False):
        widget.configure(state="normal")
        if replace:
            widget.delete("1.0", "end")
        widget.insert("end", text + "\n\n")
        widget.configure(state="disabled")
        widget.see("1.0" if replace else "end")

    def client(self):
        return Ollama() if self.provider == "local" else OpenRouter(self.key_path.get().strip(), self.connection_key)

    def connection_setup(self):
        if self.setup_id is not None:
            self.after_cancel(self.setup_id)
            self.setup_id = None
        if self.connection_dialog is not None:
            self.connection_dialog.lift()
            return
        if self.pending is not None:
            return
        dialog = tk.Toplevel(self)
        self.connection_dialog = dialog
        dialog.title("Connect an AI service")
        dialog.transient(self)
        dialog.protocol("WM_DELETE_WINDOW", self.dismiss_connection_setup)
        dialog.bind("<Escape>", lambda _: self.dismiss_connection_setup())
        self.send_button.configure(state="disabled")
        self.evaluate_button.configure(state="disabled")
        form = ttk.Frame(dialog, padding=18)
        form.pack(fill="both", expand=True)
        provider = tk.StringVar(dialog, self.provider)

        def intro():
            title("Connect an AI service")
            paragraph("This lets characters reply to messages you write yourself. You can use an online service "
                      "or an AI running on your computer. Online services may charge for conversations. "
                      "Ordinary dialogue and companion stories are available either way.")
            for label, value in (("OpenRouter · Online", "online"), ("Ollama · On this computer", "local")):
                ttk.Radiobutton(form, text=label, variable=provider, value=value).pack(anchor="w", pady=3)
            buttons = ttk.Frame(form)
            buttons.pack(fill="x", pady=(8, 0))
            ttk.Button(buttons, text="Cancel", command=self.dismiss_connection_setup).pack(side="left")
            ttk.Button(buttons, text="Continue", command=details).pack(side="right")

        def title(text):
            ttk.Label(form, text=text, font=("TkDefaultFont", 12, "bold")).pack(anchor="w")

        def paragraph(text):
            ttk.Label(form, text=text, wraplength=390).pack(anchor="w", pady=(7, 10))

        def details():
            for widget in form.winfo_children():
                widget.destroy()
            local = provider.get() == "local"
            pasted = tk.StringVar(dialog)
            key_path = tk.StringVar(dialog, self.key_path.get())
            if local:
                title("Connect to Ollama")
                paragraph("Open Ollama on this computer and download a model there. Then check the connection.")
                ttk.Button(form, text="Open Ollama website", command=lambda: self.open_website(
                    "https://ollama.com/download")).pack(anchor="w")
            else:
                title("Get your connection key")
                paragraph("This is a private code that lets Sanctuary use your AI account. OpenRouter calls it an API key. "
                          "Sign in to OpenRouter and create a key to copy here.")
                ttk.Button(form, text="Open service website", command=lambda: self.open_website(
                    "https://openrouter.ai/settings/keys")).pack(anchor="w")
                ttk.Label(form, text="Paste your key here").pack(anchor="w", pady=(10, 3))
                field = ttk.Entry(form, textvariable=pasted, show="•", width=43)
                field.pack(fill="x")
                field.focus_set()

                def browse():
                    if filename := filedialog.askopenfilename(parent=dialog, title="Choose a connection key file"):
                        key_path.set(filename)
                        feedback.configure(text=f"Using {Path(filename).name}")

                ttk.Button(form, text="Use a key file…", command=browse).pack(anchor="w", pady=(5, 0))
            buttons = ttk.Frame(form)
            buttons.pack(fill="x", pady=(10, 0))
            feedback = ttk.Label(form, wraplength=390)
            feedback.pack(anchor="w", pady=(5, 0))

            def connect():
                key = pasted.get().strip()
                path = key_path.get()
                if not local and not key and path == self.key_path.get():
                    key = self.connection_key
                if not local and not (key or path or os.environ.get(KEY_NAME)):
                    feedback.configure(text="Create a connection key on the service website, then paste it here.")
                    return
                client = Ollama() if local else OpenRouter(path, key)

                def verified(_):
                    if not dialog.winfo_exists():
                        return
                    self.saved_models[self.provider] = self.model_id.get()
                    self.provider = provider.get()
                    if not local:
                        self.connection_key = key
                        self.key_path.set(path)
                    self.service.set(client.service)
                    self.model_id.set(self.saved_models[self.provider])
                    self.catalogue.clear()
                    self.populate_models()
                    self.dismiss_connection_setup()
                    self.refresh_models()

                def failed(error):
                    if dialog.winfo_exists():
                        feedback.configure(text=error)
                        check.configure(state="normal")
                        back.configure(state="normal")

                if self.start(lambda _: client.test_connection(), verified, failed, "Checking the connection…"):
                    feedback.configure(text="Checking the connection…")
                    check.configure(state="disabled")
                    back.configure(state="disabled")

            def go_back():
                for widget in form.winfo_children():
                    widget.destroy()
                intro()

            back = ttk.Button(buttons, text="Back", command=go_back)
            back.pack(side="left")
            ttk.Button(buttons, text="Cancel", command=self.dismiss_connection_setup).pack(side="left", padx=(8, 0))
            check = ttk.Button(buttons, text="Check connection", command=connect)
            check.pack(side="right")

        intro()

    @staticmethod
    def open_website(url):
        Thread(target=webbrowser.open_new_tab, args=(url,), daemon=True).start()

    def dismiss_connection_setup(self):
        if self.setup_id is not None:
            self.after_cancel(self.setup_id)
            self.setup_id = None
        if self.connection_dialog is not None:
            self.connection_dialog.destroy()
            self.connection_dialog = None
            if self.pending is None:
                self.send_button.configure(state="normal")
                self.evaluate_button.configure(state="normal")

    def store_settings(self):
        try:
            self.saved_models[self.provider] = self.model_id.get().strip()
            self.config_file.save_ai(self.saved_models["online"], self.key_path.get().strip(),
                                     scene=self.scene_name.get(), extra_room=self.extra_room.get(),
                                     provider=self.provider, key=self.connection_key, local_model=self.saved_models["local"],
                                     live_enabled=self.live_enabled.get(), live_test=self.live_test)
        except BlockingIOError:
            self.status.set("Settings are busy. Try Save again in a moment.")
            return False
        except (OSError, ValueError):
            self.status.set("Could not save AI settings in the launcher config.")
            return False
        return True

    def in_game_settings(self):
        return {"provider": self.provider, "extra_room": self.extra_room.get(), "live_enabled": self.live_enabled.get(),
                "model" if self.provider == "online" else "local_model": self.model_id.get().strip(),
                "openrouter_key_file": self.key_path.get().strip(), "openrouter_key": self.connection_key,
                "live_test": self.live_test}

    def toggle_in_game(self):
        if self.live_enabled.get() and configured_model(self.in_game_settings()) is None:
            self.live_enabled.set(False)
            self.status.set("Save a connection key for online play and pass Evaluate model before enabling conversations."
                            if self.provider == "online" and not (self.key_path.get().strip() or self.connection_key)
                            else "Pass both memory checks in Evaluate model to enable in-game conversations.")

    def choose_model(self, _event=None):
        selected = self.model_list.curselection()
        if selected:
            self.model_id.set(self.model_list.get(selected[0]))
            return self.apply_model_entry()
        return "break"

    def apply_model_entry(self, _event=None):
        model_id = self.model_id.get().strip()
        if self.model_picker.winfo_manager() and model_id not in self.catalogue:
            selected = self.model_list.curselection()
            if selected:
                model_id = self.model_list.get(selected[0])
        if not self.client().valid_model(model_id):
            self.status.set("Choose a model from the list.")
            return "break"
        self.model_id.set(model_id)
        self.close_model_picker()
        self.message.focus_set()
        return "break"

    def toggle_model_picker(self):
        if self.model_picker.winfo_manager():
            self.close_model_picker()
        else:
            self.show_model_picker()
            self.model_entry.focus_set()

    def show_model_picker(self, query=""):
        self.model_query = query.casefold()
        self.model_picker.grid()
        self.model_picker_button.configure(text="Hide models")
        self.populate_models()

    def close_model_picker(self, _event=None):
        self.model_picker.grid_remove()
        self.model_picker_button.configure(text="Browse models")
        self.model_entry.focus_set()
        return "break"

    def focus_model_list(self, _event=None):
        if not self.model_picker.winfo_manager():
            self.show_model_picker()
        if self.model_list.size():
            self.model_list.focus_set()
        return "break"

    def filter_models(self, event=None):
        if event is None or (event.char and event.char.isprintable()) or event.keysym in ("BackSpace", "Delete"):
            self.show_model_picker(self.model_id.get().strip())

    def populate_models(self):
        ids = [model.id for model in self.catalogue.values()
               if self.model_query in model.id.casefold() or self.model_query in model.name.casefold()]
        self.model_list.delete(0, "end")
        if ids:
            self.model_list.insert("end", *ids)
            model_id = self.model_id.get().strip()
            index = ids.index(model_id) if model_id in ids else 0
            self.model_list.selection_set(index)
            self.model_list.activate(index)
            self.model_list.see(index)

    def selection_changed(self, variable, *_):
        if variable != str(self.scene_name):
            self.check_panel.grid_remove()
        self.practice_details.grid_remove()
        if self.transcript and self.session == self.session_key():
            self.memory_button.grid()
        else:
            self.memory_button.grid_remove()

    def chosen(self):
        model_id = self.model_id.get().strip()
        client = self.client()
        if not client.valid_model(model_id) or (self.provider == "local" and model_id not in self.catalogue):
            self.status.set("Choose a model from the list.")
            return None
        model = self.catalogue.get(model_id, Model(model_id, model_id, may_reason=True))
        return model, client

    def start(self, work, on_success, on_error, message):
        if self.pending is not None:
            return False
        token = Event()
        self.pending = token
        self.pending_handlers = on_success, on_error
        self.cancel.configure(state="normal")
        self.cancel.pack(side="left", padx=8)
        self.send_button.configure(state="disabled")
        self.evaluate_button.configure(state="disabled")
        self.status.set(message)
        queue = self.results

        def job():
            try:
                queue.put((token, True, work(token)))
            except (PracticeError, OSError) as error:
                queue.put((token, False, str(error)))
            except Exception:
                queue.put((token, False, "The practice request could not be completed."))

        Thread(target=job, daemon=True).start()
        return True

    def poll(self):
        while True:
            try:
                token, success, result = self.results.get_nowait()
            except Empty:
                break
            if token is self.pending:
                self.pending = None
                succeeded, failed = self.pending_handlers
                self.pending_handlers = None
                self.cancel.pack_forget()
                if self.connection_dialog is None:
                    self.send_button.configure(state="normal")
                    self.evaluate_button.configure(state="normal")
                if not token.is_set():
                    (succeeded if success else failed)(result)
                else:
                    self.status.set("Request cancelled.")
        self.poll_id = self.after(75, self.poll)

    def cancel_request(self):
        if self.pending is not None:
            self.pending.set()
            self.cancel.configure(state="disabled")
            self.status.set("Cancelled here. Waiting for the pending request to finish before sending another.")

    def refresh_models(self):
        client = self.client()

        def updated(models):
            self.catalogue = {model.id: model for model in models}
            if not self.model_id.get().strip():
                if self.provider == "local":
                    self.model_id.set(models[0].id)
                elif "openrouter/free" in self.catalogue:
                    self.model_id.set("openrouter/free")
            self.populate_models()
            self.status.set("")

        self.start(lambda _: client.models(), updated, self.status.set, "Loading models…")

    def selected_scene(self):
        return next(scene for scene in SCENES if scene.label == self.scene_name.get())

    def session_key(self):
        return self.model_id.get().strip(), self.client().identity, self.selected_scene()

    def show_error(self, error):
        self.status.set(error)
        if "More output room" in error:
            self.output_option.grid()

    def send_message(self):
        message = self.message.get().strip()
        if not message or self.pending is not None or self.connection_dialog is not None:
            return
        if not (chosen := self.chosen()):
            return
        model, client = chosen
        scene = self.selected_scene()
        session = (model.id, client.identity, scene)
        if self.session != session:
            self.session = session
            self.transcript.clear()
            self.memory_checks.clear()
            self.practice_details.grid_remove()
            self.memory_button.grid_remove()
            self.memory_button.configure(text="Memory from your conversation")
            self.add_text(self.history, f"Grind Hrodisson · {scene.label}\n{model.id}", replace=True)
        extra_room = self.extra_room.get()
        transcript = list(self.transcript)
        messages = chat_messages(scene, self.language, transcript, message)
        # UTF-8 bytes are a conservative bound for short multilingual practice chats.
        limit = min(model.context or 16_000, 16_000)
        if sum(len(row["content"].encode()) for row in messages) + 1_500 > limit:
            self.status.set("This practice chat is full. You can view what Grind would remember below.")
            return

        def received(completion):
            if self.memory_checks:
                self.memory_button.configure(text="Memory from your conversation · Needs update")
            self.memory_checks.clear()
            self.practice_details.grid_remove()
            n = len(self.transcript) + 1
            self.transcript.extend(({"id": f"m{n}", "role": "user", "text": message},
                                    {"id": f"m{n + 1}", "role": "assistant", "text": completion.text}))
            self.add_text(self.history, f"Avatar\n{message}\n\nGrind\n{completion.text}")
            if self.message.get().strip() == message:
                self.message.delete(0, "end")
            if session == self.session_key():
                self.memory_button.grid()
            self.status.set("")

        self.start(lambda _: client.complete(model, messages, CHAT_TOKENS, extra_room=extra_room),
                   received, self.show_error, "Grind is thinking…")

    @staticmethod
    def preview(report):
        if not report["memorable"]:
            return "Nothing from this conversation would be kept."
        return "\n".join(
            "• " + (f"Remove {item['target_memory_id']}" if item["operation"] == "remove"
                    else f"{item['operation'].capitalize()} — {item['text']}")
            for item in report["memory_proposals"]
        )

    def evaluate(self):
        if self.pending is not None or not (chosen := self.chosen()):
            return
        model, client = chosen
        extra_room = self.extra_room.get()
        language = self.language
        key = (model.id, client.identity, extra_room)
        checks = self.sample_checks.setdefault(key, {})
        missing = [expected for expected in CHECK_LABELS if expected not in checks or checks[expected].error]

        def run(token):
            results = {}
            for expected in missing:
                if token.is_set():
                    break
                try:
                    report, _ = memory_report(client, model, language, sample_transcript(expected),
                                              extra_room=extra_room)
                except (PracticeError, OSError) as error:
                    results[expected] = CheckResult(False, str(error))
                else:
                    results[expected] = CheckResult(report["memorable"] == expected)
            return results

        def show(results):
            checks.update(results)
            if key != (self.model_id.get().strip(), self.client().identity, self.extra_room.get()):
                self.status.set("")
                return
            for expected, result in checks.items():
                self.check_badges[expected].configure(text="Passed" if result.passed else "Failed",
                                                     foreground="#257047" if result.passed else "#a72e2e")
            self.check_panel.grid()
            if all(expected in checks and checks[expected].passed for expected in CHECK_LABELS):
                self.live_test = tested_model(self.in_game_settings(), model)
            self.show_error(next((result.error for result in checks.values() if result.error), ""))

        self.check_panel.grid_remove()
        if not missing:
            show({})
        else:
            self.start(run, show, lambda error: show({case: CheckResult(False, error) for case in missing}),
                       "One moment, evaluation in progress…")

    def preview_memory(self):
        if self.pending is not None or self.connection_dialog is not None or not self.transcript:
            return
        if self.session != self.session_key():
            return
        if self.practice_details.frame.winfo_manager():
            self.practice_details.grid_remove()
            return
        if not (chosen := self.chosen()):
            return
        model, client = chosen
        session = self.session
        extra_room = self.extra_room.get()
        language = self.language
        transcript = list(self.transcript)

        def show(report):
            self.memory_checks[extra_room] = report
            if session == self.session_key() and extra_room == self.extra_room.get():
                self.add_text(self.practice_details, self.preview(report), replace=True)
                self.practice_details.grid()
                self.memory_button.configure(text="Memory from your conversation")
            self.status.set("")

        if extra_room in self.memory_checks:
            show(self.memory_checks[extra_room])
        else:
            self.start(lambda _: memory_report(client, model, language, transcript, extra_room=extra_room)[0],
                       show, self.show_error, "Checking what Grind would remember…")

    def save(self):
        if self.close_id or not self.store_settings():
            return
        self.dismiss_connection_setup()
        self.cancel_request()
        self.pending_handlers = None
        self.after_cancel(self.poll_id)
        self.save_button.configure(state="disabled")
        self.status.set("Config saved.")
        self.close_id = self.after(650, lambda: self.close(save=False))

    def close(self, *, save=True):
        self.dismiss_connection_setup()
        if save and not self.close_id and not self.store_settings():
            if not messagebox.askyesno("Close AI settings?",
                                       f"{self.status.get()}\n\nClose without saving your changes?", parent=self):
                return False
        self.cancel_request()
        self.pending_handlers = None
        self.after_cancel(self.poll_id)
        if self.close_id:
            self.after_cancel(self.close_id)
        self.destroy()
        return True

    def close_on_escape(self, _event):
        self.close()
        return "break"
