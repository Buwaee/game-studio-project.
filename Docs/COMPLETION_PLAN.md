# Completion Plan — Truth or Lies Noir

Date: 2026-12-14. Goal: bring the game in the GDD to a submittable state. This plan covers all the work without regard to the task split; content from the team (Efe's texts, Eren's images, Raşit's sounds) is put in place when ready.

Status marks: `[ ]` not started · `[~]` in progress · `[x]` done

## Why this order

- The submission zip has no API key; whoever opens the game will most likely play without a key.
- The free Gemini quota is unreliable (on 2026-12-14 all models timed out).
- The test interface (`DebugChatUI`) does not work in a release build; right now the build has no interface at all.

So the offline dialogue mode, described as a "backup" in the GDD, counts as required work.

## Design decisions

- **One case, three suspects:** the Julian Vance murder written by Efe (Silver Orchid Club, Vespera; file #409-B). The killer is fixed: Evelyn Cross. In Clara Vane's and Marcus Thorne's rounds the goal is not to catch the killer but the suspect's lie. Each game one of the three suspects comes at random; the same suspect does not come twice in a row.
- **The contradiction rests on something the player can see:** the case file has evidence notes. Something the suspect says contradicts one of these notes. The player gets the statement in the interrogation and writes the contradiction in the accusation.
- **The case file** can be reopened during the interrogation.
- **Online mode:** free text, LLM suspect, LLM partner, LLM judge (existing).
- **Offline mode:** if there is no key or the suspect call fails, the game switches to offline permanently. The player picks from prepared questions (questions unlock each other), the partner gives prepared hints in order, the accusation is made from prepared options.
- **Timer:** stops while waiting for the suspect's answer and while the accusation is being rated (a slow API should not eat the player's time).
- **Tension:** the suspect's mood (calm / tense / cornered) is reported to the interface; the interface shows it with shake and colour.
- **Language:** all in-game text is English (the GDD and prompts are English, the keyword backup is English). Code comments are in English.
- **The interface is built in code** (uGUI + TextMeshPro); no Canvas is laid out by hand in the scene. The game does not break if portraits and sounds are empty.

## Work list

1. [x] Core: offline mode, timer pause, mood, restart (`GameManager`, `PromptManager`, `SuspectProfile`)
2. [x] Content: 3 suspects + partner (prompts, evidence, offline questions, hints, accusation options), prompt document
3. [~] Interface (written, compiled; Play Mode trial pending): `UIManager` — case file, three panels, timer, question options, accusation, win/lose, play again
4. [x] Scene wiring: suspects into `PromptManager`, EventSystem, TMP resources
5. [~] Audio (written, compiled; not listened to): ambience and effects (sounds made in code if there is no file), volume setting
6. [~] Visuals (placeholders drawn in code are ready; real portraits and background awaited): background and portraits (silhouettes drawn in code until they arrive)
7. [~] Play Mode trial: a full offline round was done (21 December, three suspects); a full online round could not be done (the AI service did not answer)
8. [~] Windows build (done, 0 errors; one online round played on 22 December), trial in a clean folder, submission note

## Log

- **2026-12-14:** Plan written, `feature/full-game` branch opened. 1 and 2 started.
- **2026-12-14 (continued):** The core (offline mode, timer pause, mood, restart) was written and 8 fixes were applied after review. The three suspects and the partner of the first case were written (being replaced with Efe's case on 21 December) and wired into the scene; the prompts are in `Docs/PROMPTS.md`. `UIManager` (interface built in code) and `AudioManager` (sounds made in code) written. TextMeshPro resources imported. All scripts compiled together with 0 errors, 0 warnings. **Not tried:** no flow was run in Play Mode; the look of the interface, the sounds and the suspects' behaviour with a real LLM were not verified.

- **2026-12-21:** By Padawan's decision, the game's case is now the one in Efe's "Case Bible & AI Character Guide" document. Efe's text is used verbatim; the extra texts written to make the game work are kept separately in `Docs/STORY_ADDITIONS.md`. Rounds with prepared questions (offline) were played start to finish in Unity with Clara, Marcus and Evelyn; correct card, wrong card and time running out gave the correct result for all three. What came up in the trial was fixed: on a judge error the typed sentence does not win and the evidence cards open, if the online hint does not arrive a prepared hint is given, the partner's name is read in full. The last fix, for dropping to offline while waiting for a hint and for the API becoming invalid within a round, was tried in Unity on a test copy of the project with a fake local server and passed; the result screens of a typed accusation and the connection dropping mid-round also passed the same way (this only shows the code flow, not the quality of the AI's answers). **Not tried:** a full round with real AI and the judge decision (the service first returned 503, then 429; the last four attempts were all 429, the type of limit is unknown; only one answer each was received from Clara and Marcus), checking the sounds by ear, Windows build.

## Where to put sound and image files

- Sound: under `Assets/_Project/Resources/Audio/` with these names (any extension): `ambient_room`, `music_tension`, `sfx_tick`, `sfx_message`, `sfx_reply`, `sfx_hint`, `sfx_accuse`, `sfx_rattled`, `sfx_warning`, `sfx_win`, `sfx_lose`, `sfx_error`. A sound with no file is made in code.
- Background: `Assets/_Project/Resources/Art/Background_Room` (Sprite). If missing, the room drawn in code is used.
- Portrait: the `portrait` field of each `SuspectProfile` asset. If empty, a silhouette is shown.
