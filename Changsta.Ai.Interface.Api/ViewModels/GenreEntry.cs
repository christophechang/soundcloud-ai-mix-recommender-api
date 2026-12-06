namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class GenreEntry
    {
        public required string Genre { get; init; }

        public required ArtistEntry[] Artists { get; init; }
    }
}
