# Glossa

**A large keyboard-language badge that follows your text cursor in any Windows app — so you stop typing in the wrong language.**

If you switch between two (or more) keyboard languages all day — English/German, English/French, Greek/English… —
the tiny language icon in the taskbar is far from where you are looking. Glossa puts a big, coloured badge
(**EN**, **DE**, **FR**, **ΕΛ**…) right next to the text cursor, in Word, Outlook, your browser, Notepad and most other programs.
When you switch language (Alt+Shift or Win+Space), the badge briefly grows so you notice the change.

- Never steals focus; clicks pass straight through it
- The tray icon shows the current language too
- Every language's label and colour is configurable
- No installation, no internet, no dependencies — one small program
- Menu in English or Greek (follows your Windows display language)

## Download

Get **Glossa.exe** from the [Releases](../../releases) page. No installation: just run it.

Windows may show a SmartScreen warning the first time, because the program is not code-signed:
click **More info → Run anyway**.

To start it automatically with Windows: right-click the tray icon → **Start with Windows**.

## Usage

Right-click the tray icon:

| Menu item | What it does |
|---|---|
| Indicator on | Turn the badge on/off (left-click on the tray icon does the same) |
| Show | **Always** next to the cursor, or **briefly** when the language or window changes |
| Size | Small, Medium, Large, Extra large |
| Settings (settings.json)… | Opens the settings file (colours, labels, position, transparency) |
| Reload settings | Applies changes made in settings.json |

## Configuring your languages

`settings.json` is created next to `Glossa.exe` on first run. Each language has a **label** and a **colour**:

```json
"Languages": {
  "en": { "Label": "EN", "Color": "#CD3719" },
  "de": { "Label": "DE", "Color": "#2E7D32" },
  "fr": { "Label": "FR", "Color": "#6A1B9A" }
}
```

- The key is the language code: `en`, `de`, `fr`, `es`, `it`, `el`, `nl`, `pl`, `ru`, `tr`, `ja`, …
- To tell variants apart, use the full code, e.g. `"en-GB": { "Label": "UK", … }` and `"en-US": { "Label": "US", … }`.
  The full code is checked first, then the base language.
- Labels of 2–3 characters look best. Colours are `#RRGGBB`.
- Languages not in the list are shown with their two-letter code in `OtherColor`.

Common languages (en, el, de, fr, es, it, pt, nl, ru, uk, pl, tr) come pre-configured with distinct colours.

Other settings:

| Setting | Default | Description |
|---|---|---|
| `Size` | 28 | Badge height in pixels at 100% scaling (adapts to 125%, 150%… automatically) |
| `OffsetX`, `OffsetY` | 3, 4 | Distance right/below the cursor. If the badge covers the next line, try `"OffsetX": 12, "OffsetY": -20` to put it beside the cursor |
| `Opacity` | 0.93 | 0.3–1 |
| `Mode` | `Always` | `Always` or `OnChange` |
| `OnChangeSeconds` | 2.5 | How long the badge stays visible in `OnChange` mode |
| `OtherColor` | `#5A5A5A` | Colour for languages not listed in `Languages` |
| `UiLanguage` | `auto` | Menu language: `auto`, `en` or `el` |

After editing: tray menu → **Reload settings**.

## Building from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run -c Release
```

Single, self-contained `Glossa.exe` (runs on any Windows 10/11 x64 PC without .NET installed):

```powershell
dotnet publish -c Release -o publish --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Limitations

- The cursor position is read through the standard Windows mechanisms (system caret and accessibility).
  Most programs provide it; if the badge does not appear in a particular program, that program does not expose its caret.
- For programs running as administrator, Glossa must also run as administrator.

## License

MIT — see [LICENSE](LICENSE).

---

## Ελληνικά

Η Glossa δείχνει μια μεγάλη χρωματιστή ένδειξη της γλώσσας πληκτρολογίου (π.χ. **ΕΛ** / **EN**) ακριβώς δίπλα στον κέρσορα κειμένου,
σε όποιο πρόγραμμα γράφετε, ώστε να μη γράφετε κατά λάθος σε λάθος γλώσσα. Όταν αλλάζετε γλώσσα, η ένδειξη μεγαλώνει για μια στιγμή.

Κατεβάστε το **Glossa.exe** από τα [Releases](../../releases) και τρέξτε το. Δεν χρειάζεται εγκατάσταση.
Αν εμφανιστεί προειδοποίηση των Windows: «Περισσότερες πληροφορίες» → «Εκτέλεση οπωσδήποτε».
Το μενού εμφανίζεται στα ελληνικά όταν τα Windows είναι στα ελληνικά. Ετικέτες και χρώματα ρυθμίζονται στο `settings.json`, όπως περιγράφεται παραπάνω.
