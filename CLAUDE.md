# Working on Samaat

Read before you change something:

- **Any screen:** [docs/design/app-rules.md](docs/design/app-rules.md) (the owner's rule book, rule by rule) and [docs/design/ui-audit.md](docs/design/ui-audit.md) (the look, the tokens, what moves and why).
- **Any code:** [CONTRIBUTING.md](CONTRIBUTING.md) (branches, tests, licences, what a driver needs) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

What goes wrong most often:

- This repository is public. No Bluetooth addresses, names or keys, not even in a test or a picture.
- `src/Samaat.UI` is used by the phone app too (samaat-mobile, as a submodule). Colours, sizes and movement come from it; tests fail on a raw colour or font size.
- Everything that moves stops with "Reduce motion".
- Say what happened in plain words, never the exception's own text (`PlainReason`).
- A new shortcut also goes on the help page (`Features/Help/Shortcuts.cs`), a new answer in `Samaat.UI/Help/HelpTopic.cs`.
- A library or a picture you add goes into `THIRD_PARTY_NOTICES.md` and, if it is inside the app, `Samaat.UI/Legal/Credits.cs`.
- Before you call a screen done, run the app with `--simulate`, use the screen from start to end and try to break it. Say what still needs real earbuds.
- Run the tests for what you changed, and the whole suite once at the end. Push once per pull request.
