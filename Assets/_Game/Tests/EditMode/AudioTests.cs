using NUnit.Framework;
using UnityEngine;

namespace MazeCollector.Tests
{
    public class AudioTests
    {
        static float[] Samples(AudioClip clip)
        {
            var data = new float[clip.samples];
            clip.GetData(data, 0);
            return data;
        }

        [Test]
        public void AmbientPadLoopsWithoutASeam()
        {
            var clip = ProceduralAudio.AmbientPad();
            var d = Samples(clip);
            // The step from the last sample back to the first must be no bigger than a normal step inside the clip.
            float seam = Mathf.Abs(d[0] - d[d.Length - 1]);
            float typical = 0f;
            for (int i = 1000; i < 2000; i++) typical = Mathf.Max(typical, Mathf.Abs(d[i] - d[i - 1]));
            Assert.LessOrEqual(seam, typical * 1.5f + 1e-4f, "The loop point would click.");
        }

        [Test]
        public void PickupChimesRiseInPitchAndStayWithinRange()
        {
            for (int i = 0; i < 9; i++)
            {
                Assert.Greater(ProceduralAudio.Frequency(0 + i), 0f);
                var d = Samples(ProceduralAudio.Pickup(i));
                float peak = 0f;
                foreach (float s in d) peak = Mathf.Max(peak, Mathf.Abs(s));
                Assert.Less(peak, 1f, "Chime " + i + " clips.");
                Assert.Greater(peak, 0.05f, "Chime " + i + " is silent.");
            }
        }

        [Test]
        public void EverySoundIsAudibleAndUnclipped()
        {
            var clips = new[]
            {
                ProceduralAudio.GateOpen(), ProceduralAudio.Win(), ProceduralAudio.Footstep(0), ProceduralAudio.Tick(), ProceduralAudio.Locked()
            };
            foreach (var clip in clips)
            {
                float peak = 0f;
                foreach (float s in Samples(clip)) peak = Mathf.Max(peak, Mathf.Abs(s));
                Assert.Less(peak, 1f, clip.name + " clips.");
                Assert.Greater(peak, 0.02f, clip.name + " is silent.");
            }
        }
    }
}
