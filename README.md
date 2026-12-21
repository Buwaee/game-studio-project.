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

## Run it on a clean PC

1. Install [Unity Hub](https://unity.com/download) and then Unity **6000.3.27f2** (Unity 6.3 LTS). The only packages are Unity's built-in modules and `com.unity.ugui` 2.0.0 (uGUI and TextMeshPro). Nothing else to install.
2. Clone the repository (the URL really ends with a dot before `.git`):
   ```bash
   git clone https://github.com/Buwaee/game-studio-project..git game-studio-project
   ```
   On Windows, the local folder name must not end with a dot, so keep `game-studio-project` as the folder name.
3. In Unity Hub choose *Add project from disk* and select the folder that holds `Assets`, `Packages` and `ProjectSettings`. Open it with 6000.3.27f2 and wait for the first import.
4. Open `Assets/_Project/Scenes/Main_Interrogation.unity` and press Play. The game works now, with prepared questions (see the next section).
5. For the AI mode, add a key as described below.

To make your own Windows build use *File, Build Profiles, Windows, Build*. The scene is already in the build list. A Windows build exists. An AI test agent played it with real mouse and keyboard at 1920x1080 and 1366x768 (offline mode only) and found no blocking error; no team member has played it yet. The build zip is a separate deliverable.

## The AI feature

The suspects, the partner's hints and the judge who decides whether an accusation is right are all played by a language model through a text API. The game talks to any **OpenAI-compatible Chat Completions** endpoint.

| Setting | Value |
| --- | --- |
| Default model | `gpt-6.2-astra` |
| Default endpoint | `https://api.openai.com/v1/chat/completions` |
| Settings file | `openai_config.json` next to the game (in the Unity editor: the project root) |
| Fallback | environment variable `OPENAI_API_KEY` |

**Setup.** Copy `openai_config.example.json` to `openai_config.json` and replace the placeholder in `apiKey` (`BURAYA_KENDI_ANAHTARINIZ`, "your own key here") with your own key. You may also change `model` and `endpoint` to another OpenAI-compatible service. The file is listed in `.gitignore` and is never committed. The key is never written to the log. Instead of the file you can set the `OPENAI_API_KEY` environment variable.

```json
{
  "apiKey": "BURAYA_KENDI_ANAHTARINIZ",
  "model": "gpt-6.2-astra",
  "endpoint": "https://api.openai.com/v1/chat/completions"
}
```

**Safety net.** If there is no key, or a suspect or judge call fails, the round becomes an *offline round* (if only a partner hint fails, a prepared note is shown and the round stays online): the game uses 13 prepared questions per suspect, prepared partner hints and evidence cards, so it can always be played to the end. Waiting is capped: the player never waits longer than 15 seconds for the model, one slow-down reply (HTTP 429 or 503) is retried once after 3 seconds, and the lawyer's clock stops while the game waits for the suspect or the judge. Prepared (offline) answers are marked on screen and are not presented as AI.

**What we tested.** The online flow was tested with a free Google Gemini key through the same interface, and with a mock server. We have **not** yet tried a full round of the new case against the default model (the quota ran out on 21 December), so response time and cost per round are **not measured yet**. The Windows build was tested in offline mode only.

## Unity version and packages

- Unity **6000.3.27f2** (Unity 6.3 LTS), 2D project, Built-in render pipeline.
- Packages: Unity built-in modules, `com.unity.ugui` 2.0.0 (uGUI, TextMeshPro).
- Namespace `GameStudio`. About 7,500 lines of C# in the project scripts.
- Interface languages: English (default) and Turkish. The EN / TR button switches the interface, the case text, the prepared questions and answers, and the hints. In the online mode the model is asked to answer in the chosen language; live Turkish answers are not tested yet.

## Known issues (state on 21 December 2026)

- In Turkish mode a live AI suspect may sometimes answer in English (not tested yet).
- The LIE EXPOSED and CASE CLOSED result screens show the same subtitle.
- The game pauses when its window loses focus.
- **Not tested yet:** a round of the new case against a real model (response time and cost are not measured), the sounds on real speakers, and play by people outside the team.
- Of Raşit's 20 sound files, 10 are used in the game; four more sounds are made in code. The source and licence of Raşit's files have not been stated yet.
- The three suspect photos on the cards are AI-generated.

## AI use in this project

Most of the game code was written with AI help (Claude; Antigravity for the localization script and the first interface draft by Eren). Every script says so in its first line. The look of the interface is Eren's design; the main menu, how-to-play, pause and credits screens were coded by Claude in that look. Prepared questions, hints, keywords and win or lose epilogues were also AI-written; the case text and the suspects' facts come from Efe's Case Bible word for word. The suspect photos were generated with an image model. The prompt log and the report list every use. In the game, the credits screen repeats this.

## Third-party material

Unity 6 and TextMeshPro (Unity Technologies); Liberation Sans font bundled with TextMeshPro (SIL Open Font License 1.1). The source and licence of the sound files (Raşit) and of the interface artwork (Eren) are still to be stated by their authors. Full table in the final report.

## More documents

`Docs/ISTEMLER.md` (the AI prompts of the game), `Docs/HIKAYE_EKLERI.md` (what we added to Efe's case text), `Docs/GOREVLER.md` (task split). The final report and the prompt log are separate course deliverables.

---

# Ek: Türkçe kurulum ve çalışma notları

Aşağıdaki bölümler projenin özgün README'sinden aynen alınmıştır. Yukarıdaki İngilizce bölüm oyunun tanıtımıdır.

# Game Studio Project (özgün bölümler)

Dört kişilik okul projesi için Unity başlangıç reposu.

| Ayar | Değer |
| --- | --- |
| Unity Editor | **6000.3.27f2 — Unity 6.3 LTS** |
| Proje modu | 2D |
| Render pipeline | Built-in |
| Başlangıç sahnesi | `Assets/_Project/Scenes/Main_Interrogation.unity` |
| Sürüm kontrolü | Git / GitHub |

Bu repo 2D sorgu sahnesi (kamera + oyun yöneticileri), çekirdek oynanış betikleri, Unity proje ayarları
ve Git yapılandırması içerir. Görev dağılımı için `Docs/GOREVLER.md` dosyasına bakın.
Paket manifestinde Unity Editor ile gelen yerleşik modüller ve UI paketi (`com.unity.ugui`, TextMeshPro dahil) bulunur.

### İlk kurulum

1. [Unity Hub](https://unity.com/download) üzerinden **6000.3.27f2** sürümünü kur.
   Sürümü Hub listesinde göremiyorsan
   [resmî sürüm sayfasındaki](https://unity.com/releases/editor/whats-new/6000.3.27f2)
   kurulum bağlantısını kullan.
2. GitHub Desktop'ta **File → Clone repository → URL** seçerek
   `https://github.com/Buwaee/game-studio-project..git` adresini klonla.
3. **Local path** alanındaki son klasör adını `game-studio-project` olarak yaz.
   GitHub'daki repo adının sonunda nokta var; Windows'taki yerel klasör adının
   sonunda nokta bulunmasın.
4. Unity Hub'ın **Projects** bölümünde mevcut projeyi diskten ekleme seçeneğini
   kullan ve klonladığın ana klasörü seç. Seçtiğin klasörün içinde
   `Assets`, `Packages` ve `ProjectSettings` bulunmalı.
5. Projeyi **6000.3.27f2** ile aç. İlk içe aktarma işleminin tamamlanmasını bekle.
6. Project penceresinden `Assets/_Project/Scenes/Main_Interrogation.unity` sahnesini çift tıklayarak aç.
   Sahnede 2D **Main Camera** ve oyun betiklerini taşıyan **Managers** nesnesi bulunur.
   Sahne build listesine de eklenmiştir.

Terminal kullananlar için:

```bash
git clone https://github.com/Buwaee/game-studio-project..git game-studio-project
```

#### İlk açılışta oluşan dosyalar

Unity, ilk açılışta eksik varsayılan proje ayarlarını ve
`Packages/packages-lock.json` dosyasını oluşturabilir. İlk açan ekip üyesi
sahneyi kaydetsin, `ProjectSettings` değişikliklerini ve paket kilit dosyasını
kontrol edip commit/push yapsın. Diğer üyeler projeyi açmadan önce bu değişiklikleri çeksin.

`Library`, `Temp`, `Logs` ve `UserSettings` gibi yerel dosyalar
`.gitignore` tarafından hariç tutulur.

Ders için başka bir Unity sürümü zorunluysa ekip önce o sürümde anlaşmalı.
Sürüm değişikliğini bir kişi yapıp Unity'nin ürettiği dosyaları paylaşmalı;
`ProjectVersion.txt` içindeki sürüm numarasını tek başına değiştirmek
projeyi başka bir sürüme dönüştürmez.

### Dört kişi nasıl çalışacağız?

- Herkes kendi GitHub hesabını kullanır ve bu repo için collaborator davetini kabul eder.
- Çalışmaya başlamadan önce GitHub Desktop'ta **Fetch origin / Pull origin** ile
  en güncel değişiklikleri al.
- Her görev için `feature/player-movement`, `feature/main-menu` gibi ayrı
  bir branch aç.
- Değişikliği açıklayan bir mesajla commit yap ve **Push origin / Publish branch**
  ile gönder.
- GitHub'da Pull Request aç. Ekipten biri değişiklikleri kontrol ettikten sonra
  `main` dalına birleştirin. Bu önerilen çalışma düzenidir; zorunlu branch
  koruması bu kurulumda etkinleştirilmemiştir.
- Aynı sahne veya prefab üzerinde eş zamanlı çalışmadan önce görev paylaşımı yap.
- Dosya ve klasörleri mümkün olduğunca Unity'nin Project penceresinde taşı
  veya yeniden adlandır; böylece ilgili `.meta` dosyaları da birlikte taşınır.

### Git'e hangi dosyalar eklenir?

| Dosya / klasör | Git'e eklenir mi? |
| --- | --- |
| `Assets/` ve assetlerin `.meta` dosyaları | Evet |
| `Packages/` ve `packages-lock.json` | Evet |
| `ProjectSettings/` | Evet |
| `.gitignore`, `.gitattributes`, `README.md` | Evet |
| `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/` | Hayır |
| `Build/`, `Builds/` ve IDE'nin otomatik ürettiği dosyalar | Hayır |

`.meta` dosyalarını silmeyin veya topluca hariç tutmayın; Unity asset referanslarını
bu dosyalardaki GUID'ler ile takip eder.

### Ortak proje ayarları

- **Asset Serialization:** Force Text
- **Version Control:** Visible Meta Files
- **Yeni C# dosyalarının kök namespace'i:** GameStudio
- Metin dosyalarının satır sonları `.gitattributes` ile düzenlenir.
- Büyük modeller, sesler veya videolar eklemeden önce boyutlarını kontrol edin.
  Git LFS gerekecekse dosyaları ilk commit etmeden önce ekip olarak yapılandırın.

### Başlangıç projesinin kurulum doğrulaması (eski not)

Bu not yalnız 4 Kasım'daki başlangıç projesine aittir; bugünkü durum için yukarıdaki "Known issues" bölümüne bakın. O tarihte JSON/YAML dosyaları, sahne içi referanslar, asset GUID eşleşmeleri, build sahnesi kaydı ve Git ignore kuralları statik olarak kontrol edilmişti; Unity Editor ile açılış, Play Mode veya build testi yapılmamıştı.

### Başvuru kaynakları

- [Unity 6000.3.27f2 sürüm sayfası](https://unity.com/releases/editor/whats-new/6000.3.27f2)
- [Unity proje klasörleri](https://docs.unity.com/en-us/engine/6000.0/manual/get-started/project-configuration/default-directories)
- [Unity sürüm kontrolü](https://docs.unity3d.com/6000.3/Documentation/Manual/Versioncontrolintegration.html)
- [GitHub Unity .gitignore şablonu](https://github.com/github/gitignore/blob/main/Unity.gitignore)
- [GitHub Flow](https://docs.github.com/en/get-started/using-github/github-flow)
