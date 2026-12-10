using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARSmartPet.Core
{
    /// <summary>
    /// Quản lý toàn bộ hiệu ứng âm thanh (SFX & giọng chim sẻ) cho AR và Mini-Game.
    /// Tự tổng hợp PCM mượt bằng AudioClip.Create (có fade-in/out 5ms, không cần asset ngoài),
    /// đồng thời ưu tiên phát AudioClip thật nếu được gán sẵn trong Inspector.
    /// </summary>
    public class PetAudioManager : MonoBehaviour
    {
        public static PetAudioManager Instance { get; private set; }

        private const string MutePrefsKey = "arpet_audio_muted";
        private const int SampleRate = 44100;

        public event Action<bool> OnMuteChanged;

        [Header("Âm lượng & Trạng thái")]
        [Range(0f, 1f)]
        [SerializeField] private float masterVolume = 0.85f;

        [Header("AudioClip Thật Tùy Chọn (Để trống sẽ dùng âm thanh tổng hợp)")]
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip placePetClip;
        [SerializeField] private AudioClip chirpClip;
        [SerializeField] private AudioClip jumpClip;
        [SerializeField] private AudioClip doubleJumpClip;
        [SerializeField] private AudioClip wingFlapClip;
        [SerializeField] private AudioClip whooshClip;
        [SerializeField] private AudioClip footstepClip;
        [SerializeField] private AudioClip peckClip;
        [SerializeField] private AudioClip eatCrunchClip;
        [SerializeField] private AudioClip splashClip;
        [SerializeField] private AudioClip fearClip;
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip knockoutClip;
        [SerializeField] private AudioClip shutterClip;
        [SerializeField] private AudioClip pickupClip;
        [SerializeField] private AudioClip rarePickupClip;
        [SerializeField] private AudioClip ballKickClip;
        [SerializeField] private AudioClip successChimeClip;
        [SerializeField] private AudioClip warnClip;

        private AudioSource _sfxSource;
        private bool _isMuted;
        private readonly Dictionary<string, float> _lastPlayedTime = new Dictionary<string, float>();
        private readonly List<AudioClip> _generatedClips = new List<AudioClip>();

        public bool IsMuted => _isMuted;

        public static PetAudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            PetAudioManager existing = FindFirstObjectByType<PetAudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject services = GameObject.Find("AppServices");
            if (services == null)
            {
                services = new GameObject("PetAudioManager");
            }
            return services.AddComponent<PetAudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            _isMuted = PlayerPrefs.GetInt(MutePrefsKey, 0) == 1;

            _sfxSource = GetComponent<AudioSource>();
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
            }
            _sfxSource.playOnAwake = false;
            _sfxSource.loop = false;
            _sfxSource.spatialBlend = 0f;

            EnsureSynthesizedClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            for (int i = 0; i < _generatedClips.Count; i++)
            {
                if (_generatedClips[i] != null)
                {
                    Destroy(_generatedClips[i]);
                }
            }
            _generatedClips.Clear();
        }

        public void SetMuted(bool muted)
        {
            _isMuted = muted;
            PlayerPrefs.SetInt(MutePrefsKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            OnMuteChanged?.Invoke(_isMuted);
        }

        public void ToggleMute()
        {
            SetMuted(!_isMuted);
            if (!_isMuted)
            {
                PlayUiClick();
            }
        }

        public void PlayUiClick() => PlayClip("ui", uiClickClip, 0.45f, 1.0f, 0.05f, 0.04f);
        public void PlayPlacePet() => PlayClip("place", placePetClip, 0.75f, 1.0f, 0.03f, 0.1f);
        public void PlayChirp(bool excited = false) => PlayClip("chirp", chirpClip, 0.72f, excited ? 1.12f : 1.0f, 0.08f, 0.12f);
        public void PlayJump(bool isDouble = false) => PlayClip("jump", isDouble ? doubleJumpClip : jumpClip, 0.65f, 1.0f, 0.06f, 0.06f);
        public void PlayWingFlap() => PlayClip("wing", wingFlapClip, 0.60f, 1.0f, 0.08f, 0.18f);
        public void PlayWhoosh() => PlayClip("whoosh", whooshClip, 0.55f, 1.0f, 0.08f, 0.12f);
        public void PlayFootstep(bool fastRun = false) => PlayClip("step", footstepClip, fastRun ? 0.36f : 0.28f, fastRun ? 1.18f : 1.0f, 0.10f, fastRun ? 0.16f : 0.28f);
        public void PlayPeck() => PlayClip("peck", peckClip, 0.65f, 1.0f, 0.06f, 0.08f);
        public void PlayEatCrunch() => PlayClip("eat", eatCrunchClip, 0.72f, 1.0f, 0.06f, 0.15f);
        public void PlaySplash() => PlayClip("splash", splashClip, 0.75f, 1.0f, 0.05f, 0.20f);
        public void PlayFear() => PlayClip("fear", fearClip, 0.68f, 1.0f, 0.05f, 0.20f);
        public void PlayHit() => PlayClip("hit", hitClip, 0.80f, 1.0f, 0.05f, 0.12f);
        public void PlayKnockout() => PlayClip("ko", knockoutClip, 0.85f, 1.0f, 0.02f, 0.25f);
        public void PlayCameraShutter() => PlayClip("shutter", shutterClip, 0.70f, 1.0f, 0.02f, 0.20f);
        public void PlayPickup(bool rare = false) => PlayClip("pickup", rare ? rarePickupClip : pickupClip, rare ? 0.80f : 0.62f, 1.0f, 0.07f, 0.04f);
        public void PlayBallKick() => PlayClip("kick", ballKickClip, 0.78f, 1.0f, 0.08f, 0.12f);
        public void PlaySuccessChime() => PlayClip("success", successChimeClip, 0.72f, 1.0f, 0.02f, 0.15f);
        public void PlayWarn() => PlayClip("warn", warnClip, 0.60f, 1.0f, 0.02f, 0.15f);

        private void PlayClip(string key, AudioClip clip, float volumeScale, float basePitch, float pitchJitter, float cooldown)
        {
            if (_isMuted || clip == null || _sfxSource == null) return;

            float now = Time.unscaledTime;
            if (_lastPlayedTime.TryGetValue(key, out float prev) && (now - prev) < cooldown)
            {
                return;
            }
            _lastPlayedTime[key] = now;

            _sfxSource.pitch = Mathf.Clamp(basePitch + UnityEngine.Random.Range(-pitchJitter, pitchJitter), 0.7f, 1.4f);
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(masterVolume * volumeScale));
        }

        private void EnsureSynthesizedClips()
        {
            if (uiClickClip == null) uiClickClip = Register(SynthNoiseBurst("Synth_UiClick", 0.028f, 0.45f, 0.6f));
            if (placePetClip == null) placePetClip = Register(SynthArpeggio("Synth_PlacePet", new[] { 660f, 880f, 1320f }, 0.085f, 0.35f));
            if (chirpClip == null) chirpClip = Register(SynthChirp("Synth_SparrowChirp"));
            if (jumpClip == null) jumpClip = Register(SynthSweep("Synth_Jump", 420f, 920f, 0.14f, 0.38f));
            if (doubleJumpClip == null) doubleJumpClip = Register(SynthDoubleWing("Synth_DoubleJump"));
            if (wingFlapClip == null) wingFlapClip = Register(SynthWingFlaps("Synth_WingFlap", 4));
            if (whooshClip == null) whooshClip = Register(SynthNoiseSweep("Synth_Whoosh", 0.18f, 0.42f));
            if (footstepClip == null) footstepClip = Register(SynthNoiseBurst("Synth_Footstep", 0.045f, 0.32f, 0.25f));
            if (peckClip == null) peckClip = Register(SynthSweep("Synth_Peck", 1150f, 480f, 0.06f, 0.42f));
            if (eatCrunchClip == null) eatCrunchClip = Register(SynthCrunch("Synth_EatCrunch"));
            if (splashClip == null) splashClip = Register(SynthSplash("Synth_Splash"));
            if (fearClip == null) fearClip = Register(SynthVibratoChirp("Synth_Fear", 1950f, 1450f, 0.24f));
            if (hitClip == null) hitClip = Register(SynthSweep("Synth_Hit", 320f, 95f, 0.18f, 0.55f));
            if (knockoutClip == null) knockoutClip = Register(SynthKnockout("Synth_Knockout"));
            if (shutterClip == null) shutterClip = Register(SynthShutter("Synth_Shutter"));
            if (pickupClip == null) pickupClip = Register(SynthSweep("Synth_Pickup", 880f, 1320f, 0.10f, 0.36f));
            if (rarePickupClip == null) rarePickupClip = Register(SynthArpeggio("Synth_RarePickup", new[] { 880f, 1175f, 1568f }, 0.08f, 0.38f));
            if (ballKickClip == null) ballKickClip = Register(SynthSweep("Synth_BallKick", 240f, 75f, 0.11f, 0.55f));
            if (successChimeClip == null) successChimeClip = Register(SynthArpeggio("Synth_Success", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.095f, 0.35f));
            if (warnClip == null) warnClip = Register(SynthArpeggio("Synth_Warn", new[] { 340f, 260f }, 0.11f, 0.35f));
        }

        private AudioClip Register(AudioClip clip)
        {
            if (clip != null) _generatedClips.Add(clip);
            return clip;
        }

        private static AudioClip CreateClip(string name, float[] samples)
        {
            ApplyEdgeFade(samples, Mathf.Min(samples.Length / 4, (int)(SampleRate * 0.005f)));
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void ApplyEdgeFade(float[] samples, int fadeSamples)
        {
            if (fadeSamples <= 0) return;
            for (int i = 0; i < fadeSamples && i < samples.Length; i++)
            {
                float k = (float)i / fadeSamples;
                samples[i] *= k;
                int tail = samples.Length - 1 - i;
                samples[tail] *= k;
            }
        }

        private static AudioClip SynthSweep(string name, float startHz, float endHz, float duration, float amp)
        {
            int count = Mathf.Max(256, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = (1f - t) * (1f - t * 0.3f);
                data[i] = Mathf.Sin(phase) * amp * env;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthChirp(string name)
        {
            // Hai tiếng "chíp chíp" chim sẻ (2100 -> 3400Hz rồi 2300 -> 3700Hz)
            float duration = 0.24f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float sec = (float)i / SampleRate;
                float sample = 0f;
                if (sec < 0.09f)
                {
                    float u = sec / 0.09f;
                    float freq = Mathf.Lerp(2100f, 3450f, Mathf.Sin(u * Mathf.PI * 0.65f));
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    sample = Mathf.Sin(phase) * Mathf.Sin(u * Mathf.PI) * 0.38f;
                }
                else if (sec >= 0.13f && sec <= 0.23f)
                {
                    float u = (sec - 0.13f) / 0.10f;
                    float freq = Mathf.Lerp(2300f, 3750f, Mathf.Sin(u * Mathf.PI * 0.65f));
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    sample = Mathf.Sin(phase) * Mathf.Sin(u * Mathf.PI) * 0.42f;
                }
                data[i] = sample;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthDoubleWing(string name)
        {
            float duration = 0.22f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(17);
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(580f, 1280f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float flapEnv = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f));
                float air = ((float)rng.NextDouble() * 2f - 1f) * 0.18f * flapEnv;
                data[i] = (Mathf.Sin(phase) * 0.30f * (1f - t)) + air;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthWingFlaps(string name, int flaps)
        {
            float duration = 0.55f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * flaps)), 1.6f);
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.72f + white * 0.28f;
                data[i] = lp * pulse * 0.55f * (1f - t * 0.25f);
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthNoiseBurst(string name, float duration, float amp, float brightness)
        {
            int count = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * (1f - brightness) + white * brightness;
                data[i] = lp * amp * (1f - t);
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthNoiseSweep(string name, float duration, float amp)
        {
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(99);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float white = (float)rng.NextDouble() * 2f - 1f;
                float cutoff = Mathf.Lerp(0.15f, 0.55f, Mathf.Sin(t * Mathf.PI));
                lp = lp * (1f - cutoff) + white * cutoff;
                data[i] = lp * amp * Mathf.Sin(t * Mathf.PI);
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthCrunch(string name)
        {
            float duration = 0.28f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(2026);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float burst = (t < 0.35f) ? (1f - t / 0.35f) : (t > 0.50f ? (1f - (t - 0.50f) / 0.50f) : 0f);
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.45f + white * 0.55f;
                data[i] = lp * burst * 0.45f;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthSplash(string name)
        {
            float duration = 0.35f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(77);
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.65f + white * 0.35f;
                float bubbleFreq = Mathf.Lerp(360f, 980f, t);
                phase += 2f * Mathf.PI * bubbleFreq / SampleRate;
                float bubble = Mathf.Sin(phase) * 0.18f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f));
                data[i] = (lp * 0.45f * (1f - t)) + bubble;
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthVibratoChirp(string name, float f1, float f2, float duration)
        {
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float vib = Mathf.Sin(t * Mathf.PI * 12f) * 260f;
                float freq = Mathf.Lerp(f1, f2, t) + vib;
                phase += 2f * Mathf.PI * freq / SampleRate;
                data[i] = Mathf.Sin(phase) * 0.34f * Mathf.Sin(t * Mathf.PI);
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthArpeggio(string name, float[] notesHz, float noteDur, float amp)
        {
            int noteSamples = Mathf.RoundToInt(SampleRate * noteDur);
            int total = noteSamples * notesHz.Length;
            float[] data = new float[total];
            for (int n = 0; n < notesHz.Length; n++)
            {
                float phase = 0f;
                float freq = notesHz[n];
                int offset = n * noteSamples;
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * (1f - t * 0.7f);
                    data[offset + i] = Mathf.Sin(phase) * amp * env;
                }
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthKnockout(string name)
        {
            float duration = 0.42f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(420f, 110f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                data[i] = Mathf.Sin(phase) * 0.44f * (1f - t);
            }
            return CreateClip(name, data);
        }

        private static AudioClip SynthShutter(string name)
        {
            float duration = 0.11f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(314);
            for (int i = 0; i < count; i++)
            {
                float sec = (float)i / SampleRate;
                float env = (sec < 0.025f) ? 1f : (sec > 0.06f && sec < 0.095f ? 0.8f : 0f);
                data[i] = ((float)rng.NextDouble() * 2f - 1f) * 0.40f * env;
            }
            return CreateClip(name, data);
        }
    }
}
