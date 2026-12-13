# Baha — İlerleme Takibi

Rol: Geliştirme, mekanikler, Git, prodüksiyon. Ekip görevleri: [GOREVLER.md](GOREVLER.md)

Durum işaretleri: `[ ]` başlanmadı · `[~]` sürüyor · `[x]` bitti

## Bekleyen kararlar

- [x] **Unity sürümü:** 6000.3.27f2 bu bilgisayara kuruldu (ekip sürümü korunuyor).
- [ ] **Suçlama kontrolü:** Varsayılan: oyuncunun suçlaması ayrı bir API çağrısıyla değerlendirilir (EVET/HAYIR); API yoksa anahtar kelime eşleşmesi.
- [ ] **Model adı:** `openai_config.json` içinden değiştirilebilir; maliyete göre ucuz bir model seçilecek.

## 1. Proje kurulumu

- [x] Repo bu bilgisayara klonlandı, `feature/project-setup` dalı açıldı
- [x] Görev dağılımı ve bu takip dosyası yazıldı
- [x] Proje varsayılan modu 2D yapıldı (`EditorSettings`)
- [x] `Assets/_Project/` klasör düzeni (Art, Audio, Prefabs, Data, Scenes, Scripts)
- [x] `.gitignore`'a API anahtar dosyası eklendi + örnek ayar dosyası
- [x] `Main_Interrogation` sahnesi: 2D kamera, Managers (3 betik bağlı), build listesinde tek sahne
- [x] `com.unity.ugui` 2.0.0 paketi eklendi (TMP Essential Resources ilk kullanımda içe aktarılacak)
- [~] İlk açılışta oluşan dosyalar (`packages-lock.json`, ProjectSettings, `.meta`) commit bekliyor

## 2. GameManager.cs (Faz 1)

- [x] Oyun durumları: CaseFile → Interrogating → Won / Lost (kod yazıldı, Unity'de denenmedi)
- [x] 300 sn avukat sayacı, sıfırda kaybetme (kod yazıldı, Unity'de denenmedi)
- [x] `SubmitQuestion` / `SubmitAccusation` girişleri, arayüz için olaylar (kod yazıldı, Unity'de denenmedi)
- [ ] Unity'de sahneye bağlayıp Play Mode'da denemek

## 3. ApiManager.cs (Faz 1)

- [x] `UnityWebRequest` ile Chat Completions isteği (kod yazıldı, Unity'de denenmedi)
- [x] JSON gönderme/okuma, zaman aşımı, hata durumunda olay (kod yazıldı, Unity'de denenmedi)
- [x] API anahtarını commit edilmeyen dosyadan okuma (kod yazıldı, Unity'de denenmedi)
- [ ] Gerçek anahtarla ilk "merhaba" testi (anahtarı sen girersin)

## 4. PromptManager.cs (Faz 1–2)

- [x] `SuspectProfile` / `PartnerProfile` ScriptableObject'leri (kod yazıldı, Unity'de denenmedi)
- [x] Rastgele şüpheli seçimi, konuşma geçmişi (kod yazıldı, Unity'de denenmedi)
- [~] Geçici `Suspect_TEST` (Daniel Reed, sinema yalanı) ile deneme; Efe'nin gerçek şüphelisi bekleniyor

## 5. Suçlama kontrolü (Faz 1)

- [x] Değerlendirici istemi + anahtar kelime yedeği (kod yazıldı, Unity'de denenmedi)
- [ ] Raşit ile yanlış pozitif / yanlış negatif testleri

## 6. Ortak ipucu sistemi (Faz 2)

- [x] 90 sn'de bir konuşma dökümünü ortağa gönderme (kod yazıldı, Unity'de denenmedi)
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
