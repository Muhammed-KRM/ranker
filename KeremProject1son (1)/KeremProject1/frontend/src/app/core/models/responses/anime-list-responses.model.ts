import { AnimeList } from '../entities/anime-list.model';

export interface AnimeListDto extends AnimeList {}

export interface ListStatisticsDto {
  totalItems: number;
  totalTiers: number;
  uniqueAnimeCount: number;
  createdAt: string;
  lastModified: string;
  itemsPerTier: { [tierTitle: string]: number };
}

export interface CheckDuplicateResponse {
  isDuplicate: boolean;
  existingItemId?: number;
  existingTierId?: number;
  existingTierTitle?: string;
}

