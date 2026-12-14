// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Ses dosyası yokken kullanılan sesleri kodla üretir (44,1 kHz, mono).
// Yalnız örnek dizisi (float[]) döndürür; Unity'ye bağımlı değildir, AudioManager bunları AudioClip'e çevirir.
// Döngü sesleri (ortam, gergin fon) baş-son birleşiminde sıçrama yapmayacak biçimde üretilir;
// kısa efektlere tıklama/patlama olmasın diye giriş-çıkış zarfı uygulanır.

using System;

namespace GameStudio
{
    public static class AudioSynth
    {
        public const int SampleRate = 44100;

        private const double TwoPi = Math.PI * 2.0;

        // Bütün seslerin tepe değeri bu sınırı geçmez (kırpılma olmasın).
        private const float PeakLimit = 0.9f;

        // ---------------------------------------------------------------
        // Döngü sesleri
        // ---------------------------------------------------------------

        // Ortam: floresan lamba vızıltısı + alçak oda uğultusu. 4 sn'lik döngü.
        // Vızıltının bütün frekansları 4 sn'de tam periyot yapar; uğultu (gürültü) baş-son çapraz geçişle birleşir.
        public static float[] AmbientRoom()
        {
            const double seconds = 4.0;
            int n = (int)(seconds * SampleRate);
            int fade = SampleRate / 2; // 0,5 sn çapraz geçiş
            float[] data = new float[n];

            // 1) Lamba vızıltısı (50 Hz ve harmonikleri; ağırlık 100 Hz'te, gerçek floresan gibi).
            //    Titreme frekansları 0,25 Hz'in katları → 4 sn'de tam periyot.
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double flicker = 1.0
                    + 0.10 * Math.Sin(TwoPi * 0.5 * t)
                    + 0.05 * Math.Sin(TwoPi * 1.75 * t + 1.3)
                    + 0.03 * Math.Sin(TwoPi * 6.25 * t + 0.4);
                double hum =
                      0.30 * Math.Sin(TwoPi * 50.0 * t)
                    + 0.55 * Math.Sin(TwoPi * 100.0 * t + 0.7)
                    + 0.20 * Math.Sin(TwoPi * 150.0 * t + 1.9)
                    + 0.14 * Math.Sin(TwoPi * 200.0 * t + 0.2)
                    + 0.12 * Math.Sin(TwoPi * 300.0 * t + 2.4)
                    + 0.07 * Math.Sin(TwoPi * 400.0 * t + 1.1);
                // Not: 200–400 Hz kısmi tonları küçük hoparlörde de duyulsun diye biraz güçlü tutuldu.
                data[i] = (float)(hum * flicker);
            }
            Normalize(data, 1f);

            // 2) Oda uğultusu: iki kez alçak geçirilmiş gürültü (koyu, "kahverengi" ses).
            float[] room = LowNoise(n + fade, 0.012, 0.03, 1234);
            float[] roomLoop = CrossfadeLoop(room, n, fade);
            Normalize(roomLoop, 1f);

            for (int i = 0; i < n; i++)
            {
                data[i] = 0.40f * data[i] + 0.60f * roomLoop[i];
            }
            Normalize(data, PeakLimit);
            return data;
        }

        // Gergin fon: çok alçak, yavaş nabızlı drone. 55 Hz ile 55,5 Hz'in vuruşu (0,5 Hz nabız).
        // 6 sn'de bütün frekanslar tam periyot yapar → döngü pürüzsüz.
        public static float[] Tension()
        {
            const double seconds = 6.0;
            int n = (int)(seconds * SampleRate);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double s =
                      0.50 * Math.Sin(TwoPi * 55.0 * t)
                    + 0.50 * Math.Sin(TwoPi * 55.5 * t + 0.5)
                    + 0.18 * Math.Sin(TwoPi * 110.0 * t + 1.0)
                    + 0.15 * Math.Sin(TwoPi * 110.5 * t + 2.0)
                    + 0.06 * Math.Sin(TwoPi * 165.0 * t + 0.3)
                    + 0.10 * Math.Sin(TwoPi * 220.0 * t + 0.8)   // küçük hoparlörde duyulabilirlik
                    + 0.08 * Math.Sin(TwoPi * 220.5 * t + 1.7);
                // Yumuşak doyum: biraz "sıcaklık" katar, tepe değerini sınırlar.
                data[i] = (float)Math.Tanh(s * 1.2);
            }
            Normalize(data, PeakLimit);
            return data;
        }

        // ---------------------------------------------------------------
        // Kısa efektler
        // ---------------------------------------------------------------

        // Saat tikı: tek kısa tık (40 ms). Tak için AudioManager perdeyi biraz düşürür.
        public static float[] Tick()
        {
            int n = Samples(0.04);
            float[] data = new float[n];
            Random rng = new Random(7);
            double lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double noise = rng.NextDouble() * 2.0 - 1.0;
                lp += 0.35 * (noise - lp);
                double env = Math.Exp(-t * 180.0);
                double ping = Math.Sin(TwoPi * 2400.0 * t) * Math.Exp(-t * 120.0);
                double body = Math.Sin(TwoPi * 900.0 * t) * Math.Exp(-t * 90.0);
                data[i] = (float)(0.5 * lp * env + 0.35 * ping + 0.3 * body);
            }
            return Finish(data, 0.001, 0.008);
        }

        // Oyuncu mesajı: daktilo tuşu (vuruş + kısa metal çınlaması + küçük geri dönüş tıkı).
        public static float[] Typewriter()
        {
            int n = Samples(0.09);
            float[] data = new float[n];
            Random rng = new Random(11);
            double prev = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double noise = rng.NextDouble() * 2.0 - 1.0;
                double hp = noise - prev; // basit yüksek geçiren: keskin vuruş
                prev = noise;
                double strike = hp * Math.Exp(-t * 260.0);
                double ring = Math.Sin(TwoPi * 1850.0 * t) * Math.Exp(-t * 70.0);
                double t2 = t - 0.035;
                double back = t2 > 0 ? hp * 0.45 * Math.Exp(-t2 * 320.0) : 0.0;
                data[i] = (float)(0.55 * strike + 0.18 * ring + back);
            }
            return Finish(data, 0.001, 0.01);
        }

        // Şüpheli cevabı: yumuşak kısa ton.
        public static float[] Reply()
        {
            int n = Samples(0.35);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double env = Math.Exp(-t * 9.0);
                double s = Math.Sin(TwoPi * 392.0 * t) + 0.25 * Math.Sin(TwoPi * 784.0 * t + 0.4);
                data[i] = (float)(s * env);
            }
            return Finish(data, 0.02, 0.05);
        }

        // Ortak ipucu: iki notalı alçak işaret (220 Hz → 294 Hz).
        public static float[] Hint()
        {
            int n = Samples(0.6);
            float[] data = new float[n];
            AddNote(data, 0.00, 0.30, 220.0, 7.0, 0.8);
            AddNote(data, 0.22, 0.38, 293.66, 6.0, 0.8);
            return Finish(data, 0.01, 0.06);
        }

        // Suçlama: tok vuruş (110 Hz'ten 45 Hz'e inen sinüs + kısa koyu gürültü).
        public static float[] Accuse()
        {
            int n = Samples(0.6);
            float[] data = new float[n];
            Random rng = new Random(23);
            double phase = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double f = 45.0 + 65.0 * Math.Exp(-t * 18.0);
                phase += TwoPi * f / SampleRate;
                double body = Math.Sin(phase) * Math.Exp(-t * 6.5);
                double noise = rng.NextDouble() * 2.0 - 1.0;
                lp += 0.08 * (noise - lp);
                double hit = lp * Math.Exp(-t * 60.0) * 3.0;
                data[i] = (float)(body + 0.5 * hit);
            }
            return Finish(data, 0.002, 0.06);
        }

        // Şüphelinin Rattled'a geçişi: kısa gergin vuruş (yarım ses aralıklı küme + alçak darbe).
        public static float[] Rattled()
        {
            int n = Samples(0.5);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double swell = Math.Min(1.0, t / 0.04) * Math.Exp(-t * 7.0);
                double cluster = Math.Sin(TwoPi * 233.08 * t) + Math.Sin(TwoPi * 246.94 * t + 0.6)
                               + 0.5 * Math.Sin(TwoPi * 349.23 * t + 1.2);
                double thump = Math.Sin(TwoPi * 65.0 * t) * Math.Exp(-t * 14.0);
                data[i] = (float)(0.35 * cluster * swell + 0.8 * thump);
            }
            return Finish(data, 0.003, 0.06);
        }

        // Son 30 saniye uyarısı: iki kez çalan alçak çan (triton aralığı, tedirgin).
        public static float[] Warning()
        {
            int n = Samples(1.3);
            float[] data = new float[n];
            AddBell(data, 0.00, 0.9, 330.0);
            AddBell(data, 0.40, 0.9, 330.0);
            return Finish(data, 0.003, 0.1);
        }

        // Kazanma: yükselen kısa motif.
        public static float[] Win()
        {
            int n = Samples(1.2);
            float[] data = new float[n];
            AddNote(data, 0.00, 0.30, 261.63, 6.0, 0.6);
            AddNote(data, 0.14, 0.30, 329.63, 6.0, 0.6);
            AddNote(data, 0.28, 0.30, 392.00, 6.0, 0.6);
            AddNote(data, 0.42, 0.75, 523.25, 3.5, 0.7);
            return Finish(data, 0.005, 0.12);
        }

        // Kaybetme: alçalan kısa motif (minör, ağır).
        public static float[] Lose()
        {
            int n = Samples(1.5);
            float[] data = new float[n];
            AddNote(data, 0.00, 0.40, 311.13, 5.0, 0.6);
            AddNote(data, 0.22, 0.40, 261.63, 5.0, 0.6);
            AddNote(data, 0.44, 0.40, 233.08, 5.0, 0.6);
            AddNote(data, 0.66, 0.80, 155.56, 2.8, 0.75);
            return Finish(data, 0.005, 0.15);
        }

        // Hata: kısa donuk ton.
        public static float[] Error()
        {
            int n = Samples(0.22);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double env = Math.Exp(-t * 14.0);
                double s = Math.Sin(TwoPi * 146.83 * t) + 0.3 * Math.Sin(TwoPi * 440.5 * t)
                         + 0.15 * Math.Sin(TwoPi * 734.0 * t);
                data[i] = (float)(s * env);
            }
            return Finish(data, 0.005, 0.04);
        }

        // ---------------------------------------------------------------
        // Yardımcılar
        // ---------------------------------------------------------------

        private static int Samples(double seconds)
        {
            return Math.Max(1, (int)(seconds * SampleRate));
        }

        // Yumuşak nota: kısa giriş, üstel sönüm, hafif harmonikler (üçgene yakın tını).
        private static void AddNote(float[] data, double start, double length, double freq, double decay, double gain)
        {
            int s0 = (int)(start * SampleRate);
            int count = (int)(length * SampleRate);
            int release = Math.Max(1, (int)(0.03 * SampleRate));
            for (int k = 0; k < count && s0 + k < data.Length; k++)
            {
                double t = (double)k / SampleRate;
                double env = Math.Min(1.0, t / 0.01) * Math.Exp(-t * decay);
                int left = count - k;
                if (left < release) env *= (double)left / release; // nota sonu da yumuşak
                double s = Math.Sin(TwoPi * freq * t)
                         + 0.18 * Math.Sin(TwoPi * freq * 2.0 * t + 0.3)
                         + 0.08 * Math.Sin(TwoPi * freq * 3.0 * t + 0.9);
                data[s0 + k] += (float)(gain * s * env);
            }
        }

        // Çan: uyumsuz kısmi tonlar (çan tınısı) + triton.
        private static void AddBell(float[] data, double start, double length, double freq)
        {
            int s0 = (int)(start * SampleRate);
            int count = (int)(length * SampleRate);
            for (int k = 0; k < count && s0 + k < data.Length; k++)
            {
                double t = (double)k / SampleRate;
                double env = Math.Min(1.0, t / 0.004) * Math.Exp(-t * 5.0);
                double s = Math.Sin(TwoPi * freq * t)
                         + 0.6 * Math.Sin(TwoPi * freq * 1.414 * t + 0.5)  // triton
                         + 0.3 * Math.Sin(TwoPi * freq * 2.76 * t + 1.1)
                         + 0.15 * Math.Sin(TwoPi * freq * 5.4 * t) * Math.Exp(-t * 12.0);
                data[s0 + k] += (float)(0.5 * s * env);
            }
        }

        // İki kez alçak geçirilmiş beyaz gürültü (a1, a2: tek kutuplu süzgeç katsayıları).
        private static float[] LowNoise(int n, double a1, double a2, int seed)
        {
            float[] data = new float[n];
            Random rng = new Random(seed);
            double y1 = 0, y2 = 0;
            // Süzgeç otursun diye baştan biraz boş çalıştır (başta sessizlikten yükselme olmasın).
            for (int i = 0; i < 4000; i++)
            {
                double x = rng.NextDouble() * 2.0 - 1.0;
                y1 += a1 * (x - y1);
                y2 += a2 * (y1 - y2);
            }
            for (int i = 0; i < n; i++)
            {
                double x = rng.NextDouble() * 2.0 - 1.0;
                y1 += a1 * (x - y1);
                y2 += a2 * (y1 - y2);
                data[i] = (float)y2;
            }
            return data;
        }

        // src en az loopLength + fade uzunluğunda olmalı. İlk 'fade' örnekte baş, src'nin
        // loopLength sonrasındaki devamıyla eşit güçte karıştırılır; böylece son örnekten ilk örneğe
        // geçiş, kesintisiz gürültünün doğal devamı olur.
        private static float[] CrossfadeLoop(float[] src, int loopLength, int fade)
        {
            float[] dst = new float[loopLength];
            Array.Copy(src, dst, loopLength);
            for (int i = 0; i < fade; i++)
            {
                double w = (double)i / fade;                 // 0 → 1
                double gIn = Math.Sin(w * Math.PI * 0.5);    // baş yükselir
                double gOut = Math.Cos(w * Math.PI * 0.5);   // devam alçalır
                dst[i] = (float)(src[i] * gIn + src[loopLength + i] * gOut);
            }
            return dst;
        }

        // Tepe değeri 'peak'e ölçekler (yalnız sessiz değilse).
        private static void Normalize(float[] data, float peak)
        {
            float max = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float a = Math.Abs(data[i]);
                if (a > max) max = a;
            }
            if (max < 1e-6f) return;
            float scale = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= scale;
        }

        // Kısa efektlerin ortak sonu: tepe sınırına ölçekle, giriş-çıkış zarfı uygula.
        private static float[] Finish(float[] data, double attack, double release)
        {
            Normalize(data, PeakLimit);
            int a = Math.Min(data.Length, Math.Max(1, (int)(attack * SampleRate)));
            int r = Math.Min(data.Length, Math.Max(1, (int)(release * SampleRate)));
            for (int i = 0; i < a; i++) data[i] *= (float)i / a;
            for (int i = 0; i < r; i++) data[data.Length - 1 - i] *= (float)i / r;
            return data;
        }
    }
}
