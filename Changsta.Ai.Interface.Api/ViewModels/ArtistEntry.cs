namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class ArtistEntry
    {
        public required string Name { get; init; }

        public required string[] Tracks { get; init; }
    }
}
