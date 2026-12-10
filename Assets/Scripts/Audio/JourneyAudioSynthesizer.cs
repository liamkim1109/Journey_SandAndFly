using UnityEngine;

namespace JourneyReverse
{
    /// <summary>
    /// 외부 오디오 에셋 없이도 저니 특유의 따뜻한 5음계 공명 사운드를 런타임에서 합성·캐싱합니다.
    /// 울음소리 파동(차징 강도별), 천 활성화, 문양 수집, 다리/문 개방 효과음을 제공합니다.
    /// </summary>
    public static class JourneyAudioSynthesizer
    {
        private const int SampleRate = 44100;

        private static AudioClip _chirpSoftClip;
        private static AudioClip _chirpMidClip;
        private static AudioClip _chirpStrongClip;
        private static AudioClip _clothAwakenClip;
        private static AudioClip _glyphCollectClip;
        private static AudioClip _gateOpenClip;

        public static AudioClip GetChirpClip(float power)
        {
            if (power < 0.45f)
            {
                if (_chirpSoftClip == null)
                {
                    _chirpSoftClip = CreateHarmonicClip("Chirp_Soft", 0.42f, new[] { 587.33f, 880.00f }, 0.015f);
                }

                return _chirpSoftClip;
            }

            if (power < 0.8f)
            {
                if (_chirpMidClip == null)
                {
                    _chirpMidClip = CreateHarmonicClip("Chirp_Mid", 0.65f, new[] { 440.00f, 587.33f, 880.00f }, 0.02f);
                }

                return _chirpMidClip;
            }

            if (_chirpStrongClip == null)
            {
                _chirpStrongClip = CreateHarmonicClip("Chirp_Strong", 0.95f, new[] { 293.66f, 440.00f, 587.33f, 739.99f }, 0.03f);
            }

            return _chirpStrongClip;
        }

        public static AudioClip GetClothAwakenClip()
        {
            if (_clothAwakenClip == null)
            {
                _clothAwakenClip = CreateArpeggioClip("Cloth_Awaken", 0.85f, new[] { 587.33f, 739.99f, 880.00f }, 0.08f);
            }

            return _clothAwakenClip;
        }

        public static AudioClip GetGlyphCollectClip()
        {
            if (_glyphCollectClip == null)
            {
                _glyphCollectClip = CreateArpeggioClip("Glyph_Collect", 1.25f, new[] { 587.33f, 739.99f, 880.00f, 1174.66f }, 0.095f);
            }

            return _glyphCollectClip;
        }

        public static AudioClip GetGateOpenClip()
        {
            if (_gateOpenClip == null)
            {
                _gateOpenClip = CreateHarmonicClip("Gate_Open", 1.8f, new[] { 146.83f, 220.00f, 293.66f, 440.00f, 587.33f }, 0.14f);
            }

            return _gateOpenClip;
        }

        private static AudioClip CreateHarmonicClip(string clipName, float duration, float[] frequencies, float attackSeconds)
        {
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float normalized = t / duration;

                float attack = attackSeconds > 0f ? Mathf.Clamp01(t / attackSeconds) : 1f;
                float decay = Mathf.Exp(-3.4f * normalized);
                float envelope = attack * decay;

                float sum = 0f;
                for (int f = 0; f < frequencies.Length; f++)
                {
                    float freq = frequencies[f];
                    float vibrato = 1f + 0.003f * Mathf.Sin(2f * Mathf.PI * 5.2f * t);
                    float phase = 2f * Mathf.PI * freq * vibrato * t;
                    float weight = 1f / (f + 1f);
                    // 기본 사인파 + 부드러운 2차 배음으로 플루트/하프 느낌 구현
                    sum += (Mathf.Sin(phase) * 0.78f + Mathf.Sin(phase * 2f) * 0.22f) * weight;
                }

                data[i] = Mathf.Clamp(sum * envelope * 0.42f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateArpeggioClip(string clipName, float duration, float[] notes, float noteSpacing)
        {
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float sum = 0f;

                for (int n = 0; n < notes.Length; n++)
                {
                    float localT = t - n * noteSpacing;
                    if (localT < 0f)
                    {
                        continue;
                    }

                    float env = Mathf.Clamp01(localT / 0.015f) * Mathf.Exp(-4.5f * localT);
                    float phase = 2f * Mathf.PI * notes[n] * localT;
                    sum += (Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f) * env;
                }

                data[i] = Mathf.Clamp(sum * 0.35f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
