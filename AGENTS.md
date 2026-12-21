# Project instructions for AI assistants — Truth or Lies Noir

This file is written for the code assistants everyone on the team uses (Claude Code, Codex, Cursor, Gemini CLI, Copilot, etc.). An assistant that opens the project should read it first.

## 1. First find out who you are working with

The team is 4 people. At the start of the chat, ask the user **which team member they are**, then focus only on that person's tasks:

| Person | Role | Tasks |
| --- | --- | --- |
| Efe | Game and narrative design, prompts | `Docs/TASKS.md` → "Efe" |
| Baha | Development, mechanics, Git, build | `Docs/TASKS.md` → "Baha", details: `Docs/PROGRESS_BAHA.md` |
| Eren | Art and interface (`UIManager`) | `Docs/TASKS.md` → "Eren" |
| Raşit | Audio (Suno) and testing (QA) | `Docs/TASKS.md` → "Raşit" |

Reading order: this file → `Docs/TASKS.md` (task split + contract between people) → `README.md` (setup) → the files for the person's own work.

## 2. What is the game?

A 2D noir detective / visual novel for PC. Within 5 minutes (until the lawyer arrives), the player finds the **single contradiction** in the story of a suspect played by an LLM and writes it as the accusation. The partner detective (also an LLM) gives a hint every 90 seconds. Losing: time runs out or a wrong accusation. A separate LLM "judge" call rates the accusation YES/NO; if there is no API, keyword matching takes over.

## 3. Technical contract (ask the team before changing it)

- Unity **6000.3.27f2**, 2D, Built-in render pipeline, uGUI + TextMeshPro.
- Main scene: `Assets/_Project/Scenes/Main_Interrogation.unity`.
- Code: `Assets/_Project/Scripts/`, namespace `GameStudio`.
  - `GameManager` — states (CaseFile, Interrogating, Won, Lost), timer, events, `SubmitQuestion` / `SubmitAccusation`.
  - `Debug/DebugChatUI` — developer test tool (IMGUI, F1 hides it, only in the editor/development build). The game interface is Eren's `UIManager`.
  - `ApiManager` — OpenAI-compatible Chat Completions request (40 s timeout, capped at 15 s while the player waits, one retry on 429/503, optional `fallbackModel` on 429).
  - `PromptManager` — suspect selection, conversation history, suspect/partner/judge prompts.
  - `ApiConfig` — reads the key from `openai_config.json` or the `OPENAI_API_KEY` environment variable.
  - `SuspectProfile`, `PartnerProfile` — ScriptableObjects filled in by Efe (`Assets/_Project/Data/`).
- The interface subscribes to `GameManager` events; do not move game logic into the interface. The full contract is in the table in `Docs/TASKS.md`.
- Put this line at the top of every new script you write: `// Written with AI assistance (<tool>); to be reviewed by <person>.` Comments and docs are in English.

## 4. Strict rules

- **The API key never goes into the repo.** The key stays in the `openai_config.json` file in the project root (listed in `.gitignore`). Example: `openai_config.example.json`. Do not print the key in the chat, log it or embed it in code. The user pastes the key themselves.
- For free testing, a Google AI Studio (Gemini) key also works; in `openai_config.json`, `endpoint` = `https://generativelanguage.googleapis.com/v1beta/openai/chat/completions`, `model` = `gemini-3.5-flash-lite`, `fallbackModel` = `gemini-3.5-flash`. The code does not change.
- The repo is public: do not commit **student numbers, personal information or email addresses**.
- Git flow: do not write directly to `main`. Each task is on its own `feature/<short-name>` branch and merged with a Pull Request. Do not commit without the user's approval.
- Do not change files in someone else's area (e.g. Efe's assets, Eren's `UIManager`); if it is needed, tell the user so they can talk to that person.
- Conflicts in scene (`.unity`) and prefab files are hard to resolve: two people should not work on the same scene at the same time; warn the user if you are going to touch the scene.
- AI-generated images/sounds that go into the game are listed (for the submission disclosure) — it is on Eren's and Raşit's task lists.
- `openai_config.json` does not go into the build/submission zip.

## 5. Definition of done

If code changed: 0 compile errors in Unity and the related flow tried in Play Mode. A test that was not run is not reported as "done"; write clearly what was tried and what was not. Progress is marked in the files under `Docs/`.
