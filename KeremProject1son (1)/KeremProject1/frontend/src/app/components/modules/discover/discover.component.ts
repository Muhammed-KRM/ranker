import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { ShareService } from '../../../core/services/api/share.service';
import { RecommendationService } from '../../../core/services/api/recommendation.service';
import { PublicListInfo } from '../../../core/models/responses/share-responses.model';
import { isResponseSuccessful } from '../../../core/utils/api-response.util';
import { normalizeListMode } from '../../../core/utils/list-mode.util';

@Component({
  selector: 'app-discover',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule],
  templateUrl: './discover.component.html',
  styleUrl: './discover.component.scss'
})
export class DiscoverComponent implements OnInit {
  private allPublicLists: PublicListInfo[] = [];
  filteredPublicLists: PublicListInfo[] = [];
  trendingLists: any[] = [];
  loading = false;
  page = 1;
  totalPages = 1;
  
  // Filtreler
  selectedMode: string = 'all';
  sortBy: string = 'trending'; // trending, likes, views, date
  searchQuery: string = '';

  constructor(
    private shareService: ShareService,
    private recommendationService: RecommendationService
  ) {}

  ngOnInit() {
    this.loadPublicLists();
    this.loadTrending();
  }

  loadPublicLists() {
    this.loading = true;
    this.shareService.getPublicLists(this.page, 20).subscribe({
      next: (response) => {
        this.loading = false;
        if (isResponseSuccessful(response) && response.response) {
          this.allPublicLists = (response.response.lists ?? []).map((list) => normalizeListMode(list));
          this.totalPages = response.response.totalPages || 1;
          this.applyFilters();
        }
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  loadTrending() {
    this.recommendationService.getTrendingLists(1, 10).subscribe({
      next: (response) => {
        if (isResponseSuccessful(response) && response.response) {
          this.trendingLists = response.response.lists.map((list) =>
            'mode' in list ? normalizeListMode(list as any) : list
          );
        }
      }
    });
  }

  applyFilters() {
    // Filtreleme ve sıralama mantığı
    let filtered = [...this.allPublicLists];
    const selectedMode = this.selectedMode.toLowerCase();

    // Mod filtresi
    if (selectedMode !== 'all') {
      filtered = filtered.filter(list => {
        const mode = (list.mode || '').toLowerCase();
        return mode === selectedMode;
      });
    }

    // Arama filtresi
    if (this.searchQuery.trim()) {
      const query = this.searchQuery.toLowerCase();
      filtered = filtered.filter(list => 
        list.title.toLowerCase().includes(query) ||
        list.authorUsername.toLowerCase().includes(query)
      );
    }

    // Sıralama
    switch (this.sortBy) {
      case 'likes':
        filtered.sort((a, b) => b.likeCount - a.likeCount);
        break;
      case 'views':
        filtered.sort((a, b) => b.viewCount - a.viewCount);
        break;
      case 'date':
        filtered.sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime());
        break;
      default: // trending
        // Zaten trending sıralaması
        break;
    }

    this.filteredPublicLists = filtered;
  }

  onFilterChange() {
    this.applyFilters();
  }

  onSearch() {
    this.applyFilters();
  }

  nextPage() {
    if (this.page < this.totalPages) {
      this.page++;
      this.loadPublicLists();
    }
  }

  prevPage() {
    if (this.page > 1) {
      this.page--;
      this.loadPublicLists();
    }
  }

  getListImageUrl(listImageLink: string | null | undefined): string {
    if (!listImageLink) {
      return 'https://via.placeholder.com/400x200/2a2a2a/808080?text=Görsel+Yok';
    }
    
    // Backend'den gelen imageLink direkt kullanılabilir (upload sonrası dönen)
    if (listImageLink.startsWith('http://') || listImageLink.startsWith('https://')) {
      return listImageLink;
    }
    
    // Dosya adı ise, backend'den tam URL almak için endpoint kullanılabilir
    // Şimdilik placeholder döndürüyoruz
    return 'https://via.placeholder.com/400x200/2a2a2a/808080?text=Görsel+Yükleniyor';
  }

  onImageError(event: Event) {
    const img = event.target as HTMLImageElement;
    if (img) {
      img.src = 'https://via.placeholder.com/400x200/2a2a2a/808080?text=Görsel+Yüklenemedi';
    }
  }
}

