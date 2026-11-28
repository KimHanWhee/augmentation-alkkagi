using UnityEngine;

namespace Alkkagi.Gameplay.Feel
{
    /// <summary>Synthesized stand-in sounds so M1 has audio before real assets exist.</summary>
    public static class PlaceholderAudio
    {
        private const int SampleRate = 44100;
        private const float ClickSeconds = 0.06f;
        private const float ClickToneHz = 1800f;
        private const float ClickDecaySeconds = 0.012f;
        private const float ToneMix = 0.6f;
        private const int NoiseSeed = 1234;

        /// <summary>Short stone-on-stone "tok": a high tone plus noise with a fast exponential decay.</summary>
        public static AudioClip CreateClick()
        {
            int length = Mathf.CeilToInt(SampleRate * ClickSeconds);
            var data = new float[length];
            var random = new System.Random(NoiseSeed);
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float tone = Mathf.Sin(2f * Mathf.PI * ClickToneHz * t);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float envelope = Mathf.Exp(-t / ClickDecaySeconds);
                data[i] = (tone * ToneMix + noise * (1f - ToneMix)) * envelope;
            }

            var clip = AudioClip.Create("PlaceholderClick", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
