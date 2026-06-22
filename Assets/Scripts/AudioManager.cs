using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Tüm oyun seslerini prosedürel sentez ile oluşturan merkezi ses yöneticisi.
/// Hiçbir harici .wav/.mp3 dosyasına ihtiyaç duymaz – sesler tamamen kodla üretilir.
/// Kullanım: AudioManager.Instance.Play(AudioManager.SoundType.StonePlaced);
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    public enum SoundType
    {
        MenuAmbiance,
        GameAmbiance, // Yeni: Oyun içi müzik
        ButtonClick,
        GameStart,
        StonePlaced,
        StonePick,
        StoneDrag,
        Collision,
        TurnChange,
        Penalty,
        Win
    }

    private static int SAMPLE_RATE = 44100;

    // Birden fazla ses aynı anda çalabilsin diye havuz
    private AudioSource[] sourcePools;
    private int poolIdx = 0;
    private const int POOL_SIZE = 8;

    // Menü ambient için ayrı looping kaynak
    private AudioSource ambianceSource;
    private bool ambiancePlaying = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            // Android cihazın native sample rate'ini kullan (uyumsuzluk ses çıkmamasına neden olur)
            SAMPLE_RATE = AudioSettings.outputSampleRate;
            if (SAMPLE_RATE <= 0) SAMPLE_RATE = 44100; // Güvenli varsayılan
            Debug.Log($"[AudioManager] Sample Rate: {SAMPLE_RATE}");
            
            InitPool();
            StartCoroutine(PreloadAllClipsAsync());
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void InitPool()
    {
        sourcePools = new AudioSource[POOL_SIZE];
        for (int i = 0; i < POOL_SIZE; i++)
        {
            var go = new GameObject($"AudioSource_{i}");
            go.transform.SetParent(transform);
            sourcePools[i] = go.AddComponent<AudioSource>();
            sourcePools[i].playOnAwake = false;
        }

        // Ambient için özel kaynak
        var ambGo = new GameObject("AmbianceSource");
        ambGo.transform.SetParent(transform);
        ambianceSource = ambGo.AddComponent<AudioSource>();
        ambianceSource.playOnAwake = false;
        ambianceSource.loop = true;
        ambianceSource.volume = 0.18f;
    }

    private IEnumerator PreloadAllClipsAsync()
    {
        // Tüm ses kliplerini uygulama başlarken arka planda üret.
        // Bu sayede oyun sırasında hiçbir ses üretimi ana iş parçacığını dondurmaz.
        foreach (SoundType type in System.Enum.GetValues(typeof(SoundType)))
        {
            GetCachedClip(type);
            yield return null; // Her klip arasında bir frame bekle - Android'de donmayı önler
        }
        Debug.Log("[AudioManager] Tüm ses klipleri önceden yüklendi.");
    }

    // ──────────────────────────────────────────────
    //  PUBLIC API
    // ──────────────────────────────────────────────

    // Sesleri hafızada tutmak için önbellek (Cache) sözlüğü
    private Dictionary<SoundType, AudioClip> clipCache = new Dictionary<SoundType, AudioClip>();

    private AudioClip GetCachedClip(SoundType type)
    {
        if (clipCache.ContainsKey(type)) return clipCache[type];
        
        AudioClip clip = null;
        switch (type)
        {
            case SoundType.MenuAmbiance:  clip = MakeMenuAmbiance(); break;
            case SoundType.GameAmbiance:  clip = MakeGameAmbiance(); break;
            case SoundType.ButtonClick:   clip = MakeButtonClick(); break;
            case SoundType.GameStart:     clip = MakeGameStart(); break;
            case SoundType.StonePlaced:   clip = MakeStonePlaced(); break;
            case SoundType.StonePick:     clip = MakeStonePick(); break;
            case SoundType.StoneDrag:     clip = MakeStoneDrag(); break;
            case SoundType.Collision:     clip = MakeCollision(); break;
            case SoundType.TurnChange:    clip = MakeTurnChange(); break;
            case SoundType.Penalty:       clip = MakePenalty(); break;
            case SoundType.Win:           clip = MakeWin(); break;
        }
        
        if (clip != null) clipCache[type] = clip;
        return clip;
    }

    public void Play(SoundType type)
    {
        switch (type)
        {
            case SoundType.MenuAmbiance:  StartAmbiance(type); return;
            case SoundType.GameAmbiance:  StartAmbiance(type); return;
            case SoundType.ButtonClick:   PlayOneShot(GetCachedClip(type),  0.55f); return;
            case SoundType.GameStart:     PlayOneShot(GetCachedClip(type),  0.70f); return;
            case SoundType.StonePlaced:   PlayOneShot(GetCachedClip(type),  0.75f); return;
            case SoundType.StonePick:     PlayOneShot(GetCachedClip(type),  0.55f); return;
            case SoundType.StoneDrag:     PlayOneShot(GetCachedClip(type),  0.40f); return;
            case SoundType.Collision:     PlayOneShot(GetCachedClip(type),  0.75f); return;
            case SoundType.TurnChange:    PlayOneShot(GetCachedClip(type),  0.45f); return;
            case SoundType.Penalty:       PlayOneShot(GetCachedClip(type),  0.65f); return;
            case SoundType.Win:           PlayOneShot(GetCachedClip(type),  0.80f); return;
        }
    }

    public void StopAmbiance()
    {
        if (ambiancePlaying)
        {
            ambianceSource.Stop();
            ambiancePlaying = false;
        }
    }

    // ──────────────────────────────────────────────
    //  PLAYBACK HELPERS
    // ──────────────────────────────────────────────

    private void PlayOneShot(AudioClip clip, float volume)
    {
        if (clip == null) return;
        AudioSource src = GetFreeSource();
        src.clip   = clip;
        src.volume = volume;
        src.pitch  = 1f;
        src.loop   = false;
        src.Play();
    }

    private AudioSource GetFreeSource()
    {
        // Boşta bir kaynak bul; bulunamazsa sıradan bir sonrakini kullan
        for (int i = 0; i < POOL_SIZE; i++)
        {
            int idx = (poolIdx + i) % POOL_SIZE;
            if (!sourcePools[idx].isPlaying)
            {
                poolIdx = idx;
                return sourcePools[idx];
            }
        }
        poolIdx = (poolIdx + 1) % POOL_SIZE;
        return sourcePools[poolIdx];
    }

    private SoundType? currentAmbianceType = null;
    private void StartAmbiance(SoundType type)
    {
        if (currentAmbianceType == type && ambiancePlaying) return;

        StopAmbiance();

        ambianceSource.clip = GetCachedClip(type);
        if (type == SoundType.MenuAmbiance)
        {
            ambianceSource.volume = 0.35f;
        }
        else if (type == SoundType.GameAmbiance)
        {
            ambianceSource.volume = 0.28f;
        }

        ambianceSource.Play();
        ambiancePlaying = true;
        currentAmbianceType = type;
    }

    // ──────────────────────────────────────────────
    //  SES ÜRETİCİLERİ
    //  Her metot bir AudioClip döner
    // ──────────────────────────────────────────────

    /// <summary>
    /// Menü arkaplan ambiyansı – Elektronik, pulsing synth döngüsü (~4 sn)
    /// Katmanlı: alçak drone + üst neon frekans
    /// </summary>
    private AudioClip MakeMenuAmbiance()
    {
        float dur    = 2.0f; // Optimizasyon: Mobil cihazlarda donmayı önlemek için 4'ten 2 saniyeye düşürüldü
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        float bpm = 124f;
        float beatInterval = 60f / bpm;

        // Akorlar (Frekanslar): Am (A3, C4, E4), F (F3, A3, C4)
        float[][] chords = {
            new float[] { 220f, 261.63f, 329.63f }, // Am
            new float[] { 174.61f, 220f, 261.63f }  // F
        };

        for (int i = 0; i < samps; i++)
        {
            float t = (float)i / SAMPLE_RATE;
            int chordIdx = Mathf.Min((int)(t / 1.0f), chords.Length - 1);
            float[] currentChord = chords[chordIdx];

            // IL2CPP ve mobil işlemci optimizasyonu için System.Math kullanıldı
            
            // 1. Kick: Her vuruşta (0.5s)
            float beatT = t % beatInterval;
            float kickEnv = (float)System.Math.Exp(-beatT * 18f);
            float kick = (float)System.Math.Sin(2 * System.Math.PI * 55f * (1f - beatT * 2f)) * kickEnv * 0.45f;

            // 2. Snare: Her ikinci vuruşta
            float snareT = (t + beatInterval) % (beatInterval * 2f);
            float snareEnv = (float)System.Math.Exp(-snareT * 25f);
            float snare = (PseudoNoise(i) * 2f - 1f) * snareEnv * 0.12f;

            // 3. Bas
            float bassFreq = currentChord[0] * 0.5f;
            float bassGate = (t % (beatInterval / 2f) < (beatInterval / 4f)) ? 1f : 0.6f;
            float bass = (float)System.Math.Sin(2 * System.Math.PI * bassFreq * t) * 0.2f * bassGate;

            // 4. Arpej
            float arpInterval = beatInterval / 4f;
            int arpIdx = Mathf.FloorToInt((t / arpInterval) % 4);
            float arpFreq = (arpIdx < 3) ? currentChord[arpIdx] : currentChord[1] * 2f; 
            float arpEnv = (float)System.Math.Exp(-(t % arpInterval) * 12f);
            float arp = (float)System.Math.Sin(2 * System.Math.PI * arpFreq * 2f * t) * arpEnv * 0.15f;

            // 5. Atmosferik Pad
            float pad = 0f;
            foreach (float freq in currentChord)
            {
                pad += (float)System.Math.Sin(2 * System.Math.PI * freq * t) * 0.05f;
            }

            data[i] = (kick + snare + bass + arp + pad) * 0.9f;
        }

        ApplyFadeInOut(data, SAMPLE_RATE, 0.15f);
        return MakeClip(data, "RichMenuSong_2s");
    }

    /// <summary>
    /// Oyun içi fon müziği - "Super Smooth" Ambient
    /// </summary>
    private AudioClip MakeGameAmbiance()
    {
        float dur    = 2.0f; // Maksimum Optimizasyon: Mobil cihazlarda donmayı kesin engellemek için 2 saniyeye düşürüldü
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];
        
        // Akorlar (Frekanslar): Çok derin, sıcak (Dm7, Am7)
        float[][] chords = {
            new float[] { 73.42f, 87.31f, 110.00f, 130.81f }, // Dm7 (Derin)
            new float[] { 55.00f, 65.41f, 82.41f, 98.00f }    // Am7 (Derin)
        };

        float prevSample = 0f;

        for (int i = 0; i < samps; i++)
        {
            float t = (float)i / SAMPLE_RATE;
            
            // 2 saniyede bir akor değişir
            float chordT = (t / 2.0f);
            int chordIdx = Mathf.Min(Mathf.FloorToInt(chordT), chords.Length - 1);
            float[] currentChord = chords[chordIdx];
            
            // Pad sentezi: Aşırı işlemci yükünü önlemek için detune katmanları kaldırıldı
            float pad = 0f;
            foreach (float freq in currentChord) {
                // C# Math.Sin kullanımı Mathf'e göre IL2CPP'de daha hafiftir.
                pad += (float)System.Math.Sin(2 * System.Math.PI * freq * t) * 0.15f;
            }

            // Yavaş "Breathing" (Nefes alma) efekti
            float breathe = 0.5f + 0.35f * (float)System.Math.Sin(t * 0.5f);
            
            // Virtual Low-Pass Filter
            float currentRaw = pad * breathe;
            float filtered = (currentRaw + prevSample) * 0.5f;
            prevSample = filtered;

            data[i] = Mathf.Clamp(filtered, -1f, 1f) * 0.75f;
        }

        ApplyFadeInOut(data, SAMPLE_RATE, 0.2f);
        return MakeClip(data, "SuperSmoothAmbient_V4");
    }

    /// <summary>
    /// Buton tıklama – kısa enerjik whoosh + click transient
    /// </summary>
    private AudioClip MakeButtonClick()
    {
        float dur    = 0.18f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        for (int i = 0; i < samps; i++)
        {
            float t   = (float)i / SAMPLE_RATE;
            float env = (float)System.Math.Exp(-t * 18f); // Hızlı decay

            // Click transient (yüksek frekans patlayışı)
            float click = (float)System.Math.Sin(2 * Mathf.PI * 1200f * t) * env;

            // Swoosh (frekans hızla düşer)
            float sweepFreq = Mathf.Lerp(800f, 200f, t / dur);
            float sweep = (float)System.Math.Sin(2 * Mathf.PI * sweepFreq * t) * env * 0.5f;

            data[i] = (click + sweep) * 0.85f;
        }

        return MakeClip(data, "ButtonClick");
    }

    /// <summary>
    /// Oyun başlangıcı – yükselen dramatik güç sesi
    /// </summary>
    private AudioClip MakeGameStart()
    {
        float dur    = 1.2f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        for (int i = 0; i < samps; i++)
        {
            float t   = (float)i / SAMPLE_RATE;
            float env = Mathf.Pow(1f - (t / dur), 0.5f) * Mathf.Min(t / 0.05f, 1f);

            // Yükselen frekans sweep: 100 → 600 Hz
            float freq = Mathf.Lerp(100f, 600f, t / dur);
            float sweep = (float)System.Math.Sin(2 * Mathf.PI * freq * t);

            // Harmonik katmanı
            float harm = (float)System.Math.Sin(2 * Mathf.PI * freq * 2f * t) * 0.35f;
            float harm2 = (float)System.Math.Sin(2 * Mathf.PI * freq * 3f * t) * 0.15f;

            // Gürültü katmanı (güç hissi verir)
            float noise = (PseudoNoise(i) * 2f - 1f) * 0.08f;

            data[i] = (sweep + harm + harm2 + noise) * env * 0.9f;
        }

        ApplyFadeInOut(data, SAMPLE_RATE, 0.03f);
        return MakeClip(data, "GameStart");
    }

    /// <summary>
    /// Taş yerleştirme – metalik tokmak + manyetik rezonans
    /// </summary>
    private AudioClip MakeStonePlaced()
    {
        float dur    = 0.65f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        for (int i = 0; i < samps; i++)
        {
            float t = (float)i / SAMPLE_RATE;

            // 1. Keskin Manyetik "Click" (Üst Frekans)
            float clickEnv = (float)System.Math.Exp(-t * 40f);
            float click = (float)System.Math.Sin(2 * Mathf.PI * 1800f * t) * clickEnv;

            // 2. Fiziksel "Thump" (Alt Frekans - Yere oturma hissi)
            float thumpEnv = (float)System.Math.Exp(-t * 25f);
            float thump = (float)System.Math.Sin(2 * Mathf.PI * 90f * (1f - t * 5f)) * thumpEnv * 1.2f;

            // 3. Manyetik Çınlama (Resonans)
            float resEnv = (float)System.Math.Exp(-t * 8f);
            float ring = (float)System.Math.Sin(2 * Mathf.PI * 440f * t) * resEnv * 0.3f;

            // 4. White noise patlaması (Çok kısa transient)
            float noise = (PseudoNoise(i) * 2f - 1f) * (float)System.Math.Exp(-t * 80f) * 0.5f;

            data[i] = Mathf.Clamp(click + thump + ring + noise, -1f, 1f) * 0.9f;
        }

        return MakeClip(data, "StonePlacedHeavy");
    }

    /// <summary>
    /// Taşı rezervden alırken çıkan ses - Yükselen manyetik vınlama
    /// </summary>
    private AudioClip MakeStonePick()
    {
        float dur    = 0.25f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        for (int i = 0; i < samps; i++)
        {
            float t = (float)i / SAMPLE_RATE;
            float progress = t / dur;
            
            // Yükselen frekans 300 -> 800 Hz
            float freq = Mathf.Lerp(300f, 800f, progress);
            float env = (float)System.Math.Sin(Mathf.PI * progress); // Ortada şişkin
            
            data[i] = (float)System.Math.Sin(2 * Mathf.PI * freq * t) * env * 0.7f;
        }

        return MakeClip(data, "StonePickRising");
    }

    /// <summary>
    /// Taşı alma / sürükleme başlangıcı – yumuşak manyetik çekim sesi
    /// </summary>
    private AudioClip MakeStoneDrag()
    {
        float dur    = 0.22f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        for (int i = 0; i < samps; i++)
        {
            float t   = (float)i / SAMPLE_RATE;
            // Hafif yükselen whoosh: 250 → 500 Hz
            float freq = Mathf.Lerp(250f, 500f, t / dur);
            float env  = (float)System.Math.Sin(Mathf.PI * t / dur); // Ortada yüksek
            data[i] = (float)System.Math.Sin(2 * Mathf.PI * freq * t) * env * 0.6f;
        }

        return MakeClip(data, "StoneDrag");
    }

    /// <summary>
    /// Taş çarpışması – güçlü darbe + dağılan enerji
    /// </summary>
    private AudioClip MakeCollision()
    {
        float dur    = 0.70f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        for (int i = 0; i < samps; i++)
        {
            float t = (float)i / SAMPLE_RATE;

            // Güçlü impact transient
            float impEnv = (float)System.Math.Exp(-t * 15f);
            float impact = (float)System.Math.Sin(2 * Mathf.PI * 180f * t) * impEnv;

            // Crunch noise
            float noise = (PseudoNoise(i) * 2f - 1f) * (float)System.Math.Exp(-t * 20f) * 0.55f;

            // Düşen enerji "boom"
            float boomFreq = Mathf.Lerp(200f, 60f, t / dur);
            float boom = (float)System.Math.Sin(2 * Mathf.PI * boomFreq * t) * (float)System.Math.Exp(-t * 8f) * 0.35f;

            data[i] = Mathf.Clamp((impact + noise + boom) * 0.9f, -1f, 1f);
        }

        return MakeClip(data, "Collision");
    }

    /// <summary>
    /// Sıra değişimi – neon chime (iki ton)
    /// </summary>
    private AudioClip MakeTurnChange()
    {
        float dur    = 0.45f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        float[] notes = { 660f, 880f }; // İki ton: artan
        float noteDur = dur / notes.Length;

        for (int i = 0; i < samps; i++)
        {
            float t       = (float)i / SAMPLE_RATE;
            int   noteIdx = Mathf.Min((int)(t / noteDur), notes.Length - 1);
            float localT  = t - noteIdx * noteDur;
            float env     = (float)System.Math.Exp(-localT * 12f) * Mathf.Min(localT / 0.005f, 1f);

            float freq    = notes[noteIdx];
            float tone    = (float)System.Math.Sin(2 * Mathf.PI * freq * t) * env;
            float harm    = (float)System.Math.Sin(2 * Mathf.PI * freq * 2f * t) * env * 0.2f;

            data[i] = (tone + harm) * 0.8f;
        }

        return MakeClip(data, "TurnChange");
    }

    /// <summary>
    /// Ceza sesi – rahatsız edici inen tone
    /// </summary>
    private AudioClip MakePenalty()
    {
        float dur    = 0.55f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        for (int i = 0; i < samps; i++)
        {
            float t = (float)i / SAMPLE_RATE;
            // İnen sweep: 500 → 120 Hz (bozuk/kötü his)
            float freq = Mathf.Lerp(500f, 120f, t / dur);
            float env  = (float)System.Math.Exp(-t * 4f) * Mathf.Min(t / 0.01f, 1f);

            // Küçük sapma (detuned) – rahatsız edici
            float detuned = (float)System.Math.Sin(2 * Mathf.PI * (freq * 1.04f) * t);
            float main    = (float)System.Math.Sin(2 * Mathf.PI * freq * t);

            data[i] = ((main + detuned * 0.4f) * env) * 0.9f;
        }

        return MakeClip(data, "Penalty");
    }

    /// <summary>
    /// Kazanma sesi – yükselen arpeji + parlak son
    /// </summary>
    private AudioClip MakeWin()
    {
        float dur    = 1.6f;
        int   samps  = Mathf.CeilToInt(SAMPLE_RATE * dur);
        float[] data = new float[samps];

        // Do Majör arpeji: Do-Mi-Sol-Do(oktav)
        float[] freqs   = { 262f, 330f, 392f, 524f, 660f };
        float   noteLen = 0.22f;

        for (int i = 0; i < samps; i++)
        {
            float t = (float)i / SAMPLE_RATE;

            float sample = 0f;
            for (int n = 0; n < freqs.Length; n++)
            {
                float noteStart = n * noteLen;
                float noteEnd   = noteStart + noteLen * 1.4f; // Biraz uzun (reverb hissi)
                if (t >= noteStart && t < noteEnd)
                {
                    float lt   = t - noteStart;
                    float nEnv = (float)System.Math.Exp(-lt * 6f) * Mathf.Min(lt / 0.01f, 1f);
                    sample += (float)System.Math.Sin(2 * Mathf.PI * freqs[n] * t) * nEnv * 0.5f;
                    sample += (float)System.Math.Sin(2 * Mathf.PI * freqs[n] * 2f * t) * nEnv * 0.15f;
                }
            }

            // Genel envelope
            float globalEnv = Mathf.Clamp01(1f - (t - 1.2f) / 0.4f); // Son 0.4sn fade out
            data[i] = Mathf.Clamp(sample * globalEnv, -1f, 1f);
        }

        return MakeClip(data, "Win");
    }

    // ──────────────────────────────────────────────
    //  YARDIMCI METOTLAR
    // ──────────────────────────────────────────────

    private AudioClip MakeClip(float[] monoSamples, string name)
    {
        // Android uyumluluğu: Stereo (2 kanal) AudioClip oluştur.
        // Bazı Android cihazlarda mono AudioClip sessiz kalıyor.
        int stereoLength = monoSamples.Length * 2;
        float[] stereoData = new float[stereoLength];
        for (int i = 0; i < monoSamples.Length; i++)
        {
            stereoData[i * 2]     = monoSamples[i]; // Sol kanal
            stereoData[i * 2 + 1] = monoSamples[i]; // Sağ kanal
        }

        AudioClip clip = AudioClip.Create(name, monoSamples.Length, 2, SAMPLE_RATE, false);
        clip.SetData(stereoData, 0);
        return clip;
    }

    /// <summary>
    /// Deterministik sahte-rastgele gürültü üretici.
    /// Random.value Android'de prosedürel ses üretiminde sorun çıkarır.
    /// </summary>
    private static float PseudoNoise(int seed)
    {
        seed = (seed * 1103515245 + 12345) & 0x7fffffff;
        return (float)seed / 0x7fffffff;
    }

    /// <summary>Başlangıç ve bitişe kısa fade uygular (döngü dikişini gizler)</summary>
    private void ApplyFadeInOut(float[] data, int sampleRate, float fadeDuration)
    {
        int fadeSamples = Mathf.CeilToInt(sampleRate * fadeDuration);
        for (int i = 0; i < fadeSamples && i < data.Length; i++)
        {
            float t = (float)i / fadeSamples;
            data[i] *= t;
            data[data.Length - 1 - i] *= t;
        }
    }
}
