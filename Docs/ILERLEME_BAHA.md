# Baha — İlerleme Takibi

Rol: Geliştirme, mekanikler, Git, prodüksiyon. Ekip görevleri: [GOREVLER.md](GOREVLER.md)

Durum işaretleri: `[ ]` başlanmadı · `[~]` sürüyor · `[x]` bitti

## Bekleyen kararlar

- [ ] **Unity sürümü:** Repo 6000.3.27f2 istiyor; bu bilgisayarda 6000.6.7f1 ve 2022.3 kurulu. Ya 6000.3.27f2 kurulacak ya da ekip 6000.6'ya geçmeye karar verecek.
- [ ] **Suçlama kontrolü:** Varsayılan: oyuncunun suçlaması ayrı bir API çağrısıyla değerlendirilir (EVET/HAYIR); API yoksa anahtar kelime eşleşmesi.
- [ ] **Model adı:** `openai_config.json` içinden değiştirilebilir; maliyete göre ucuz bir model seçilecek.

## 1. Proje kurulumu

- [x] Repo bu bilgisayara klonlandı, `feature/project-setup` dalı açıldı
- [x] Görev dağılımı ve bu takip dosyası yazıldı
- [x] Proje varsayılan modu 2D yapıldı (`EditorSettings`)
- [~] `Assets/_Project/` klasör düzeni (Scripts var; Art, Audio, Prefabs, Scenes Unity'de açılınca)
- [x] `.gitignore`'a API anahtar dosyası eklendi + örnek ayar dosyası
- [ ] Unity'de açıp `Main_Interrogation` sahnesini oluşturmak, build listesine eklemek
- [ ] `com.unity.ugui` (UI + TextMeshPro) paketini Package Manager'dan eklemek (Eren'in arayüzü için)
- [ ] İlk açılışta oluşan dosyaları (`packages-lock.json`, ProjectSettings) commit etmek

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
- [ ] Efe'nin ilk şüphelisiyle deneme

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
