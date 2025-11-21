import { Component, OnInit, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ListGeneratorService } from '../../../core/services/api/list-generator.service';
import Swal from 'sweetalert2';
import { isResponseSuccessful } from '../../../core/utils/api-response.util';

@Component({
  selector: 'app-list-generate',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './list-generate.component.html',
  styleUrl: './list-generate.component.scss'
})
export class ListGenerateComponent implements OnInit {
  genres: string[] = [];
  selectedGenre: string = '';
  loading = false;

  constructor(
    private listGeneratorService: ListGeneratorService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit() {
    this.loadGenres();
  }

  loadGenres() {
    this.listGeneratorService.getGenres().subscribe({
      next: (response) => {
        if (isResponseSuccessful(response) && response.response) {
          this.genres = response.response;
          this.cdr.markForCheck();
        }
      }
    });
  }

  generateByScore() {
    this.loading = true;
    this.cdr.markForCheck();
    this.listGeneratorService.generateByScore().subscribe({
      next: (response) => {
        this.loading = false;
        this.cdr.markForCheck();
        if (isResponseSuccessful(response) && response.response) {
          Swal.fire({
            icon: 'success',
            title: 'Başarılı',
            text: 'Liste oluşturuldu!'
          }).then(() => {
            if (response.response) {
              this.router.navigate(['/list/view', response.response.listId]);
            }
          });
        } else {
          // Başarısız response - hata mesajını göster
          const errorMessage = (response as any).errorMessage || 'Liste oluşturulamadı';
          Swal.fire({
            icon: 'error',
            title: 'Hata',
            text: errorMessage
          });
        }
      },
      error: (error) => {
        this.loading = false;
        this.cdr.markForCheck();
        // HTTP error - hata mesajını göster
        const errorMessage = error.error?.errorMessage || error.error?.message || error.message || 'Liste oluşturulurken bir hata oluştu';
        Swal.fire({
          icon: 'error',
          title: 'Hata',
          text: errorMessage
        });
      }
    });
  }

  generateByYear() {
    this.loading = true;
    this.cdr.markForCheck();
    this.listGeneratorService.generateByYear().subscribe({
      next: (response) => {
        this.loading = false;
        this.cdr.markForCheck();
        if (isResponseSuccessful(response) && response.response) {
          Swal.fire({
            icon: 'success',
            title: 'Başarılı',
            text: 'Liste oluşturuldu!'
          }).then(() => {
            if (response.response) {
              this.router.navigate(['/list/view', response.response.listId]);
            }
          });
        } else {
          // Başarısız response - hata mesajını göster
          const errorMessage = (response as any).errorMessage || 'Liste oluşturulamadı';
          Swal.fire({
            icon: 'error',
            title: 'Hata',
            text: errorMessage
          });
        }
      },
      error: (error) => {
        this.loading = false;
        this.cdr.markForCheck();
        // HTTP error - hata mesajını göster
        const errorMessage = error.error?.errorMessage || error.error?.message || error.message || 'Liste oluşturulurken bir hata oluştu';
        Swal.fire({
          icon: 'error',
          title: 'Hata',
          text: errorMessage
        });
      }
    });
  }

  generateByGenre() {
    if (!this.selectedGenre) {
      Swal.fire({
        icon: 'error',
        title: 'Hata',
        text: 'Lütfen bir kategori seçin'
      });
      return;
    }

    this.loading = true;
    this.cdr.markForCheck();
    this.listGeneratorService.generateByGenre({ genreTag: this.selectedGenre }).subscribe({
      next: (response) => {
        this.loading = false;
        this.cdr.markForCheck();
        if (isResponseSuccessful(response) && response.response) {
          Swal.fire({
            icon: 'success',
            title: 'Başarılı',
            text: 'Liste oluşturuldu!'
          }).then(() => {
            if (response.response) {
              this.router.navigate(['/list/view', response.response.listId]);
            }
          });
        } else {
          // Başarısız response - hata mesajını göster
          const errorMessage = (response as any).errorMessage || 'Liste oluşturulamadı';
          Swal.fire({
            icon: 'error',
            title: 'Hata',
            text: errorMessage
          });
        }
      },
      error: (error) => {
        this.loading = false;
        this.cdr.markForCheck();
        // HTTP error - hata mesajını göster
        const errorMessage = error.error?.errorMessage || error.error?.message || error.message || 'Liste oluşturulurken bir hata oluştu';
        Swal.fire({
          icon: 'error',
          title: 'Hata',
          text: errorMessage
        });
      }
    });
  }
}

