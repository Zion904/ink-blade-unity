using UnityEngine;

namespace InkBlade.Combat
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class CombatAudioSynth : MonoBehaviour
    {
        private const int SampleRate = 44100;

        private AudioSource _source;
        private AudioClip _lightSwingClip;
        private AudioClip _iaiDingClip;
        private AudioClip _iaiChuaFullClip;
        private AudioClip _iaiChuaLightClip;
        private AudioClip _bambooSliceClip;
        private AudioClip _dummyHitLightClip;
        private AudioClip _dummyHitHeavyClip;
        private AudioClip _deflectClangClip;
        private AudioClip _blockThudClip;
        private AudioClip _perilousWarnClip;
        private AudioClip _talismanStickClip;
        private AudioClip _talismanDetonateClip;
        private AudioClip _mikiriStompClip;
        private AudioClip _issenSheathClip;
        private AudioClip _issenBurstClip;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            _lightSwingClip = CreateWhooshClip("SFX_LightSwing", 0.14f, 520f, 180f, 0.35f, 101);
            _iaiDingClip = CreateDingClip("SFX_IaiDing", 0.48f);
            _iaiChuaFullClip = CreateIaiChuaClip("SFX_IaiChua_Full", 0.28f, true, 202);
            _iaiChuaLightClip = CreateIaiChuaClip("SFX_IaiChua_Light", 0.20f, false, 203);
            _bambooSliceClip = CreateBambooSliceClip("SFX_BambooSlice", 0.16f, 303);
            _dummyHitLightClip = CreateHitThudClip("SFX_DummyHit_Light", 0.13f, 145f, 0.55f, 404);
            _dummyHitHeavyClip = CreateHitThudClip("SFX_DummyHit_Heavy", 0.22f, 105f, 0.85f, 405);
            _deflectClangClip = CreateDeflectClangClip("SFX_DeflectClang", 0.34f, 505);
            _blockThudClip = CreateHitThudClip("SFX_BlockThud", 0.14f, 190f, 0.55f, 606);
            _perilousWarnClip = CreatePerilousWarningClip("SFX_PerilousWarn", 0.58f);
            _talismanStickClip = CreateTalismanStickClip("SFX_TalismanStick", 0.14f, 707);
            _talismanDetonateClip = CreateDetonateClip("SFX_TalismanDetonate", 0.38f, 808);
            _mikiriStompClip = CreateHitThudClip("SFX_MikiriStomp", 0.20f, 120f, 0.90f, 909);
            _issenSheathClip = CreateSheathClickClip("SFX_IssenSheath", 0.30f);
            _issenBurstClip = CreateDetonateClip("SFX_IssenBurst", 0.50f, 1010);
        }

        public void PlayLightSwing() => Play(_lightSwingClip, 0.65f);
        public void PlayIaiDing() => Play(_iaiDingClip, 0.85f);
        public void PlayIaiChua(bool fullCharged) => Play(fullCharged ? _iaiChuaFullClip : _iaiChuaLightClip, fullCharged ? 0.9f : 0.7f);
        public void PlayBambooSlice() => Play(_bambooSliceClip, 0.8f);
        public void PlayDummyHit(bool heavy) => Play(heavy ? _dummyHitHeavyClip : _dummyHitLightClip, heavy ? 0.85f : 0.65f);
        public void PlayDeflectClang() => Play(_deflectClangClip, 0.9f);
        public void PlayBlockThud() => Play(_blockThudClip, 0.75f);
        public void PlayPerilousWarning() => Play(_perilousWarnClip, 0.8f);
        public void PlayTalismanStick() => Play(_talismanStickClip, 0.8f);
        public void PlayTalismanDetonate() => Play(_talismanDetonateClip, 0.95f);
        public void PlayMikiriStomp() => Play(_mikiriStompClip, 0.9f);
        public void PlayIssenSheathClick() => Play(_issenSheathClip, 0.95f);
        public void PlayIssenBurst() => Play(_issenBurstClip, 1.0f);

        private void Play(AudioClip clip, float volume)
        {
            if (_source != null && clip != null)
            {
                _source.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip CreateWhooshClip(string name, float duration, float startHz, float endHz, float gain, int seed)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(seed);
            var filtered = 0f;
            var phase = 0f;

            for (var i = 0; i < count; i++)
            {
                var t = (float)i / count;
                var env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                filtered = Mathf.Lerp(filtered, noise, 0.12f + (1f - t) * 0.18f);
                var freq = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                var bladeAir = (noise - filtered) * 0.35f * Mathf.Exp(-t * 4.5f);
                data[i] = Mathf.Clamp((filtered * 0.72f + bladeAir + Mathf.Sin(phase) * 0.12f) * env * gain * 1.15f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateDingClip(string name, float duration)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            const float f0 = 1760f;
            const float twoPi = 2f * Mathf.PI;

            for (var i = 0; i < count; i++)
            {
                var time = (float)i / SampleRate;
                var attack = Mathf.Clamp01(time / 0.002f);
                var s1 = Mathf.Sin(twoPi * f0 * time) * Mathf.Exp(-time * 7.5f);
                var s2 = Mathf.Sin(twoPi * (f0 * 2f) * time) * Mathf.Exp(-time * 12f) * 0.48f;
                var s3 = Mathf.Sin(twoPi * (f0 * 3f) * time) * Mathf.Exp(-time * 19f) * 0.25f;
                data[i] = Mathf.Clamp((s1 + s2 + s3) * attack * 0.6f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateIaiChuaClip(string name, float duration, bool fullCharged, int seed)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(seed);
            var hpPrev = 0f;
            var prevNoise = 0f;
            var scrapePhase = 0f;
            var scrapeGain = fullCharged ? 0.34f : 0.2f;

            for (var i = 0; i < count; i++)
            {
                var t = (float)i / count;
                var env = Mathf.Pow(1f - t, 1.45f) * Mathf.Clamp01(t / 0.04f);
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Simple high-pass for sharp blade-draw hiss.
                hpPrev = 0.88f * (hpPrev + noise - prevNoise);
                prevNoise = noise;

                var freq = Mathf.Lerp(fullCharged ? 4200f : 3100f, 1350f, t);
                scrapePhase += (2f * Mathf.PI * freq) / SampleRate;
                var metallic = Mathf.Sin(scrapePhase) * Mathf.Exp(-t * 9f) * scrapeGain;
                var slashBody = hpPrev * (fullCharged ? 0.72f : 0.55f);
                data[i] = Mathf.Clamp((metallic + slashBody) * env, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateBambooSliceClip(string name, float duration, int seed)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(seed);

            for (var i = 0; i < count; i++)
            {
                var t = (float)i / count;
                var time = (float)i / SampleRate;
                var env = Mathf.Exp(-time * 28f);
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                var hollow = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(920f, 410f, t) * time) * 0.55f;
                var snap = noise * Mathf.Exp(-time * 55f) * 0.65f;
                data[i] = Mathf.Clamp((hollow + snap) * env * 0.85f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateHitThudClip(string name, float duration, float baseHz, float gain, int seed)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(seed);
            var phase = 0f;

            for (var i = 0; i < count; i++)
            {
                var t = (float)i / count;
                var time = (float)i / SampleRate;
                var env = Mathf.Exp(-time * 18f);
                phase += (2f * Mathf.PI * Mathf.Lerp(baseHz * 1.75f, baseHz * 0.48f, t)) / SampleRate;
                var punch = Mathf.Sin(phase) * 0.82f + Mathf.Sin(phase * 0.5f) * 0.25f;
                var impact = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-time * 48f) * 0.42f;
                data[i] = Mathf.Clamp((punch + impact) * env * gain, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateDeflectClangClip(string name, float duration, int seed)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(seed);
            const float twoPi = 2f * Mathf.PI;

            for (var i = 0; i < count; i++)
            {
                var time = (float)i / SampleRate;
                var attack = Mathf.Clamp01(time / 0.0015f);
                var s1 = Mathf.Sin(twoPi * 2180f * time) * Mathf.Exp(-time * 9f);
                var s2 = Mathf.Sin(twoPi * 3420f * time) * Mathf.Exp(-time * 14f) * 0.55f;
                var s3 = Mathf.Sin(twoPi * 4890f * time) * Mathf.Exp(-time * 22f) * 0.35f;
                var spark = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-time * 65f) * 0.55f;
                data[i] = Mathf.Clamp((s1 + s2 + s3 + spark) * attack * 0.55f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreatePerilousWarningClip(string name, float duration)
        {
            // Deep bronze temple gong inharmonic partials + airy shakuhachi breath overtone.
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(1207);
            var breathLp = 0f;
            const float twoPi = 2f * Mathf.PI;

            for (var i = 0; i < count; i++)
            {
                var time = (float)i / SampleRate;
                var attack = Mathf.Clamp01(time / 0.008f);
                var gongEnv = Mathf.Exp(-time * 4.8f);
                var gong =
                    Mathf.Sin(twoPi * 146f * time) * 0.50f +
                    Mathf.Sin(twoPi * 293f * time) * 0.28f * Mathf.Exp(-time * 3.0f) +
                    Mathf.Sin(twoPi * 415f * time) * 0.22f * Mathf.Exp(-time * 6.5f) +
                    Mathf.Sin(twoPi * 622f * time) * 0.14f * Mathf.Exp(-time * 9.5f);

                var breath = (float)(rng.NextDouble() * 2.0 - 1.0);
                breathLp = Mathf.Lerp(breathLp, breath, 0.16f);
                var shakuEnv = Mathf.Clamp01(time / 0.04f) * Mathf.Exp(-time * 7.0f);
                var shaku = (Mathf.Sin(twoPi * Mathf.Lerp(587f, 554f, time / duration) * time) * 0.18f + breathLp * 0.22f) * shakuEnv;

                data[i] = Mathf.Clamp((gong * gongEnv + shaku) * attack * 0.82f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateTalismanStickClip(string name, float duration, int seed)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(seed);
            var prev = 0f;

            for (var i = 0; i < count; i++)
            {
                var time = (float)i / SampleRate;
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                var slap = (noise - prev) * 0.55f * Mathf.Exp(-time * 62f);
                prev = noise;
                var seal = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(640f, 320f, time / duration) * time) * Mathf.Exp(-time * 24f) * 0.35f;
                data[i] = Mathf.Clamp((slap + seal) * 0.9f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateDetonateClip(string name, float duration, int seed)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(seed);
            var lp = 0f;
            var phase = 0f;

            for (var i = 0; i < count; i++)
            {
                var t = (float)i / count;
                var time = (float)i / SampleRate;
                var env = Mathf.Exp(-time * 7.5f);
                var noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, noise, 0.18f);
                phase += (2f * Mathf.PI * Mathf.Lerp(180f, 48f, t)) / SampleRate;
                var boom = Mathf.Sin(phase) * 0.72f + lp * 0.65f;
                data[i] = Mathf.Clamp(boom * env * 0.85f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateSheathClickClip(string name, float duration)
        {
            var count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            const float twoPi = 2f * Mathf.PI;

            for (var i = 0; i < count; i++)
            {
                var time = (float)i / SampleRate;
                var attack = Mathf.Clamp01(time / 0.001f);
                var clink = Mathf.Sin(twoPi * 2640f * time) * Mathf.Exp(-time * 16f) * 0.55f +
                            Mathf.Sin(twoPi * 5120f * time) * Mathf.Exp(-time * 28f) * 0.45f;
                data[i] = Mathf.Clamp(clink * attack * 0.85f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip BuildClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
