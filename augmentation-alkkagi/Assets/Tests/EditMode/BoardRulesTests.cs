using System;
using System.Numerics;
using Alkkagi.Core;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class BoardRulesTests
    {
        private readonly BoardRules _board = new BoardRules(4f);

        [TestCase(0f, 0f, false)]
        [TestCase(3.99f, -3.99f, false)]
        [TestCase(4f, 0f, false)]
        [TestCase(4.01f, 0f, true)]
        [TestCase(0f, -4.01f, true)]
        [TestCase(-5f, 5f, true)]
        public void IsOut_UsesStoneCenterAgainstEdge(float x, float y, bool expected)
        {
            Assert.AreEqual(expected, _board.IsOut(new Vector2(x, y)));
        }

        [Test]
        public void NonPositiveHalfSize_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardRules(0f));
        }
    }
}
