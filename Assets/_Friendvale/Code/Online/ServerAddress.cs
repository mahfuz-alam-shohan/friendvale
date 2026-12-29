namespace Friendvale.Online
{
    /// <summary>
    /// The one place for the address of the online server. Empty: playing together isn't open, the game sends nothing, and the
    /// Join and Friends screens say so. With an address both screens work. This one is the test server, live since Dec 29, 2026.
    /// Only the start of the address: the game adds /v1/new and /v1/world/CODE itself. A live server needs Mahfuz's yes.
    /// </summary>
    public static class ServerAddress
    {
        public const string Players = "wss://friendvale-server.mahfuz-alam-shohan.workers.dev";
    }
}
