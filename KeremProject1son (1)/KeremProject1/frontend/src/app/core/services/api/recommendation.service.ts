import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { HttpHeaderService } from '../public/http-header.service';
import { BaseResponse } from '../../models/responses/base-response.model';
import { RecommendationDto, TrendingListsResponse } from '../../models/responses/recommendation-responses.model';

@Injectable({
  providedIn: 'root'
})
export class RecommendationService {
  private basePath: string;

  constructor(
    private httpClient: HttpClient,
    private httpHeaderService: HttpHeaderService
  ) {
    this.basePath = this.httpHeaderService.path;
  }

  getRecommendations(limit?: number): Observable<BaseResponse<RecommendationDto[]>> {
    let params = new HttpParams();
    if (limit) params = params.set('limit', limit.toString());

    return this.httpClient.get<BaseResponse<RecommendationDto[]>>(
      `${this.basePath}/recommendation/anime`,
      { params, headers: this.httpHeaderService.getHeaders() }
    );
  }

  getTrendingLists(page?: number, limit?: number): Observable<BaseResponse<TrendingListsResponse>> {
    let params = new HttpParams();
    if (page) params = params.set('page', page.toString());
    if (limit) params = params.set('limit', limit.toString());

    return this.httpClient.get<BaseResponse<TrendingListsResponse>>(
      `${this.basePath}/recommendation/trending`,
      { params }
    );
  }
}

