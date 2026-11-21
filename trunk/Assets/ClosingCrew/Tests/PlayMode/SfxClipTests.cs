using System;
using NUnit.Framework;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Every sound effect ships as a recorded clip from the Universal Sound FX pack (Resources/Audio/Sfx/&lt;SfxId&gt;),
    /// not the procedural placeholder.
    /// </summary>
    public class SfxClipTests
    {
        [Test]
        public void EverySfxIdHasARecordedClip()
        {
            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
            {
                AudioClip clip = Resources.Load<AudioClip>(Sfx.ResourceFolder + id);
                Assert.IsNotNull(clip, "Missing recorded clip for " + id);
                Assert.Greater(clip.length, 0f, id + " clip is empty");
            }
        }

        [Test]
        public void FemaleCrewScreamOnDeathMaleCrewGroan()
        {
            Assert.AreEqual(SfxId.DeathFemale, Sfx.DeathFor(BodyType.Female));
            Assert.AreEqual(SfxId.Death, Sfx.DeathFor(BodyType.Male));
        }

        [Test]
        public void HitAndSwingHaveSeveralVariants()
        {
            Assert.GreaterOrEqual(Sfx.LoadRecorded(SfxId.Hit).Count, 5, "Hit variants");
            Assert.GreaterOrEqual(Sfx.LoadRecorded(SfxId.Swing).Count, 3, "Swing variants");
            Assert.AreEqual(1, Sfx.LoadRecorded(SfxId.Cash).Count, "single-clip sounds stay single");
        }

        [Test]
        public void GameOverHasItsOwnClip()
        {
            AudioClip gameOver = Resources.Load<AudioClip>(Sfx.ResourceFolder + SfxId.GameOver);
            AudioClip groan = Resources.Load<AudioClip>(Sfx.ResourceFolder + SfxId.Death);
            Assert.IsNotNull(gameOver);
            Assert.AreNotEqual(groan.length, gameOver.length, "YOU LOSE should not reuse the death groan");
        }
    }
}
