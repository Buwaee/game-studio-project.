# Bitirme Planı — Truth or Lies Noir

Tarih: 2026-12-14. Amaç: GDD'deki oyunu teslim edilebilir hâle getirmek. Bu plan görev dağılımına bakmadan bütün işi kapsar; ekipten gelen içerik (Efe'nin metinleri, Eren'in görselleri, Raşit'in sesleri) hazır olunca yerine konur.

Durum işaretleri: `[ ]` başlanmadı · `[~]` sürüyor · `[x]` bitti

## Neden bu sıra

- Teslim zip'inde API anahtarı yok; oyunu açan kişi büyük olasılıkla anahtarsız oynayacak.
- Ücretsiz Gemini kotası güvenilmez (2026-12-14'te bütün modeller zaman aşımına düştü).
- Test arayüzü (`DebugChatUI`) release build'de çalışmıyor; şu an build'de hiç arayüz yok.

Bu yüzden GDD'de "yedek" diye geçen çevrim dışı diyalog modu zorunlu iş sayılır.

## Tasarım kararları

- **Tek dava, üç şüpheli:** Victor Hale cinayeti (Blue Lantern gece kulübü, 1940'lar). Her oyunda üç şüpheliden biri rastgele gelir; aynı şüpheli art arda gelmez.
- **Çelişki oyuncunun görebildiği bir şeye dayanır:** Dava dosyasında kanıt notları var. Şüphelinin söylediği bir şey bu notlardan biriyle çelişir. Oyuncu ifadeyi sorguda alır, çelişkiyi suçlamada yazar.
- **Dava dosyası** sorgu sırasında tekrar açılabilir.
- **Çevrim içi mod:** serbest yazı, LLM şüpheli, LLM ortak, LLM hakem (mevcut).
- **Çevrim dışı mod:** anahtar yoksa ya da şüpheli çağrısı hata verirse oyun kalıcı olarak çevrim dışına geçer. Oyuncu hazır sorulardan seçer (sorular birbirini açar), ortak hazır ipuçlarını sırayla verir, suçlama hazır seçeneklerden yapılır.
- **Sayaç:** şüphelinin cevabı beklenirken ve suçlama değerlendirilirken durur (yavaş API oyuncunun süresini yemesin).
- **Gerginlik:** şüphelinin ruh hâli (sakin / gergin / köşeye sıkışmış) arayüze bildirilir; arayüz sarsıntı ve renk ile gösterir.
- **Dil:** oyun içi bütün metin İngilizce (GDD ve istemler İngilizce, anahtar kelime yedeği İngilizce). Kod yorumları Türkçe.
- **Arayüz kodla kurulur** (uGUI + TextMeshPro); sahneye elle Canvas dizilmez. Portre ve ses boşsa oyun bozulmaz.

## İş listesi

1. [x] Çekirdek: çevrim dışı mod, sayaç duraklatma, ruh hâli, yeniden başlatma (`GameManager`, `PromptManager`, `SuspectProfile`)
2. [x] İçerik: 3 şüpheli + ortak (istemler, kanıtlar, çevrim dışı sorular, ipuçları, suçlama seçenekleri), istem belgesi
3. [~] Arayüz (yazıldı, derlendi; Play Mode denemesi bekliyor): `UIManager` — dava dosyası, üç panel, sayaç, soru seçenekleri, suçlama, kazan/kaybet, yeniden oyna
4. [x] Sahne bağlantısı: şüpheliler `PromptManager`'a, EventSystem, TMP kaynakları
5. [~] Ses (yazıldı, derlendi; dinlenmedi): ortam ve efektler (dosya yoksa kodla üretilen sesler), ses ayarı
6. [~] Görsel (kodla çizilen yer tutucular hazır; gerçek portre ve arka plan bekleniyor): arka plan ve portreler (gelene kadar kodla çizilen siluetler)
7. [ ] Play Mode denemesi: çevrim dışı tam tur, çevrim içi tam tur
8. [ ] Windows build, temiz klasörde deneme, teslim notu

## Günlük

- **2026-12-14:** Plan yazıldı, `feature/full-game` dalı açıldı. 1 ve 2 başladı.
- **2026-12-14 (devam):** Çekirdek (çevrim dışı mod, sayaç duraklatma, ruh hâli, yeniden başlatma) yazıldı ve inceleme sonrası 8 düzeltme uygulandı. Üç şüpheli (Daniel Reed, Vera Lane, Walter Pike) ve ortak yazıldı, sahneye bağlandı; istemler `Docs/ISTEMLER.md`'de. `UIManager` (kodla kurulan arayüz) ve `AudioManager` (kodla üretilen sesler) yazıldı. TextMeshPro kaynakları içe aktarıldı. Bütün betikler birlikte 0 hata, 0 uyarı ile derlendi. **Denenmeyenler:** Play Mode'da hiçbir akış çalıştırılmadı; arayüzün görünümü, sesler ve şüphelilerin gerçek LLM ile davranışı doğrulanmadı.

## Ses ve görsel dosyaları nereye konur

- Ses: `Assets/_Project/Resources/Audio/` altına şu adlarla (uzantı serbest): `ambient_room`, `music_tension`, `sfx_tick`, `sfx_message`, `sfx_reply`, `sfx_hint`, `sfx_accuse`, `sfx_rattled`, `sfx_warning`, `sfx_win`, `sfx_lose`, `sfx_error`. Dosyası olmayan ses kodla üretilir.
- Arka plan: `Assets/_Project/Resources/Art/Background_Room` (Sprite). Yoksa kodla çizilen oda kullanılır.
- Portre: her `SuspectProfile` asset'inin `portrait` alanı. Boşsa siluet gösterilir.
