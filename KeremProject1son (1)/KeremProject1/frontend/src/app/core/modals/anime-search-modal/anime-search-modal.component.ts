import { Component, Input, Output, EventEmitter, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SearchService } from '../../services/api/search.service';
import { AnimeListService } from '../../services/api/anime-list.service';
import { AnimeSearchResult } from '../../models/responses/search-responses.model';
import Swal from 'sweetalert2';
import { isResponseSuccessful } from '../../utils/api-response.util';

// Toast notification için basit bir fonksiyon
function showToast(message: string, type: 'success' | 'error' = 'success') {
  const toast = document.createElement('div');
  toast.className = `toast-notification toast-${type}`;
  toast.textContent = message;
  toast.style.cssText = `
    position: fixed;
    top: 20px;
    right: 20px;
    background: ${type === 'success' ? '#22c55e' : '#ef4444'};
    color: white;
    padding: 12px 24px;
    border-radius: 8px;
    box-shadow: 0 4px 12px rgba(0,0,0,0.3);
    z-index: 10000;
    animation: slideInRight 0.3s ease-out;
    font-weight: 500;
  `;
  document.body.appendChild(toast);
  
  setTimeout(() => {
    toast.style.animation = 'slideOutRight 0.3s ease-out';
    setTimeout(() => toast.remove(), 300);
  }, 2000);
}

// CSS animasyonları için style tag ekle
if (!document.getElementById('toast-styles')) {
  const style = document.createElement('style');
  style.id = 'toast-styles';
  style.textContent = `
    @keyframes slideInRight {
      from {
        transform: translateX(100%);
        opacity: 0;
      }
      to {
        transform: translateX(0);
        opacity: 1;
      }
    }
    @keyframes slideOutRight {
      from {
        transform: translateX(0);
        opacity: 1;
      }
      to {
        transform: translateX(100%);
        opacity: 0;
      }
    }
  `;
  document.head.appendChild(style);
}

@Component({
  selector: 'app-anime-search-modal',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './anime-search-modal.component.html',
  styleUrl: './anime-search-modal.component.scss'
})
export class AnimeSearchModalComponent {
  @Input() listId!: number;
  @Input() tierId!: number;
  @Input() currentTierItems: any[] = []; // Tier'daki mevcut item'lar
  @Output() onClose = new EventEmitter<void>();
  @Output() onItemAdded = new EventEmitter<any>(); // Eklenen item bilgisini emit et

  searchQuery: string = '';
  results: AnimeSearchResult[] = [];
  loading = false;
  showModal = true;

  constructor(
    private searchService: SearchService,
    private animeListService: AnimeListService,
    private cdr: ChangeDetectorRef
  ) {}

  search() {
    if (!this.searchQuery.trim()) return;

    this.loading = true;
    this.cdr.markForCheck();
    this.searchService.searchAnime({
      query: this.searchQuery,
      limit: 20
    }).subscribe({
      next: (response) => {
        this.loading = false;
        console.log('Arama yanıtı:', response);
        
        if (isResponseSuccessful(response) && response.response) {
          this.results = response.response.results || [];
          console.log('Sonuç sayısı:', this.results.length);
        } else {
          this.results = [];
          console.error('Arama başarısız:', response);
        }
        this.cdr.markForCheck();
      },
      error: (error) => {
        this.loading = false;
        console.error('Arama hatası:', error);
        this.results = [];
        this.cdr.markForCheck();
      }
    });
  }

  checkAndAdd(anime: AnimeSearchResult) {
    // Duplicate kontrolü
    this.animeListService.checkDuplicate({
      listId: this.listId,
      animeMalId: anime.malId
    }).subscribe({
      next: (response) => {
        if (isResponseSuccessful(response) && response.response) {
          if (response.response.isDuplicate) {
            showToast(`Bu anime zaten "${response.response.existingTierTitle}" tier'ında mevcut!`, 'error');
            this.cdr.markForCheck();
          } else {
            this.addItem(anime);
          }
        } else {
          this.cdr.markForCheck();
        }
      },
      error: () => {
        this.cdr.markForCheck();
      }
    });
  }

  addItem(anime: AnimeSearchResult) {
    // Tier'daki mevcut item'ların en yüksek rank'ını bul
    let nextRank = 1;
    if (this.currentTierItems && this.currentTierItems.length > 0) {
      const maxRank = Math.max(...this.currentTierItems.map((item: any) => item.rankInTier || 0));
      nextRank = maxRank + 1;
    }

    this.animeListService.addItem({
      listId: this.listId,
      tierId: this.tierId,
      animeMalId: anime.malId,
      rankInTier: nextRank
    }).subscribe({
      next: (response) => {
        if (isResponseSuccessful(response)) {
          // Response'dan eklenen item bilgisini al - imageUrl'i garanti et
          const responseData = (response as any).response || {};
          const addedItem = {
            id: responseData.id || responseData.itemId || Date.now(),
            animeMalId: anime.malId,
            title: anime.title,
            imageUrl: anime.imageUrl || responseData.imageUrl || '',
            rankInTier: nextRank,
            ...responseData
          };
          
          // Item bilgisini emit et (sayfa yenilemeden eklemek için)
          this.onItemAdded.emit(addedItem);
          this.cdr.markForCheck();
          this.close();
        } else {
          showToast((response as any).errorMessage || 'Anime eklenirken bir hata oluştu.', 'error');
          this.cdr.markForCheck();
        }
      },
      error: (error) => {
        showToast(error.error?.errorMessage || 'Anime eklenirken bir hata oluştu.', 'error');
        this.cdr.markForCheck();
      }
    });
  }

  close() {
    this.showModal = false;
    this.onClose.emit();
  }
}

