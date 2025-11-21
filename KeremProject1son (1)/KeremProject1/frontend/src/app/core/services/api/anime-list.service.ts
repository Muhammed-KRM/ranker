import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { HttpHeaderService } from '../public/http-header.service';
import { BaseResponse } from '../../models/responses/base-response.model';
import {
  CreateListRequest,
  SaveListRequest,
  AddItemRequest,
  AddTierRequest,
  UpdateTierRequest,
  RemoveTierRequest,
  CheckDuplicateRequest,
  BulkAddItemsRequest,
  BulkRemoveItemsRequest
} from '../../models/requests/anime-list-requests.model';
import { AnimeListDto, ListStatisticsDto, CheckDuplicateResponse } from '../../models/responses/anime-list-responses.model';
import { mapListModeToApi } from '../../utils/list-mode.util';

@Injectable({
  providedIn: 'root'
})
export class AnimeListService {
  private basePath: string;

  constructor(
    private httpClient: HttpClient,
    private httpHeaderService: HttpHeaderService
  ) {
    this.basePath = this.httpHeaderService.path;
  }

  createList(request: CreateListRequest): Observable<BaseResponse<{ listId: number }>> {
    const apiRequest = {
      ...request,
      mode: mapListModeToApi(request.mode)
    };

    return this.httpClient.post<BaseResponse<{ listId: number }>>(
      `${this.basePath}/list/create`,
      apiRequest,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  saveList(request: SaveListRequest): Observable<BaseResponse> {
    return this.httpClient.put<BaseResponse>(
      `${this.basePath}/list/save`,
      request,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  getList(listId: number): Observable<BaseResponse<AnimeListDto>> {
    return this.httpClient.get<BaseResponse<AnimeListDto>>(
      `${this.basePath}/list/${listId}`,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  getAllLists(): Observable<BaseResponse<AnimeListDto[]>> {
    return this.httpClient.get<BaseResponse<AnimeListDto[]>>(
      `${this.basePath}/list/all`,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  getUserPublicLists(userId: number): Observable<BaseResponse<{ lists: any[]; userId: number; username: string; totalCount: number }>> {
    // Token opsiyonel - giriş yapmamış kullanıcılar da public listeleri görebilir
    const headers = this.httpHeaderService.getHeaders();
    return this.httpClient.get<BaseResponse<{ lists: any[]; userId: number; username: string; totalCount: number }>>(
      `${this.basePath}/list/user/${userId}`,
      { headers }
    );
  }

  convertToFusion(listId: number): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/convert-to-fusion`,
      { listId },
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  convertToRanked(listId: number): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/convert-to-ranked`,
      { listId },
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  deleteList(listId: number): Observable<BaseResponse> {
    return this.httpClient.delete<BaseResponse>(
      `${this.basePath}/list/${listId}`,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  updateListTitle(listId: number, title: string): Observable<BaseResponse> {
    return this.httpClient.patch<BaseResponse>(
      `${this.basePath}/list/${listId}/title`,
      { listId, title },
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  addItem(request: AddItemRequest): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/item/add`,
      request,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  removeItem(itemId: number): Observable<BaseResponse> {
    return this.httpClient.delete<BaseResponse>(
      `${this.basePath}/list/item/remove`,
      {
        headers: this.httpHeaderService.getHeaders(),
        body: { itemId }
      }
    );
  }

  addTier(request: AddTierRequest): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/tier/add`,
      request,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  updateTier(request: UpdateTierRequest): Observable<BaseResponse> {
    return this.httpClient.put<BaseResponse>(
      `${this.basePath}/list/tier/update`,
      request,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  removeTier(request: RemoveTierRequest): Observable<BaseResponse> {
    return this.httpClient.delete<BaseResponse>(
      `${this.basePath}/list/tier/remove`,
      {
        headers: this.httpHeaderService.getHeaders(),
        body: request
      }
    );
  }

  checkDuplicate(request: CheckDuplicateRequest): Observable<BaseResponse<CheckDuplicateResponse>> {
    return this.httpClient.post<BaseResponse<CheckDuplicateResponse>>(
      `${this.basePath}/list/check-duplicate`,
      request,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  getListStatistics(listId: number): Observable<BaseResponse<ListStatisticsDto>> {
    return this.httpClient.get<BaseResponse<ListStatisticsDto>>(
      `${this.basePath}/list/${listId}/statistics`,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  swapRanks(listId: number, itemId1: number, itemId2: number): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/swap-ranks`,
      { listId, itemId1, itemId2 },
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  resetRanks(tierId: number): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/reset-ranks`,
      { tierId },
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  bulkAddItems(request: BulkAddItemsRequest): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/bulk-add-items`,
      request,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  bulkRemoveItems(request: BulkRemoveItemsRequest): Observable<BaseResponse> {
    return this.httpClient.post<BaseResponse>(
      `${this.basePath}/list/bulk-remove-items`,
      request,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }

  uploadListImage(listId: number, file: File): Observable<BaseResponse<{ imageLink: string; fileName: string }>> {
    const formData = new FormData();
    formData.append('file', file);

    return this.httpClient.post<BaseResponse<{ imageLink: string; fileName: string }>>(
      `${this.basePath}/list/${listId}/upload-image`,
      formData,
      { headers: this.httpHeaderService.getHeaders(false) }
    );
  }
}

