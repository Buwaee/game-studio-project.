# Yapay zekâ asistanları için proje talimatı — Truth or Lies Noir

Bu dosya, ekipteki herkesin kullandığı kod asistanları (Claude Code, Codex, Cursor, Gemini CLI, Copilot vb.) için yazıldı. Projeyi açan asistan önce bunu okusun.

## 1. Önce kimle çalıştığını öğren

Ekip 4 kişi. Sohbetin başında kullanıcıya **hangi ekip üyesi olduğunu** sor, sonra yalnız onun görevlerine odaklan:

| Kişi | Rol | Görevleri |
| --- | --- | --- |
| Efe | Oyun ve anlatı tasarımı, istemler | `Docs/GOREVLER.md` → "Efe" |
| Baha | Geliştirme, mekanikler, Git, build | `Docs/GOREVLER.md` → "Baha", ayrıntı: `Docs/ILERLEME_BAHA.md` |
| Eren | Sanat ve arayüz (`UIManager`) | `Docs/GOREVLER.md` → "Eren" |
| Raşit | Ses (Suno) ve test (QA) | `Docs/GOREVLER.md` → "Raşit" |

Okuma sırası: bu dosya → `Docs/GOREVLER.md` (iş bölümü + kişiler arası sözleşme) → `README.md` (kurulum) → kişinin kendi işiyle ilgili dosyalar.

## 2. Oyun ne?

2D noir dedektif / görsel roman, PC. Oyuncu 5 dakika (avukat gelene kadar) içinde, LLM ile oynanan bir şüphelinin hikâyesindeki **tek çelişkiyi** bulup suçlamaya yazar. Ortak dedektif (yine LLM) 90 saniyede bir ipucu verir. Kaybetme: süre biter ya da yanlış suçlama. Suçlamayı ayrı bir LLM "hakem" çağrısı EVET/HAYIR ile değerlendirir; API yoksa anahtar kelime eşleşmesi devreye girer.

## 3. Teknik sözleşme (değiştirmeden önce ekibe sor)

- Unity **6000.3.27f2**, 2D, Built-in render pipeline, uGUI + TextMeshPro.
- Ana sahne: `Assets/_Project/Scenes/Main_Interrogation.unity`.
- Kod: `Assets/_Project/Scripts/`, namespace `GameStudio`.
  - `GameManager` — durumlar (CaseFile, Interrogating, Won, Lost), sayaç, olaylar, `SubmitQuestion` / `SubmitAccusation`.
  - `Debug/DebugChatUI` — geçici test arayüzü (IMGUI, F1 gizler, yalnız editör/geliştirme build'inde). Eren'in `UIManager`'ı gelince kapatılır; o zamana kadar oyunu editörde oynamanın yolu bu.
  - `ApiManager` — OpenAI uyumlu Chat Completions isteği (40 sn zaman aşımı, 429/503'te bir kez yeniden deneme).
  - `PromptManager` — şüpheli seçimi, konuşma geçmişi, şüpheli/ortak/hakem istemleri.
  - `ApiConfig` — anahtarı `openai_config.json`'dan ya da `OPENAI_API_KEY` ortam değişkeninden okur.
  - `SuspectProfile`, `PartnerProfile` — Efe'nin doldurduğu ScriptableObject'ler (`Assets/_Project/Data/`).
- Arayüz `GameManager` olaylarına abone olur; oyun mantığını arayüze taşıma. Sözleşmenin tamamı `Docs/GOREVLER.md` tablosunda.
- Yazdığın her yeni betiğin başına şu satırı koy: `// Yapay zekâ desteğiyle yazıldı (<araç adı>), <kişi> tarafından gözden geçirilecek.` Yorumlar Türkçe.

## 4. Kesin kurallar

- **API anahtarı asla repoya girmez.** Anahtar proje kökündeki `openai_config.json` dosyasında durur (`.gitignore`'da). Örnek: `openai_config.example.json`. Anahtarı sohbete yazdırma, loglama, koda gömme. Anahtarı kullanıcı kendisi yapıştırır.
- Ücretsiz test için Google AI Studio (Gemini) anahtarı da olur; `openai_config.json` içinde `endpoint` = `https://generativelanguage.googleapis.com/v1beta/openai/chat/completions`, `model` = `gemini-4-hydrogen`. Kod değişmez.
- Repo herkese açık: **öğrenci numarası, kişisel bilgi, e-posta** commit'leme.
- Git akışı: `main`'e doğrudan yazma. Her iş kendi `feature/<kisa-ad>` dalında, Pull Request ile birleşir. Commit'i kullanıcı onaylamadan atma.
- Başkasının alanındaki dosyayı değiştirme (ör. Efe'nin asset'leri, Eren'in `UIManager`'ı); gerekiyorsa kullanıcıya söyle, ilgili kişiyle konuşsun.
- Sahne (`.unity`) ve prefab dosyalarında çakışma çözmek zordur: aynı sahnede iki kişi aynı anda çalışmasın, sahneye dokunacaksan kullanıcıyı uyar.
- Oyuna giren yapay zekâ görselleri/sesleri listelenir (teslim beyanı için) — Eren ve Raşit'in görev listesinde.
- Build/teslim zip'ine `openai_config.json` girmez.

## 5. Bitmiş sayma ölçütü

Kod değiştiyse Unity'de 0 derleme hatası ve Play Mode'da ilgili akışın denenmesi. Yapılmayan test "yapıldı" diye raporlanmaz; ne denendi, ne denenmedi açıkça yazılır. İlerleme `Docs/` altındaki dosyalarda işaretlenir.
