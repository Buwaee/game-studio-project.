# Truth or Lies Noir

*A 2D noir interrogation game where the suspects are played by an AI.* Unity 6, school final project.

**Team Truth or Lies Noir**

| Member | Role |
| --- | --- |
| Efe Ali Işık | Game and Narrative Design |
| Ebrar Baha Özüpek | Game Development, Mechanics and Production |
| Eren Doğan | Art and UI |
| Muhammet Raşit Algan | Audio and QA |

## The pitch

You are the detective in Interrogation Room B at Precinct 4, in the rain-soaked port city of Vespera. The real estate tycoon Julian Vance was found dead in his locked office at the Silver Orchid Club (case file #409-B, "The Midnight Encore"). Each suspect has a lawyer on the way. You have five minutes to find the lie and call it out. A wrong accusation ends the interview.

- **3 suspects**, one is picked at random each game: Clara Vane, Marcus Thorne, Evelyn Cross.
- **Interrogate** by typing your own questions. In the online mode a large language model plays the suspect. Your partner, Det. Arthur "Artie" Miller, sends a hint by himself about every 90 seconds. If the model cannot answer, the hint is a prepared note and is labelled PREPARED NOTE.
- **Accuse** once the suspect has answered at least three questions. In the online mode you write what the lie is and what disproves it; in the offline mode you pick one of three evidence cards.
- **Win** by exposing the lie (screens LIE EXPOSED or CASE CLOSED). **Lose** by a wrong accusation (WRONG CALL) or when the 5 minutes run out (THE LAWYER ARRIVED).

Screens: the main menu has START, HOW TO PLAY, CREDITS and QUIT. The pause menu (PAUSE button or Esc) has RESUME, HOW TO PLAY, MAIN MENU and QUIT. The EN / TR button at the top right switches the interface, the case text, the prepared questions and answers, and the hints between English and Turkish.

Controls: Enter sends, 1-9 picks a prepared question (offline mode), Esc closes a window or pauses, M turns sound on or off.

## Play the Windows build

1. Extract the build zip.
2. Run `TruthOrLiesNoir.exe`.
3. Optional, for AI mode: the zip contains no API key. Get your own free key at https://aistudio.google.com/apikey and put an `openai_config.json` file next to `TruthOrLiesNoir.exe` (see "AI setup" below). Without a key the game plays in offline mode.

## Run it from source on a clean PC

1. Install [Unity Hub](https://unity.com/download) and then Unity **6000.3.27f2** (Unity 6.3 LTS). The only packages are Unity's built-in modules and `com.unity.ugui` 2.0.0 (uGUI and TextMeshPro). Nothing else to install.
2. Clone the repository (the URL really ends with a dot before `.git`):
   ```bash
   git clone https://github.com/Buwaee/game-studio-project..git game-studio-project
   ```
   On Windows, the local folder name must not end with a dot, so keep `game-studio-project` as the folder name.
3. In Unity Hub choose *Add project from disk* and select the folder that holds `Assets`, `Packages` and `ProjectSettings`. Open it with 6000.3.27f2 and wait for the first import.
4. Open `Assets/_Project/Scenes/Main_Interrogation.unity` and press Play. The game works now, with prepared questions (see the next section).
5. For the AI mode, add a key as described below.

To make your own Windows build use *File, Build Profiles, Windows, Build*. The scene is already in the build list. The build zip is a separate deliverable. The Windows build compiled with 0 errors. An AI test agent played it offline with real mouse and keyboard at 1920x1080 and 1366x768 and found no blocking error.

## The AI feature

The suspects, the partner's hints and the judge who decides whether an accusation is right are all played by a language model through a text API. The game talks to any **OpenAI-compatible Chat Completions** endpoint.

| Setting | Value |
| --- | --- |
| Default model | `gpt-6.2-astra` |
| Default endpoint | `https://api.openai.com/v1/chat/completions` |
| Settings file | `openai_config.json` next to the game (in the Unity editor: the project root) |
| Fallback | environment variable `OPENAI_API_KEY` |

**AI setup with a free Google Gemini key.** Get a key at https://aistudio.google.com/apikey, then create `openai_config.json` with:

```json
{
  "apiKey": "YOUR_KEY_HERE",
  "model": "gemini-3.5-flash-lite",
  "fallbackModel": "gemini-3.5-flash",
  "endpoint": "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions"
}
```

For the Windows build the file goes next to `TruthOrLiesNoir.exe`; in the Unity editor it goes in the project root.

**Setup.** Copy `openai_config.example.json` to `openai_config.json` and replace the placeholder `YOUR_KEY_HERE` in `apiKey` with your own key. You may also change `model` and `endpoint` to another OpenAI-compatible service. An optional `fallbackModel` field names a second model that is used when the first one runs out of quota (HTTP 429), for example `gemini-3.5-flash-lite` with `gemini-3.5-flash`. The file is listed in `.gitignore` and is never committed. The key is never written to the log. Instead of the file you can set the `OPENAI_API_KEY` environment variable.

```json
{
  "apiKey": "YOUR_KEY_HERE",
  "model": "gpt-6.2-astra",
  "endpoint": "https://api.openai.com/v1/chat/completions"
}
```

**Safety net.** If there is no key, or a suspect or judge call fails, the round becomes an *offline round* (if only a partner hint fails, a prepared note is shown and the round stays online): the game uses 13 prepared questions per suspect, prepared partner hints and evidence cards, so it can always be played to the end. Waiting is capped: the player never waits longer than 15 seconds for the model, one slow-down reply (HTTP 429 or 503) is retried once after 3 seconds, and the lawyer's clock stops while the game waits for the suspect or the judge. Prepared (offline) answers are marked on screen and are not presented as AI.

**What we tested (22 December 2026).** A team member played one full online round on the Windows build (suspect Marcus Thorne, won) on the Google Gemini free tier with `gemini-3.5-flash-lite`. The five calls (3 questions, 1 partner hint, 1 judge) took 898, 1488, 594, 4241 and 526 ms (average about 1.5 s) and used 2905 input and 148 output tokens in total. Nothing was paid. This is a single round, a small sample. The default OpenAI model was not measured. Earlier attempts that night fell back to offline mode because the free daily quota of one model (20 requests) was used up and another model timed out.

Automated flow tests in the Unity editor: 882 checks passed, 0 failed (460 at 1366x768 including a mock online server, 422 at 1920x1080).

## Unity version and packages

- Unity **6000.3.27f2** (Unity 6.3 LTS), 2D project, Built-in render pipeline.
- Packages: Unity built-in modules, `com.unity.ugui` 2.0.0 (uGUI, TextMeshPro).
- Namespace `GameStudio`. About 8,300 lines of C# in the project scripts.
- Interface languages: English (default) and Turkish. The EN / TR button switches the interface, the case text, the prepared questions and answers, and the hints. In the online mode the model is asked to answer in the chosen language; live Turkish answers have not been tested in the game.

## Known issues (state on 22 December 2026)

- In Turkish mode a live AI suspect may sometimes answer in English (live Turkish answers have not been tested).
- The LIE EXPOSED and CASE CLOSED result screens show the same subtitle.
- The game pauses when its window loses focus.
- Online play has been measured in one round only. No listening check of the sounds has been reported, and nobody outside the team has played it yet. Three Gemini AI agents tried an older offline build on 22 December; they asked for keyboard access to all buttons.
- Of Raşit's 20 sound files, 10 are used in the game; four more sounds are made in code. The original files are in `Audio_Source/`.
- The three suspect photos on the cards are AI-generated.

## AI use in this project

Most of the game code was written with AI help (Claude; Antigravity for the localization script and the first interface draft by Eren). Every script says so in its first line. The look of the interface is Eren's design; the main menu, how-to-play, pause and credits screens were coded by Claude in that look. Prepared questions, hints, keywords and win or lose epilogues were also AI-written; the case text and the suspects' facts come from Efe's Case Bible word for word. The suspect photos were generated with an image model. The prompt log and the report list every use. In the game, the credits screen repeats this.

## Third-party material

Unity 6 and TextMeshPro (Unity Technologies); Liberation Sans font bundled with TextMeshPro (SIL Open Font License 1.1); EmojiOne sample sprites included in TextMeshPro Essentials (provided by EmojiOne, https://www.emojione.com/; see their site for licensing terms). The source and licence of the sound files (Raşit) and of the interface artwork (Eren) are not documented in this repository.

## More documents

`Docs/PROMPTS.md` (the AI prompts of the game), `Docs/STORY_ADDITIONS.md` (what we added to Efe's case text), `Docs/TASKS.md` (task split). The final report and the prompt log are separate course deliverables.

---

# Appendix: Team setup and workflow notes

The sections below come from the project's original README. The part above introduces the game.

## Starter repository

Unity starter repository for a four-person school project. It contains the 2D interrogation scene (camera + game managers), the core gameplay scripts, the Unity project settings and the Git configuration. See `Docs/TASKS.md` for the task split.

| Setting | Value |
| --- | --- |
| Version control | Git / GitHub |

### First-time setup

1. Install version **6000.3.27f2** through [Unity Hub](https://unity.com/download). If you do not see the version in the Hub list, use the install link on the [official release page](https://unity.com/releases/editor/whats-new/6000.3.27f2).
2. In GitHub Desktop choose **File → Clone repository → URL** and clone `https://github.com/Buwaee/game-studio-project..git`.
3. Enter `game-studio-project` as the last folder name in the **Local path** field. The repository name on GitHub ends with a dot; the local folder name on Windows must not end with one.
4. In the **Projects** section of Unity Hub use the option to add an existing project from disk and select the main folder you cloned. The selected folder must contain `Assets`, `Packages` and `ProjectSettings`.
5. Open the project with **6000.3.27f2**. Wait for the first import to finish.
6. In the Project window, double-click the `Assets/_Project/Scenes/Main_Interrogation.unity` scene to open it. The scene has a 2D **Main Camera** and a **Managers** object that carries the game scripts. The scene is also added to the build list.

#### Files created on first open

On first open Unity may create missing default project settings and the `Packages/packages-lock.json` file. The first team member to open it should save the scene, check the `ProjectSettings` changes and the package lock file, and commit/push them. The other members should pull these changes before opening the project.

Local files such as `Library`, `Temp`, `Logs` and `UserSettings` are excluded by `.gitignore`.

If the course requires a different Unity version, the team should agree on that version first. One person should make the version change and share the files Unity generates; changing only the version number in `ProjectVersion.txt` does not convert the project to another version.

### How will the four of us work?

- Everyone uses their own GitHub account and accepts the collaborator invitation for this repo.
- Before starting work, get the latest changes with **Fetch origin / Pull origin** in GitHub Desktop.
- Open a separate branch for each task, such as `feature/player-movement` or `feature/main-menu`.
- Commit with a message that describes the change and send it with **Push origin / Publish branch**.
- Open a Pull Request on GitHub. After someone on the team has checked the changes, merge them into `main`. This is the recommended way of working; mandatory branch protection is not enabled in this setup.
- Agree on who does what before working on the same scene or prefab at the same time.
- As far as possible, move or rename files and folders in Unity's Project window, so the related `.meta` files move with them.

### Which files go into Git?

| File / folder | Added to Git? |
| --- | --- |
| `Assets/` and the assets' `.meta` files | Yes |
| `Packages/` and `packages-lock.json` | Yes |
| `ProjectSettings/` | Yes |
| `.gitignore`, `.gitattributes`, `README.md` | Yes |
| `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/` | No |
| `Build/`, `Builds/` and files generated automatically by the IDE | No |

Do not delete `.meta` files or exclude them in bulk; Unity tracks asset references with the GUIDs in these files.

### Shared project settings

- **Asset Serialization:** Force Text
- **Version Control:** Visible Meta Files
- **Root namespace for new C# files:** GameStudio
- Line endings of text files are managed by `.gitattributes`.
- Check the size of large models, sounds or videos before adding them. If Git LFS is needed, configure it as a team before committing the files for the first time.

### Setup verification of the starter project (old note)

This note applies only to the starter project of 4 November; for the current state see the "Known issues" section above. On that date the JSON/YAML files, in-scene references, asset GUID matches, the build scene entry and the Git ignore rules had been checked statically; no open in Unity Editor, Play Mode or build test had been done.

### References

- [Unity 6000.3.27f2 release page](https://unity.com/releases/editor/whats-new/6000.3.27f2)
- [Unity project folders](https://docs.unity.com/en-us/engine/6000.0/manual/get-started/project-configuration/default-directories)
- [Unity version control](https://docs.unity3d.com/6000.3/Documentation/Manual/Versioncontrolintegration.html)
- [GitHub Unity .gitignore template](https://github.com/github/gitignore/blob/main/Unity.gitignore)
- [GitHub Flow](https://docs.github.com/en/get-started/using-github/github-flow)
