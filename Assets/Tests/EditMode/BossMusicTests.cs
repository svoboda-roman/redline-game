using NUnit.Framework;
using UnityEngine;

namespace Redline.Tests
{
    /// <summary>Big Tentacle Bill's fight music: the track ships, and its CC BY 4.0 attribution is in the credits.</summary>
    public class BossMusicTests
    {
        [Test]
        public void BossTrack_IsInResources_AndLongEnoughForTheCatalogLoopEnd()
        {
            var clip = Resources.Load<AudioClip>("Audio/Music/boss_bill");
            Assert.IsNotNull(clip, "Audio/Music/boss_bill");
            Assert.Greater(clip.length, 270.5f, "AudioCatalog loops it before 270.5 s");
        }

        [Test]
        public void Credits_AttributeTheBossTrack_InTheRequiredBlock()
        {
            string md = Resources.Load<TextAsset>("Audio/CREDITS").text.Replace("\r", "");
            int block = md.IndexOf("## Required attribution", System.StringComparison.Ordinal);
            int end = md.IndexOf("Source:", block, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(block, 0);
            string required = md.Substring(block, end - block);
            StringAssert.Contains("\"Final Battle of the Dark Wizards\" Kevin MacLeod (incompetech.com)", required);
        }
    }
}
