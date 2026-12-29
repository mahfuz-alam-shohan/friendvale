namespace Friendvale.Online
{
    /// <summary>
    /// The one place for the address of the online server. Empty: playing together isn't open, the game sends nothing, and the
    /// Join and Friends screens say so. With an address, for example "wss://play.example.com", both screens work.
    /// Only the start of the address: the game adds /v1/new and /v1/world/CODE itself. A live server needs Mahfuz's yes.
    /// </summary>
    public static class ServerAddress
    {
        public const string Players = "";
    }
}
