namespace Friendvale.World
{
    /// <summary>
    /// The one number a world grows from. The server makes it when the world is made and it never changes.
    /// It uses all 64 bits, so send it as text: JavaScript numbers can't hold it exactly.
    /// </summary>
    public readonly struct WorldSeed
    {
        public readonly ulong Value;

        public WorldSeed(ulong value)
        {
            Value = value;
        }
    }
}
