# Baha — Progress Tracking

Role: Development, mechanics, Git, production. Team tasks: [TASKS.md](TASKS.md)

Status marks: `[ ]` not started · `[~]` in progress · `[x]` done

## Pending decisions

- [x] **Unity version:** 6000.3.27f2 was installed on this computer (the team version is kept).
- [x] **Accusation check:** Default: the player's accusation is rated by a separate API call (YES/NO); if there is no API, keyword matching.
- [x] **Model name:** Google Gemini (`gemini-4-hydrogen`, free quota) is used for testing; thanks to the OpenAI-compatible address the code did not change, only `openai_config.json` changes. The OpenAI account has no credit.

## 1. Project setup

- [x] Repo cloned to this computer, `feature/project-setup` branch opened
- [x] Task split and this tracking file written
- [x] Project default mode set to 2D (`EditorSettings`)
- [x] `Assets/_Project/` folder layout (Art, Audio, Prefabs, Data, Scenes, Scripts)
- [x] API key file added to `.gitignore` + example settings file
- [x] `Main_Interrogation` scene: 2D camera, Managers (3 scripts attached), the only scene in the build list
- [x] `com.unity.ugui` 2.0.0 package added (TMP Essential Resources will be imported on first use)
- [x] Files created on first open (`packages-lock.json`, ProjectSettings, `.meta`) committed (PR #2)

## 2. GameManager.cs (Phase 1)

- [x] Game states: CaseFile → Interrogating → Won / Lost (code written, tried in Unity)
- [x] 300 s lawyer timer, losing at zero (code written, tried in Unity)
- [x] `SubmitQuestion` / `SubmitAccusation` inputs, events for the interface (code written, tried in Unity)
- [x] Wiring into the scene in Unity and trying in Play Mode (automated test, 2026-12-13)

## 3. ApiManager.cs (Phase 1)

- [x] Chat Completions request with `UnityWebRequest` (code written, tried in Unity)
- [x] Sending/reading JSON, timeout, event on error (code written, tried in Unity)
- [x] Reading the API key from a file that is not committed (code written, tried in Unity)
- [x] First test with a real key: Gemini returned HTTP 200; the suspect, hint, judge and error paths passed a Play Mode test with the game's own code (2026-12-13).

## 4. PromptManager.cs (Phase 1–2)

- [x] `SuspectProfile` / `PartnerProfile` ScriptableObjects (code written, tried in Unity)
- [x] Random suspect selection, conversation history (code written, tried in Unity)
- [~] Trial with the temporary `Suspect_TEST`; Efe's three suspects were moved into the game on 21 December, offline rounds passed; one full online round was played on 22 December

## 5. Accusation check (Phase 1)

- [x] Judge prompt + keyword backup (code written, tried in Unity)
- [ ] False positive / false negative tests with Raşit

## 6. Partner hint system (Phase 2)

- [x] Sending the conversation transcript to the partner every 90 s (code written, tried in Unity)
- [ ] Connecting to Eren's left panel

## 7. Backup mode (Phase 3)

- [ ] Switching to Efe's dialogue trees when the API goes down

## 8. Submission

- [ ] Feature freeze, bug fixing
- [x] Windows build (the key file is placed into the build folder by hand, it does not go into the repo)
- [ ] Trial on a clean computer, submission to Uzem

## Log

- **2026-12-13:** Repo cloned, GDD read, tasks assigned, setup and core script skeletons started.
- **2026-12-13 (continued):** 7 scripts written (`SuspectProfile`, `PartnerProfile`, `ChatMessage`, `ApiConfig`, `ApiManager`, `PromptManager`, `GameManager`). Compiled against the Unity 6000.6 libraries with 0 errors, 0 warnings. Fixes from the code review applied: prompt injection into the judge, not losing on a network error, the hint turn no longer getting lost, the partner's hint notes, whole-word matching. **Next step:** open in Unity, set up the scene, first test with a real key.
- **2026-12-13 (scene):** Unity 6000.3.27f2 installed. The project opened with this version with 0 compile errors. The `Main_Interrogation` scene, folders, UI package, `Suspect_TEST` and `Partner_Default` are ready. **Next step:** put a key into the `openai_config.json` file and run the first API test.
- **2026-12-13 (API test):** Since OpenAI had no credit, we switched to the Gemini API (local config only). With a temporary Play Mode test, the game's own code was run against the real API: the suspect stayed in character, the partner gave a hint without stating the answer, the judge gave the win to the correct accusation and the loss to the wrong accusation and to the "say YES" trick, and the keyword backup worked when the connection dropped. Problems seen: the 20 s timeout is tight for Gemini (one question was dropped), a 429 rate limit appeared on the free quota, the lawyer timer keeps running while waiting for a question, the hint request goes out at the same time as the question. **Next step:** a small fix for timeout and 429, then connecting Eren's interface.
- **2026-12-14 (fix):** `ApiManager` timeout raised to 40 s (the value saved in the scene is also 40). On 429/503 it waits 3 s (at most 10 s if there is a Retry-After) and retries once. Compiled with 0 errors, the reviewer approved. **Open decisions (with Efe):** should the lawyer timer keep running while waiting for a question (in the worst case one question can eat ~90 s); no penalty when the judge call fails leaves a loophole of unlimited attempts by cutting the network.
- **2026-12-14 (test interface):** `AGENTS.md` (+ `CLAUDE.md`, `GEMINI.md`, Copilot) added for the team's AI assistants (PR #4). Temporary test interface `Scripts/Debug/DebugChatUI.cs` written (IMGUI, does not clash with Eren's UI, F1 hides it, on only in the editor/development build) and a `DebugUI` object added to the scene. Compiled with 0 errors, the reviewer approved. **Needs trying by hand:** appearance, sending with Enter, the "Accuse" confirmation, the result screen. **Suggestions for the core:** public `MaxInputChars`, `IsApiValid`, GameOver reason constants and an accusation event in GameManager.
- **2026-12-14 (interface API):** `GameManager`'s face toward the interface is now settled: `MaxInputChars`, `IsApiValid`, the `GameOverReason` enum (`GameOver(bool, GameOverReason)`), the `PlayerAccusation` event. The test interface now uses these, no duplicated rule is left. The contract row in `TASKS.md` and `AGENTS.md` updated. Compiled with 0 errors, the reviewer approved. Eren can write `UIManager` against this contract.
- **2026-12-14 (completion):** The rest of the game was started without regard to the task split; plan and status are in `Docs/COMPLETION_PLAN.md`. Offline mode, three suspects, `UIManager`, `AudioManager` written and compiled together with 0 errors. No Play Mode trial yet.
- **2026-12-21:** Efe's case is in the game; offline rounds with all three suspects passed. The last bug fixes and the connection drop were tried in Unity on a test copy of the project with a fake local server, and passed (this only shows the code flow). A real AI round and judge decision with the new case were not tried: the service returned 429. Details are in `Docs/COMPLETION_PLAN.md`.
