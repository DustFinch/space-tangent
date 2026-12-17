# Translating SpaceTangent

Open **Settings** using the sliders at the bottom of the navigation rail.
The first menu lists languages by their own names. Changing the language keeps
the current simulation running. If you are watching a journey, choose **Explore
from here**, switch languages in Settings and choose **Resume route**.

The first run uses the operating system locale. The manual choice is stored as
a short code in a separate file beside the ΔT settings, outside saved scenes.
An unsupported system language falls back to English. For a test run, put
`--language pt-PT` before the `--` separator or set `SPACETANGENT_LANGUAGE`.
An explicit argument takes priority. Starting with an override leaves the
saved preference alone until you choose a language in the menu.

## Identifiers

Use the first column in SpaceTangent. The Godot column shows how the application
sets the engine locale. The last column is a reference for distribution tools.
All 25 choices work offline without a store account or SDK.

| App | Menu | Godot | Steamworks API |
| --- | --- | --- | --- |
| `en` | English | `en` | `english` |
| `ru` | Русский | `ru` | `russian` |
| `uk` | Українська | `uk` | `ukrainian` |
| `de` | Deutsch | `de` | `german` |
| `fr` | Français | `fr` | `french` |
| `it` | Italiano | `it` | `italian` |
| `es` | Español (España) | `es` | `spanish` |
| `es-419` | Español (Latinoamérica) | `es_419` | `latam` |
| `pt-BR` | Português (Brasil) | `pt_BR` | `brazilian` |
| `pt-PT` | Português (Portugal) | `pt_PT` | `portuguese` |
| `pl` | Polski | `pl` | `polish` |
| `tr` | Türkçe | `tr` | `turkish` |
| `cs` | Čeština | `cs` | `czech` |
| `hu` | Magyar | `hu` | `hungarian` |
| `zh-Hans` | 简体中文 | `zh_Hans` | `schinese` |
| `zh-Hant` | 繁體中文 | `zh_Hant` | `tchinese` |
| `ja` | 日本語 | `ja` | `japanese` |
| `ko` | 한국어 | `ko` | `koreana` |
| `th` | ไทย | `th` | `thai` |
| `vi` | Tiếng Việt | `vi` | `vietnamese` |
| `id` | Bahasa Indonesia | `id` | `indonesian` |
| `hi` | हिन्दी | `hi` | — |
| `bn` | বাংলা | `bn` | — |
| `ar` | العربية | `ar` | `arabic` |
| `ur` | اردو | `ur` | — |

For instance, `es_MX` selects `es-419`, `pt_PT` selects `pt-PT`, and `zh_TW`
selects `zh-Hant`. An explicit Chinese script wins over the territory.
Use the complete Portuguese code. A bare `pt` in the application defaults to
Brazilian Portuguese, whereas the Steam Web API uses `pt` for Portugal.

The [Steamworks language table](https://partner.steamgames.com/doc/store/localization/languages)
lists Hindi, Bangla and Urdu as game language options without API codes.
Arabic has a game language setting even where the client UI lacks that choice.

## Suggest a correction

1. Reproduce the issue in the application. Note the language, panel or journey,
   chapter, window size and scaling. For right-to-left layouts, include the
   nearby designation or number. Remove private names and paths from screenshots.
2. Find the English message in
   [the catalogues](../../src/SpaceTangent.Application/Localization).
   Edit the same key in the corresponding UTF-8 JSON file for your locale.
   `interface` contains workspace actions and feedback. `astronomy` includes
   calendars, observing tools and the guide. `journeys` includes cards, playback
   controls, chapter titles, captions and warnings.
3. Preserve named parameters such as `{count}` and `{angle}`. Reorder them as
   needed. Keep the line breaks and any spaces next to a value supplied by the
   application. Leave keyboard shortcuts, file paths and date entry patterns
   usable. Avoid invisible direction marks. The formatter isolates values in
   right-to-left sentences.
4. Check the context. Keep an estimate or illustration distinct from a measured
   quantity. Aim for a short first sentence in a caption. Check the caption at
   the actual playback speed, then pause and read the complete chapter text.
   Chinese and Japanese age displays use units of 100 million years.
5. For a sky name, consult [the name index](SKY_NAMES.md). Edit a regional
   override only where there is an established name. Keep the object ID intact.
   A sky culture, a catalogue designation, a user's bookmark and an imported
   description each retain their own spelling.
6. Describe the reason for the change in your pull request. Say whether a native
   speaker has reviewed the wording and which screens they checked. Technical
   validation alone cannot establish idiom or astronomical usage.

Whole object counts use the forms in
[LanguagePack](../../src/SpaceTangent.Application/Localization/LanguagePack.cs).
Review the numbers 0, 1, 2, 4, 11, 21 and 100. If a translation legitimately
matches English, for example a scientific symbol, record just that key and
language in [the shared wording list](../../scripts/testing/unchanged-text.json).
Remove the entry if the translation changes.

## Checks

From the repository root, run the text checks and the application tests.

```powershell
python -X utf8 -B -m unittest discover -s scripts/testing -p 'test_*text.py'
dotnet test tests/SpaceTangent.Application.Tests -c Release --filter FullyQualifiedName~LocalizationTests
```

The Python checks validate the message inventory, fields, count forms, shipped
font coverage and shared wording. The application tests exercise all 600 ordered
changes of language. The [headless startup job](../../scripts/ci/godot-smoke.ps1)
switches representative scripts in Godot and expands guide paragraphs to stress
wrapping at a narrow width.

For release testing, use a Windows checkout with the original science satellites,
Earth textures, Halley, reconstructed New Horizons data and all seven gallery
routes available. Supply a verified data profile for those inputs. The following
command runs on isolated desktops and writes a new evidence directory.

```powershell
./scripts/testing/locale-matrix.ps1 -Godot $engine -DataProfile $profile -OutputDirectory $results
```

Use `-Languages @('ar','ur')` for a targeted run. Inspect `results.json`, the
per-language logs and the images under `captures`. The runner exercises ten
sections at multiple window sizes, types and selects mixed Unicode text, samples
each route at its midpoint, then checks Jason-1, the full Moon, clocks, cameras
and ΔT across add-on reload. For a full language review, also watch complete
routes and test composition and candidate selection with the native input method.
