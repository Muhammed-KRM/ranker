import { ListMode } from '../enums/list-mode.enum';
import { Tier } from './tier.model';

export interface AnimeList {
  id: number;
  title: string;
  mode: ListMode;
  userId: number;
  createdAt: string;
  modTime: string;
  tiers: Tier[];
  tierCount?: number;
  itemCount?: number;
  listImageLink?: string | null; // Liste görseli linki
}

