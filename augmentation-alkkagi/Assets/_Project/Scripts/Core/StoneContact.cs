namespace Alkkagi.Core
{
    /// <summary>Two stones touched during a shot. Reported by the shooter in TURN_COMMIT, in the order they happened.</summary>
    public readonly struct StoneContact
    {
        public int A { get; }
        public int B { get; }

        public StoneContact(int a, int b)
        {
            A = a;
            B = b;
        }

        public bool Involves(int id) => A == id || B == id;

        public int Other(int id) => A == id ? B : A;
    }
}
