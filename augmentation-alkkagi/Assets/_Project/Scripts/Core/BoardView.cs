namespace Alkkagi.Core
{
    /// <summary>
    /// Online, each screen turns the board so its own seat sits at the bottom. Sides follow StoneLayout:
    /// 0 bottom, 1 left, 2 top, 3 right. Only the view turns; board coordinates never change.
    /// </summary>
    public static class BoardView
    {
        public const int NoViewSeat = -1;

        /// <summary>Board side shown at the bottom of this screen. No single local seat (same device, bot): bottom.</summary>
        public static int ViewSide(int viewSeat, int playerCount) =>
            viewSeat < 0 || viewSeat >= playerCount ? 0 : StoneLayout.SideOf(viewSeat, playerCount);

        /// <summary>Camera roll in degrees (counter-clockwise) that brings that side to the bottom.</summary>
        public static float CameraAngle(int viewSide) => -90f * viewSide;

        /// <summary>Where a seat's row appears on this screen, as a side (0 bottom, 1 left, 2 top, 3 right).</summary>
        public static int ScreenSide(int seat, int viewSeat, int playerCount) =>
            (StoneLayout.SideOf(seat, playerCount) - ViewSide(viewSeat, playerCount) + 4) % 4;
    }
}
