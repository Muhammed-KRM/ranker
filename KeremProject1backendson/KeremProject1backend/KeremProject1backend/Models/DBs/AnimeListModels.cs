namespace KeremProject1backend.Models.DBs
{
    public enum ListMode
    {
        Ranked = 0,  // Sadece 1 Tier kullanır (1, 2, 3 sıralama)
        Tiered = 1,  // Birden fazla Tier kullanır (S, A, B, C...)
        Fusion = 2   // TierMaker + Ranked (Tier içinde 1, 2, 3 sıralama)
    }

    public class AnimeList
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public int AppUserId { get; set; }
        public ListMode Mode { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ModTime { get; set; }

        // Paylaşım özellikleri
        public bool IsPublic { get; set; } = false;
        public string? ShareToken { get; set; } // Paylaşım için benzersiz token
        public int ViewCount { get; set; } = 0;
        public int LikeCount { get; set; } = 0;
        public bool IsTemplate { get; set; } = false; // Şablon olarak işaretleme
        public string? ListImageLink { get; set; } // Liste görseli dosya adı

        // Navigation properties
        public AppUser AppUser { get; set; } = null!;
        public ICollection<Tier> Tiers { get; set; } = new List<Tier>();
        public ICollection<ListComment> Comments { get; set; } = new List<ListComment>();
        public ICollection<ListLike> Likes { get; set; } = new List<ListLike>();
    }

    public class Tier
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Color { get; set; } = "#FFFFFF";
        public int Order { get; set; } // Tier'ların sırası (S, A'dan önce)
        public int AnimeListId { get; set; }

        // Navigation properties
        public AnimeList AnimeList { get; set; } = null!;
        public ICollection<RankedItem> Items { get; set; } = new List<RankedItem>();
    }

    public class RankedItem
    {
        public int Id { get; set; }
        public int AnimeMalId { get; set; } // MAL'daki anime ID'si
        public int TierId { get; set; }
        public int RankInTier { get; set; } // Tier içindeki sıra (1, 2, 3...)

        // Navigation properties
        public Tier Tier { get; set; } = null!;
    }

    /// <summary>
    /// Anime bilgilerini cache'lemek için tablo (performans optimizasyonu)
    /// </summary>
    public class AnimeCache
    {
        public int Id { get; set; }
        public int MalId { get; set; } // MAL anime ID (unique index)
        public string Title { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public DateTime LastUpdated { get; set; } // Cache güncellenme zamanı
        public DateTime? ExpiresAt { get; set; } // Cache sona erme zamanı (opsiyonel, 30 gün sonra yeniden çekilebilir)
    }
}
