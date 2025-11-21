using KeremProject1backend.Models.DBs;
using System.ComponentModel.DataAnnotations;

namespace KeremProject1backend.Models.Requests
{
    public class CreateListRequest
    {
        [Required]
        [StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public ListMode Mode { get; set; }

        // Kullanıcı tier'ları belirleyebilir (opsiyonel - verilmezse varsayılan değerler kullanılır)
        public List<TierCreateDto>? Tiers { get; set; }
    }

    public class TierCreateDto
    {
        [Required]
        [StringLength(50)]
        public string Title { get; set; } = string.Empty;

        public string Color { get; set; } = "#FFFFFF";

        [Required]
        public int Order { get; set; }
    }

    public class SaveListRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        public List<TierSaveDto> Tiers { get; set; } = new List<TierSaveDto>();
    }

    public class TierSaveDto
    {
        [Required]
        public string Title { get; set; } = string.Empty;

        public string Color { get; set; } = "#FFFFFF";

        [Required]
        public int Order { get; set; }

        public List<ItemSaveDto> Items { get; set; } = new List<ItemSaveDto>();
    }

    public class ItemSaveDto
    {
        [Required]
        public int AnimeMalId { get; set; }

        [Required]
        public int RankInTier { get; set; }
    }

    public class ConvertToFusionRequest
    {
        [Required]
        public int ListId { get; set; }
    }

    public class ConvertToRankedRequest
    {
        [Required]
        public int ListId { get; set; }
    }

    public class UpdateListTitleRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        [StringLength(100)]
        public string Title { get; set; } = string.Empty;
    }

    // Yeni eklenen request'ler
    public class AddItemRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        public int TierId { get; set; }

        [Required]
        public int AnimeMalId { get; set; }

        public int? RankInTier { get; set; } // null ise sona ekle
    }

    public class RemoveItemRequest
    {
        [Required]
        public int ItemId { get; set; }
    }

    public class AddTierRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        [StringLength(50)]
        public string Title { get; set; } = string.Empty;

        public string Color { get; set; } = "#FFFFFF";

        public int? Order { get; set; } // null ise sona ekle
    }

    public class UpdateTierRequest
    {
        [Required]
        public int TierId { get; set; }

        [StringLength(50)]
        public string? Title { get; set; }

        public string? Color { get; set; }

        public int? Order { get; set; }
    }

    public class RemoveTierRequest
    {
        [Required]
        public int TierId { get; set; }

        public int? MoveItemsToTierId { get; set; } // Item'ları başka tier'a taşı (null ise sil)
    }

    public class CheckDuplicateRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        public int AnimeMalId { get; set; }
    }

    public class SwapRanksRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        public int ItemId1 { get; set; }

        [Required]
        public int ItemId2 { get; set; }
    }

    public class ResetRanksRequest
    {
        [Required]
        public int TierId { get; set; }
    }

    public class BulkAddItemsRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        public int TierId { get; set; }

        [Required]
        public List<int> AnimeMalIds { get; set; } = new List<int>();

        public bool SkipDuplicates { get; set; } = true;
    }

    public class BulkRemoveItemsRequest
    {
        [Required]
        public int ListId { get; set; }

        [Required]
        public List<int> ItemIds { get; set; } = new List<int>();
    }
}
