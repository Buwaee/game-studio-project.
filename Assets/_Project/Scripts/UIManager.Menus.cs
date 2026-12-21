// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// UIManager'ın menü kısmı: ana menü, duraklatma, nasıl oynanır ve yapımcılar ekranlarının açılıp kapanması,
// Esc ve Enter davranışı, TR/EN dil değişiminde yazıların yenilenmesi. Ekranların kendi çizimi
// UI/Screens klasöründe, oyun mantığı GameManager'dadır (burada yalnız SetPaused ve RestartGame çağrılır).

using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameStudio
{
    public partial class UIManager
    {
        private enum MenuKind { None, Main, Pause, HowTo, Credits }

        // Etiketlerin anahtar bağları (dil değişince hepsi yenilenir).
        private readonly LocBinder loc = new LocBinder();

        private MenuKind menu = MenuKind.None;
        private MenuKind howToReturn = MenuKind.Main; // "Nasıl oynanır"dan GERİ nereye döner: Main ya da Pause

        private MainMenuScreen mainMenuScreen;
        private PauseScreen pauseScreen;
        private HowToPlayScreen howToScreen;
        private CreditsScreen creditsScreen;

        private bool MenuOpen { get { return menu != MenuKind.None; } }

        // Oyun arkada gizli mi? Ana menü, yapımcılar ve ana menüden açılan "nasıl oynanır" tam ekrandır;
        // duraklatmada oyun karartılmış olarak arkada görünür kalır.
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
            AudioManager.MenuVisible = hidden; // menü müziği buna bakar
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

        // ShowState sonunda: duraklatma yalnız sorguda anlamlıdır; oyun bittiyse ya da tur sıfırlandıysa kapanır.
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

        // ---- Düğmeler ----

        private void OnStartClicked()
        {
            if (menu != MenuKind.Main) return;
            screenError = null;
            stateShownTime = Time.unscaledTime; // aynı Enter dava dosyasındaki "başla"yı tetiklemesin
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
            gm.SetPaused(true); // sayaçlar, ipucu zamanlayıcısı, çevrim dışı cevap gecikmesi ve tik sesi durur
            ShowMenu(MenuKind.Pause);
        }

        private void ResumeFromPause()
        {
            if (menu != MenuKind.Pause) return;
            if (gm != null) gm.SetPaused(false);
            pendingFocus = true;
            ShowMenu(MenuKind.None);
        }

        // Duraklatmadan ANA MENÜ: tur bırakılır (yeni vaka hazırlanır); eski turun geç gelen cevabı GameManager'da düşer.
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

        // Dava dosyası ve sonuç ekranındaki ANA MENÜ düğmesi.
        private void OnMainMenuFromScreen()
        {
            if (menu != MenuKind.None || gm == null) return;
            if (state != GameState.CaseFile)
            {
                gm.RestartGame(); // sonuç ekranından: yeni tur hazırlanır
            }
            howToReturn = MenuKind.Main;
            ShowMenu(MenuKind.Main);
        }

        // ---- Klavye ----

        // Esc sırası: önce açık pencere kapanır; pencere yoksa sorguda duraklatır. Menülerde bir adım geri gider.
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

        // ---- Dil değişimi ----

        private void OnLanguageChanged(GameLanguage language)
        {
            if (!CanHandleEvents()) return;

            loc.Refresh();
            if (gm != null) ApplyMood(gm.CurrentMood, false);

            // Ekranda kalan bilinen hata mesajı da yeni dilde görünsün (Eren'in güncellemesindeki gibi).
            if (!string.IsNullOrEmpty(screenError)) screenError = LocalizationManager.Retranslate(screenError);
            if (!string.IsNullOrEmpty(dialogError)) dialogError = LocalizationManager.Retranslate(dialogError);
            if (!string.IsNullOrEmpty(screenError)) RefreshScreenErrors();

            // Sorgu sürerken dil değişirse: sohbet satırları ve ipuçları (hazır metinse) yeni dile çevrilir;
            // soru listesi ve suçlama kartları yeni dilde yeniden kurulur. Sayaç ve sorulmuş sorular GameManager'da kalır, bozulmaz.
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
                ConfigureAccuseDialog(); // kartları yeni dilde kurar (kip aynı kalır), yazılı metne dokunmaz
                if (usesOptions && keepSelected >= 0 && keepSelected < optionButtons.Count) SelectOption(keepSelected);
                RefreshAccuseDialog();
            }
            NoirUI.RefreshUpperCase(transform); // aynı ham metinli başlıklar (ortak adı) yeni dilin büyük harfini alsın
            shownDots = -1;
        }

        // Daha önce gösterilmiş sohbet satırlarını ve ipuçlarını yeni dile çevirir.
        // Yalnız HAZIR metinler (hazır soru/cevap, hazır ipucu, suçlama kartı) çevrilir; yapay zekânın yazdığı cevap
        // ve oyuncunun kendi yazdığı metin olduğu gibi kalır. Sistem ve hata satırları sabit çeviri tablosundan çevrilir.
        private void RetranslateChatAndHints(SuspectProfile suspect)
        {
            for (int i = chatLines.Count - 1; i >= 0; i--)
            {
                ChatLine line = chatLines[i];
                if (line.body == null)
                {
                    chatLines.RemoveAt(i); // eski satır atılmış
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
