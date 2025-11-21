namespace KeremProject1backend.Models.Responses
{
    public class AnimeListDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Mode { get; set; } = string.Empty;
        public List<TierDto> Tiers { get; set; } = new List<TierDto>();
    }

    public class TierDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public int Order { get; set; }
        public List<RankedItemDto> Items { get; set; } = new List<RankedItemDto>();
    }

    public class RankedItemDto
    {
        public int Id { get; set; }
        public int AnimeMalId { get; set; }
        public int RankInTier { get; set; }
        public string Title { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
    }

    public class ListStatisticsDto
    {
        public int TotalItems { get; set; }
        public int TotalTiers { get; set; }
        public Dictionary<string, int> ItemsPerTier { get; set; } = new Dictionary<string, int>();
        public int UniqueAnimeCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastModified { get; set; }
    }

    public class DuplicateCheckDto
    {
        public bool IsDuplicate { get; set; }
        public int? ExistingItemId { get; set; }
        public int? ExistingTierId { get; set; }
        public string? ExistingTierTitle { get; set; }
    }
}
