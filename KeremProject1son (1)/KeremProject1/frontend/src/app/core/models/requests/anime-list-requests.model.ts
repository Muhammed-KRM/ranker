import { ListMode } from '../enums/list-mode.enum';

export interface CreateListRequest {
  title: string;
  mode: ListMode;
  tiers?: Array<{
    title: string;
    color: string;
    order: number;
  }>;
}

export interface SaveListRequest {
  listId: number;
  tiers: Array<{
    title: string;
    color: string;
    order: number;
    items: Array<{
      animeMalId: number;
      rankInTier: number;
    }>;
  }>;
}

export interface AddItemRequest {
  listId: number;
  tierId: number;
  animeMalId: number;
  rankInTier?: number;
}

export interface AddTierRequest {
  listId: number;
  title: string;
  color: string;
  order?: number;
}

export interface UpdateTierRequest {
  tierId: number;
  title?: string;
  color?: string;
  order?: number;
}

export interface RemoveTierRequest {
  tierId: number;
  moveItemsToTierId?: number;
}

export interface CheckDuplicateRequest {
  listId: number;
  animeMalId: number;
}

export interface BulkAddItemsRequest {
  listId: number;
  tierId: number;
  animeMalIds: number[];
  skipDuplicates?: boolean;
}

export interface BulkRemoveItemsRequest {
  listId: number;
  itemIds: number[];
}

