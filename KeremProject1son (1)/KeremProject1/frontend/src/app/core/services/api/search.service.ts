import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { HttpHeaderService } from '../public/http-header.service';
import { BaseResponse } from '../../models/responses/base-response.model';
import { SearchAnimeRequest } from '../../models/requests/search-requests.model';
import { SearchAnimeResponse } from '../../models/responses/search-responses.model';

@Injectable({
  providedIn: 'root'
})
export class SearchService {
  private basePath: string;

  constructor(
    private httpClient: HttpClient,
    private httpHeaderService: HttpHeaderService
  ) {
    this.basePath = this.httpHeaderService.path;
  }

  searchAnime(request: SearchAnimeRequest): Observable<BaseResponse<SearchAnimeResponse>> {
    // Backend'in beklediği formatta payload oluştur
    const payload: any = {
      query: request.query || '',
      genre: request.genre || '',
      year: request.year || null,
      minScore: request.minScore || null,
      maxScore: request.maxScore || null,
      page: request.page || 1,
      limit: request.limit || 25
    };

    // Doğrudan payload gönder, buildRequestPayload kullanma
    return this.httpClient.post<BaseResponse<SearchAnimeResponse>>(
      `${this.basePath}/search/anime`,
      payload,
      { headers: this.httpHeaderService.getHeaders() }
    );
  }
}

