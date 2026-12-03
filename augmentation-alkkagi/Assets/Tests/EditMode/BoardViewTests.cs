using Alkkagi.Core;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class BoardViewTests
    {
        [Test]
        public void NoSingleLocalSeat_KeepsTheBoardUpright()
        {
            Assert.AreEqual(0, BoardView.ViewSide(BoardView.NoViewSeat, 2));
            Assert.AreEqual(0f, BoardView.CameraAngle(BoardView.ViewSide(BoardView.NoViewSeat, 4)));
        }

        [Test]
        public void TwoPlayers_TopSeatSeesTheBoardUpsideDown()
        {
            Assert.AreEqual(2, BoardView.ViewSide(1, 2));
            Assert.AreEqual(-180f, BoardView.CameraAngle(2));
            Assert.AreEqual(0, BoardView.ScreenSide(1, 1, 2), "own row at the bottom");
            Assert.AreEqual(2, BoardView.ScreenSide(0, 1, 2), "opponent at the top");
        }

        [Test]
        public void ThreePlayers_LeftSeatTurnsQuarterAndSeesTheOthersAroundIt()
        {
            // Seats: 0 bottom, 1 left, 2 right.
            Assert.AreEqual(1, BoardView.ViewSide(1, 3));
            Assert.AreEqual(0, BoardView.ScreenSide(1, 1, 3));
            Assert.AreEqual(3, BoardView.ScreenSide(0, 1, 3), "bottom seat appears on the right");
            Assert.AreEqual(2, BoardView.ScreenSide(2, 1, 3), "right seat appears on top");
        }

        [Test]
        public void FourPlayers_EverySeatSeesItselfAtTheBottomAndTheRestClockwise()
        {
            for (int view = 0; view < 4; view++)
            for (int seat = 0; seat < 4; seat++)
                Assert.AreEqual((seat - view + 4) % 4, BoardView.ScreenSide(seat, view, 4), $"view {view}, seat {seat}");
        }

        [Test]
        public void CameraAngle_TurnsTheViewSideDown()
        {
            // Rolling the camera by the angle rotates the world by its negative: that side's direction must land on -y.
            for (int side = 0; side < 4; side++)
            {
                double world = -BoardView.CameraAngle(side) * System.Math.PI / 180.0;
                double[] dir = { side == 3 ? 1 : side == 1 ? -1 : 0, side == 2 ? 1 : side == 0 ? -1 : 0 };
                double x = dir[0] * System.Math.Cos(world) - dir[1] * System.Math.Sin(world);
                double y = dir[0] * System.Math.Sin(world) + dir[1] * System.Math.Cos(world);
                Assert.AreEqual(0.0, x, 1e-6, $"side {side}");
                Assert.AreEqual(-1.0, y, 1e-6, $"side {side}");
            }
        }
    }
}
