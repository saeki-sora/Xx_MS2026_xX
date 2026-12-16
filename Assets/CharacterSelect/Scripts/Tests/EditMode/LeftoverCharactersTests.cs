using System;
using MS2026.CharacterSelect;
using NUnit.Framework;

namespace MS2026.CharacterSelect.Tests.EditMode
{
    public sealed class LeftoverCharactersTests
    {
        // 席 s とキャラ c の「遠さ」: 同じ番号なら 0（席の色＝キャラの色のつもり）、違えば 1。
        private static readonly Func<int, int, float> SameIndexIsClosest = (seat, character) => seat == character ? 0f : 1f;

        [Test]
        public void Fill_LeavesChosenSeatsAsTheyAre()
        {
            var filled = LeftoverCharacters.Fill(new[] { 2, 0, 3, 1 }, 4, SameIndexIsClosest);
            CollectionAssert.AreEqual(new[] { 2, 0, 3, 1 }, filled);
        }

        [Test]
        public void Fill_GivesEmptySeatsCharactersNobodyChose()
        {
            // 1人だけ（P1 がキャラ 1 を選んだ）。残りの3席には、0・2・3 が1回ずつ。
            var filled = LeftoverCharacters.Fill(new[] { 1, -1, -1, -1 }, 4, SameIndexIsClosest);
            Assert.AreEqual(1, filled[0]);
            CollectionAssert.AreEquivalent(new[] { 1, 0, 2, 3 }, filled);
        }

        [Test]
        public void Fill_PrefersTheCharacterClosestToTheSeat()
        {
            // P1 がキャラ 1 を選んだ。P3 には同じ番号のキャラ 2、P4 にはキャラ 3。P2 は自分の番号のキャラ 1 が取られているので残りの 0。
            var filled = LeftoverCharacters.Fill(new[] { 1, -1, -1, -1 }, 4, SameIndexIsClosest);
            CollectionAssert.AreEqual(new[] { 1, 0, 2, 3 }, filled);
        }

        [Test]
        public void Fill_ReusesCharactersWhenThereAreNotEnough()
        {
            // キャラが2人しかいない。空いた席にも必ず誰かが入る（同じキャラが2回出てもよい）。
            var filled = LeftoverCharacters.Fill(new[] { 0, -1, -1, -1 }, 2, SameIndexIsClosest);
            foreach (var character in filled)
            {
                Assert.That(character, Is.InRange(0, 1));
            }

            Assert.AreEqual(1, filled[1], "残っているキャラが先");
        }

        [Test]
        public void Fill_WithNoCharactersLeavesSeatsEmpty()
        {
            var filled = LeftoverCharacters.Fill(new[] { -1, -1 }, 0, SameIndexIsClosest);
            CollectionAssert.AreEqual(new[] { -1, -1 }, filled);
        }

        [Test]
        public void Fill_DoesNotChangeTheGivenArray()
        {
            var chosen = new[] { -1, 3, -1, -1 };
            LeftoverCharacters.Fill(chosen, 4, SameIndexIsClosest);
            CollectionAssert.AreEqual(new[] { -1, 3, -1, -1 }, chosen);
        }
    }
}
