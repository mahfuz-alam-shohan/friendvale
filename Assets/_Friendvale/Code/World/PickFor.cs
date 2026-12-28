namespace Friendvale.World
{
    /// <summary>
    /// What a random pick is for. Each use has its own number, so picks for different things never affect
    /// each other. Add new ones at the end with the next number, and never renumber or reuse one:
    /// that would change every world.
    /// </summary>
    public enum PickFor
    {
        Weather = 1,
    }
}
