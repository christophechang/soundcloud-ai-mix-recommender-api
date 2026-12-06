namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class CatalogPage<T>
    {
        public required T[] Items { get; init; }

        public required int Total { get; init; }

        public required int Page { get; init; }

        public required int PageSize { get; init; }

        public required int TotalPages { get; init; }
    }
}
