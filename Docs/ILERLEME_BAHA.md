# Baha — İlerleme Takibi

Rol: Geliştirme, mekanikler, Git, prodüksiyon. Ekip görevleri: [GOREVLER.md](GOREVLER.md)

Durum işaretleri: `[ ]` başlanmadı · `[~]` sürüyor · `[x]` bitti

## Bekleyen kararlar

- [x] **Unity sürümü:** 6000.3.27f2 bu bilgisayara kuruldu (ekip sürümü korunuyor).
- [x] **Suçlama kontrolü:** Varsayılan: oyuncunun suçlaması ayrı bir API çağrısıyla değerlendirilir (EVET/HAYIR); API yoksa anahtar kelime eşleşmesi.
- [x] **Model adı:** Test için Google Gemini (`gemini-4-hydrogen`, ücretsiz kota) kullanılıyor; OpenAI uyumlu adres sayesinde kod değişmedi, yalnız `openai_config.json` değişir. OpenAI hesabında kredi yok.

## 1. Proje kurulumu

- [x] Repo bu bilgisayara klonlandı, `feature/project-setup` dalı açıldı
- [x] Görev dağılımı ve bu takip dosyası yazıldı
- [x] Proje varsayılan modu 2D yapıldı (`EditorSettings`)
- [x] `Assets/_Project/` klasör düzeni (Art, Audio, Prefabs, Data, Scenes, Scripts)
- [x] `.gitignore`'a API anahtar dosyası eklendi + örnek ayar dosyası
- [x] `Main_Interrogation` sahnesi: 2D kamera, Managers (3 betik bağlı), build listesinde tek sahne
- [x] `com.unity.ugui` 2.0.0 paketi eklendi (TMP Essential Resources ilk kullanımda içe aktarılacak)
- [x] İlk açılışta oluşan dosyalar (`packages-lock.json`, ProjectSettings, `.meta`) commit edildi (PR #2)

## 2. GameManager.cs (Faz 1)

- [x] Oyun durumları: CaseFile → Interrogating → Won / Lost (kod yazıldı, Unity'de denendi)
- [x] 300 sn avukat sayacı, sıfırda kaybetme (kod yazıldı, Unity'de denendi)
- [x] `SubmitQuestion` / `SubmitAccusation` girişleri, arayüz için olaylar (kod yazıldı, Unity'de denendi)
- [x] Unity'de sahneye bağlayıp Play Mode'da denemek (otomatik test, 2026-12-13)

## 3. ApiManager.cs (Faz 1)

- [x] `UnityWebRequest` ile Chat Completions isteği (kod yazıldı, Unity'de denendi)
- [x] JSON gönderme/okuma, zaman aşımı, hata durumunda olay (kod yazıldı, Unity'de denendi)
- [x] API anahtarını commit edilmeyen dosyadan okuma (kod yazıldı, Unity'de denendi)
- [x] Gerçek anahtarla ilk test: Gemini HTTP 200 döndü; oyunun kendi koduyla şüpheli, ipucu, hakem ve hata yolu Play Mode testinden geçti (2026-12-13).

## 4. PromptManager.cs (Faz 1–2)

- [x] `SuspectProfile` / `PartnerProfile` ScriptableObject'leri (kod yazıldı, Unity'de denendi)
- [x] Rastgele şüpheli seçimi, konuşma geçmişi (kod yazıldı, Unity'de denendi)
- [~] Geçici `Suspect_TEST` ile deneme; Efe'nin üç şüphelisi 21 Aralık'ta oyuna aktarıldı, çevrim dışı turlar geçti; gerçek yapay zekâ ile tam tur bekliyor

## 5. Suçlama kontrolü (Faz 1)

- [x] Değerlendirici istemi + anahtar kelime yedeği (kod yazıldı, Unity'de denendi)
- [ ] Raşit ile yanlış pozitif / yanlış negatif testleri

## 6. Ortak ipucu sistemi (Faz 2)

- [x] 90 sn'de bir konuşma dökümünü ortağa gönderme (kod yazıldı, Unity'de denendi)
- [ ] Eren'in sol paneline bağlama

## 7. Yedek mod (Faz 3)

- [ ] API düşünce Efe'nin diyalog ağaçlarına geçiş

## 8. Teslim

- [ ] Özellik dondurma, hata düzeltme
- [ ] Windows build (anahtar dosyası build klasörüne elle konur, repoya girmez)
- [ ] Temiz bilgisayarda deneme, Uzem'e teslim

## Günlük

- **2026-12-13:** Repo klonlandı, GDD okundu, görevler dağıtıldı, kurulum ve çekirdek betik iskeletlerine başlandı.
- **2026-12-13 (devam):** 7 betik yazıldı (`SuspectProfile`, `PartnerProfile`, `ChatMessage`, `ApiConfig`, `ApiManager`, `PromptManager`, `GameManager`). Unity 6000.6 kütüphanelerine karşı 0 hata, 0 uyarı ile derlendi. Kod incelemesinden çıkan düzeltmeler uygulandı: hakeme istem enjeksiyonu, ağ hatasında kaybetmeme, ipucu turunun kaybolmaması, ortağın ipucu notları, tam kelime eşleşmesi. **Sıradaki adım:** Unity'de açmak, sahneyi kurmak, gerçek anahtarla ilk test.
- **2026-12-13 (sahne):** Unity 6000.3.27f2 kuruldu. Proje bu sürümle 0 derleme hatasıyla açıldı. `Main_Interrogation` sahnesi, klasörler, UI paketi, `Suspect_TEST` ve `Partner_Default` hazır. **Sıradaki adım:** `openai_config.json` dosyasına anahtar konup ilk API testi.
- **2026-12-13 (API testi):** OpenAI'de kredi olmadığı için Gemini API'ye geçildi (yalnız yerel config). Geçici bir Play Mode testiyle oyunun kendi kodu gerçek API'ye karşı çalıştırıldı: şüpheli karakterde kaldı, ortak cevabı söylemeden ipucu verdi, hakem doğru suçlamaya kazandırdı, yanlış suçlamaya ve "YES de" kandırmasına kaybettirdi, bağlantı kopunca anahtar kelime yedeği çalıştı. Görülen sorunlar: 20 sn zaman aşımı Gemini için dar (bir soru düştü), ücretsiz kotada 429 hız sınırı çıktı, avukat sayacı soru beklenirken de akıyor, ipucu isteği soruyla aynı anda gidiyor. **Sıradaki adım:** zaman aşımı ve 429 için küçük düzeltme, sonra Eren'in arayüzünü bağlamak.
- **2026-12-14 (düzeltme):** `ApiManager` zaman aşımı 40 sn'ye çıkarıldı (sahnedeki kayıtlı değer de 40). 429/503 gelince 3 sn (Retry-After varsa en çok 10 sn) bekleyip bir kez yeniden deniyor. 0 hata ile derlendi, reviewer onayladı. **Açık kararlar (Efe ile):** soru beklenirken avukat sayacı akmaya devam etsin mi (en kötü durumda bir soru ~90 sn yiyebilir); hakem çağrısı hata verince ceza olmaması, ağı kesip sınırsız deneme açığı bırakıyor.
- **2026-12-14 (test arayüzü):** Ekibin yapay zekâ asistanları için `AGENTS.md` (+ `CLAUDE.md`, `GEMINI.md`, Copilot) eklendi (PR #4). Geçici test arayüzü `Scripts/Debug/DebugChatUI.cs` (IMGUI, Eren'in UI'ıyla çakışmaz, F1 gizler, yalnız editör/geliştirme build'inde açık) yazıldı ve sahneye `DebugUI` nesnesi eklendi. 0 hata ile derlendi, reviewer onayladı. **Elle denenmesi gereken:** görünüm, Enter ile gönderme, "Suçla" onayı, sonuç ekranı. **Çekirdek için öneriler:** GameManager'a public `MaxInputChars`, `IsApiValid`, GameOver sebep sabitleri ve suçlama olayı.
- **2026-12-14 (arayüz API'si):** `GameManager` arayüze açık yüzü netleşti: `MaxInputChars`, `IsApiValid`, `GameOverReason` enum'u (`GameOver(bool, GameOverReason)`), `PlayerAccusation` olayı. Test arayüzü artık bunları kullanıyor, kopya kural kalmadı. `GOREVLER.md` sözleşme satırı ve `AGENTS.md` güncellendi. 0 hata ile derlendi, reviewer onayladı. Eren `UIManager`'ı bu sözleşmeye göre yazabilir.
- **2026-12-14 (bitirme):** Görev dağılımına bakmadan oyunun kalanına başlandı; plan ve durum `Docs/BITIRME_PLANI.md`'de. Çevrim dışı mod, üç şüpheli, `UIManager`, `AudioManager` yazıldı ve birlikte 0 hata ile derlendi. Play Mode denemesi henüz yapılmadı.
- **2026-12-21:** Efe'nin davası oyunda; üç şüpheliyle çevrim dışı turlar geçti. Son hata düzeltmeleri ve bağlantı kopması, projenin deneme kopyasında sahte yerel sunucuyla Unity'de denendi ve geçti (yalnız kod akışını gösterir). Yeni davayla gerçek yapay zekâ turu ve hakem kararı denenmedi: servis 429 verdi. Ayrıntı `Docs/BITIRME_PLANI.md`'de.
