import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SearchService } from '../../../core/services/api/search.service';
import { ListGeneratorService } from '../../../core/services/api/list-generator.service';
import { SearchAnimeRequest } from '../../../core/models/requests/search-requests.model';
import { AnimeSearchResult } from '../../../core/models/responses/search-responses.model';
import { isResponseSuccessful } from '../../../core/utils/api-response.util';

@Component({
  selector: 'app-search',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './search.component.html',
  styleUrl: './search.component.scss'
})
export class SearchComponent {
  query: string = '';
  genre: string = '';
  year: number | null = null;
  minScore: number | null = null;
  maxScore: number | null = null;
  results: AnimeSearchResult[] = [];
  genres: string[] = [];
  loading = false;
  page = 1;
  totalPages = 1;

  constructor(
    private searchService: SearchService,
    private listGeneratorService: ListGeneratorService
  ) {
    this.loadGenres();
  }

  loadGenres() {
    this.listGeneratorService.getGenres().subscribe({
      next: (response) => {
        if (isResponseSuccessful(response) && response.response) {
          this.genres = response.response;
        }
      }
    });
  }

  search() {
    this.loading = true;
    const request: SearchAnimeRequest = {
      query: this.query || undefined,
      genre: this.genre || undefined,
      year: this.year || undefined,
      minScore: this.minScore || undefined,
      maxScore: this.maxScore || undefined,
      page: this.page,
      limit: 25
    };

    this.searchService.searchAnime(request).subscribe({
      next: (response) => {
        this.loading = false;
        console.log('Arama yanıtı:', response);
        
        if (isResponseSuccessful(response) && response.response) {
          this.results = response.response.results || [];
          const totalResults = response.response.totalResults || response.response.totalCount || 0;
          this.totalPages = Math.ceil(totalResults / 25);
          console.log('Sonuç sayısı:', this.results.length, 'Toplam:', totalResults);
        } else {
          this.results = [];
          this.totalPages = 1;
          console.error('Arama başarısız:', response);
        }
      },
      error: (error) => {
        this.loading = false;
        console.error('Arama hatası:', error);
        this.results = [];
        this.totalPages = 1;
      }
    });
  }
}

