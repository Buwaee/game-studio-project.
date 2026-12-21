// Written with AI assistance (Claude); to be reviewed by Baha.
// The menu part of UIManager: opening and closing the main menu, pause, how to play and credits screens,
// Esc and Enter behavior, refreshing texts on TR/EN language change. The screens' own drawing is in
// the UI/Screens folder, game logic is in GameManager (only SetPaused and RestartGame are called here).

using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameStudio
{
    public partial class UIManager
    {
        private enum MenuKind { None, Main, Pause, HowTo, Credits }

        // Key bindings of the labels (all refresh when the language changes).
        private readonly LocBinder loc = new LocBinder();

        private MenuKind menu = MenuKind.None;
        private MenuKind howToReturn = MenuKind.Main; // where BACK from "How to play" returns: Main or Pause

        private MainMenuScreen mainMenuScreen;
        private PauseScreen pauseScreen;
        private HowToPlayScreen howToScreen;
        private CreditsScreen creditsScreen;

        private bool MenuOpen { get { return menu != MenuKind.None; } }

        // Is the game hidden behind? Main menu, credits and "how to play" opened from the main menu are full screen;
        // during pause the game stays visible behind, dimmed.
        private bool GameHiddenByMenu
        {
            get { return menu == MenuKind.Main || menu == MenuKind.Credits || (menu == MenuKind.HowTo && howToReturn == MenuKind.Main); }
        }

        private void BuildMenus(Transform root)
        {
            mainMenuScreen = new MainMenuScreen(root, loc, UIKit.WithClick(OnStartClicked), UIKit.WithClick(OpenHowToFromMenu), UIKit.WithClick(OpenCredits), UIKit.WithClick(QuitGame));
            pauseScreen = new PauseScreen(root, loc, UIKit.WithClick(ResumeFromPause), UIKit.WithClick(OpenHowToFromMenu), UIKit.WithClick(OnMainMenuFromPause), UIKit.WithClick(QuitGame));
            howToScreen = new HowToPlayScreen(root, loc, UIKit.WithClick(CloseHowTo));
            creditsScreen = new CreditsScreen(root, loc, UIKit.WithClick(OnCreditsBack), () => gm != null ? gm.ConnectedModelName : null);
            mainMenuScreen.Root.SetActive(false);
            pauseScreen.Root.SetActive(false);
            howToScreen.Root.SetActive(false);
            creditsScreen.Root.SetActive(false);
        }

        private void ShowMenu(MenuKind kind)
        {
            menu = kind;
            if (kind != MenuKind.None)
            {
                ReleaseMainInput();
            }
            ApplyMenuVisibility();
            RefreshLocks();
        }

        private void ApplyMenuVisibility()
        {
            if (mainMenuScreen == null || shakeRoot == null) return;

            bool hidden = GameHiddenByMenu;
            AudioManager.MenuVisible = hidden; // menu music looks at this
            shakeRoot.gameObject.SetActive(!hidden);
            if (hidden)
            {
                flashAlpha = 0f;
                shakeRoot.anchoredPosition = Vector2.zero;
            }
            mainMenuScreen.Root.SetActive(menu == MenuKind.Main);
            pauseScreen.Root.SetActive(menu == MenuKind.Pause);
            howToScreen.Root.SetActive(menu == MenuKind.HowTo);
            creditsScreen.Root.SetActive(menu == MenuKind.Credits);
            if (menu == MenuKind.Credits) creditsScreen.RefreshModel();
        }

        // At the end of ShowState: pause only makes sense during the interrogation; it closes if the game is over or the round was reset.
        private void OnGameStateShownForMenus(GameState newState)
        {
            bool pauseOpen = menu == MenuKind.Pause || (menu == MenuKind.HowTo && howToReturn == MenuKind.Pause);
            if (pauseOpen && newState != GameState.Interrogating)
            {
                menu = MenuKind.None;
                howToReturn = MenuKind.Main;
            }
            ApplyMenuVisibility();
        }

        // ---- Buttons ----

        private void OnStartClicked()
        {
            if (menu != MenuKind.Main) return;
            screenError = null;
            stateShownTime = Time.unscaledTime; // so the same Enter does not trigger "begin" on the case file
            ShowMenu(MenuKind.None);
            RefreshScreenErrors();
        }

        private void OpenHowToFromMenu()
        {
            if (menu != MenuKind.Main && menu != MenuKind.Pause) return;
            howToReturn = menu;
            ShowMenu(MenuKind.HowTo);
        }

        private void CloseHowTo()
        {
            if (menu != MenuKind.HowTo) return;
            ShowMenu(howToReturn);
        }

        private void OpenCredits()
        {
            if (menu != MenuKind.Main) return;
            ShowMenu(MenuKind.Credits);
        }

        private void OnCreditsBack()
        {
            if (menu != MenuKind.Credits) return;
            ShowMenu(MenuKind.Main);
        }

        private void OpenPause()
        {
            if (gm == null || state != GameState.Interrogating || AnyDialogOpen) return;
            gm.SetPaused(true); // timers, hint timer, offline answer delay and tick sound stop
            ShowMenu(MenuKind.Pause);
        }

        private void ResumeFromPause()
        {
            if (menu != MenuKind.Pause) return;
            if (gm != null) gm.SetPaused(false);
            pendingFocus = true;
            ShowMenu(MenuKind.None);
        }

        // MAIN MENU from pause: the round is abandoned (a new case is prepared); a late answer from the old round is dropped in GameManager.
        private void OnMainMenuFromPause()
        {
            if (gm != null)
            {
                gm.SetPaused(false);
                gm.RestartGame();
            }
            howToReturn = MenuKind.Main;
            ShowMenu(MenuKind.Main);
        }

        // MAIN MENU button on the case file and result screens.
        private void OnMainMenuFromScreen()
        {
            if (menu != MenuKind.None || gm == null) return;
            if (state != GameState.CaseFile)
            {
                gm.RestartGame(); // from the result screen: a new round is prepared
            }
            howToReturn = MenuKind.Main;
            ShowMenu(MenuKind.Main);
        }

        // ---- Keyboard ----

        // Esc order: an open window closes first; if there is no window it pauses during the interrogation. In menus it goes one step back.
        private void HandleEscape()
        {
            switch (menu)
            {
                case MenuKind.Pause:
                    ResumeFromPause();
                    return;
                case MenuKind.HowTo:
                    CloseHowTo();
                    return;
                case MenuKind.Credits:
                    OnCreditsBack();
                    return;
                case MenuKind.Main:
                    return;
            }

            if (accuseDialog.activeSelf)
            {
                CloseAccuseDialog();
            }
            else if (caseOverlay.activeSelf)
            {
                CloseCaseOverlay();
            }
            else if (state == GameState.Interrogating)
            {
                OpenPause();
            }
        }

        private void HandleMenuKeys()
        {
            if (menu == MenuKind.Main && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                OnStartClicked();
            }
        }

        // ---- Language change ----

        private void OnLanguageChanged(GameLanguage language)
        {
            if (!CanHandleEvents()) return;

            loc.Refresh();
            if (gm != null) ApplyMood(gm.CurrentMood, false);

            // The known error message left on screen should also show in the new language (as in Eren's update).
            if (!string.IsNullOrEmpty(screenError)) screenError = LocalizationManager.Retranslate(screenError);
            if (!string.IsNullOrEmpty(dialogError)) dialogError = LocalizationManager.Retranslate(dialogError);
            if (!string.IsNullOrEmpty(screenError)) RefreshScreenErrors();

            // If the language changes during the interrogation: chat lines and hints (if prepared text) are translated to the new language;
            // the question list and accusation cards are rebuilt in the new language. The timer and asked questions stay in GameManager, untouched.
            SuspectProfile suspect = gm != null ? gm.CurrentSuspect : null;
            if (!string.IsNullOrEmpty(lastAccusation)) lastAccusation = SuspectText.Retranslate(suspect, lastAccusation);
            RetranslateChatAndHints(suspect);

            FillCaseFile(caseFileView, true);
            FillCaseFile(overlayView, false);
            if (state == GameState.Interrogating)
            {
                FillSuspectHeader();
                if (gm != null) RebuildChoices(gm.CurrentChoices);
            }
            if (state == GameState.Won || state == GameState.Lost) FillResult();

            if (accuseDialog.activeSelf)
            {
                int keepSelected = selectedOption;
                ConfigureAccuseDialog(); // rebuilds the cards in the new language (the mode stays the same), does not touch typed text
                if (usesOptions && keepSelected >= 0 && keepSelected < optionButtons.Count) SelectOption(keepSelected);
                RefreshAccuseDialog();
            }
            NoirUI.RefreshUpperCase(transform); // so headings with the same raw text (partner name) get the new language's uppercase
            shownDots = -1;
        }

        // Translates previously shown chat lines and hints into the new language.
        // Only PREPARED texts (prepared question/answer, prepared hint, accusation card) are translated; the answer written by the AI
        // and text typed by the player stay as they are. System and error lines are translated from the fixed translation table.
        private void RetranslateChatAndHints(SuspectProfile suspect)
        {
            for (int i = chatLines.Count - 1; i >= 0; i--)
            {
                ChatLine line = chatLines[i];
                if (line.body == null)
                {
                    chatLines.RemoveAt(i); // the old line was dropped
                    continue;
                }

                if (line.kind == ChatKind.System || line.kind == ChatKind.Error)
                {
                    line.text = LocalizationManager.Retranslate(line.text);
                }
                else
                {
                    line.text = SuspectText.Retranslate(suspect, line.text);
                    if (line.speaker != null)
                    {
                        line.speaker.text = line.kind == ChatKind.Accusation ? LocalizationManager.Get("ui_your_accusation")
                            : line.kind == ChatKind.Detective ? LocalizationManager.Get("ui_you")
                            : SuspectDisplayName();
                    }
                }
                line.body.text = line.text;
            }

            for (int i = 0; i < hintTexts.Count && i < hintRaw.Count; i++)
            {
                if (hintTexts[i] == null) continue;
                hintRaw[i] = SuspectText.Retranslate(suspect, hintRaw[i]);
                hintTexts[i].text = "“" + hintRaw[i] + "”";
            }
        }
    }
}
