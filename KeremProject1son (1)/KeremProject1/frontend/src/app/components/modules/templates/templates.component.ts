import { Component, OnInit } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { SocialService } from '../../../core/services/api/social.service';
import { CopyService } from '../../../core/services/api/copy.service';
import { TemplateDto } from '../../../core/models/responses/social-responses.model';
import Swal from 'sweetalert2';
import { isResponseSuccessful } from '../../../core/utils/api-response.util';

@Component({
  selector: 'app-templates',
  standalone: true,
  imports: [CommonModule, DatePipe],
  templateUrl: './templates.component.html',
  styleUrl: './templates.component.scss'
})
export class TemplatesComponent implements OnInit {
  templates: TemplateDto[] = [];
  loading = false;

  constructor(
    private socialService: SocialService,
    private copyService: CopyService,
    private router: Router
  ) {}

  ngOnInit() {
    this.loadTemplates();
  }

  loadTemplates() {
    this.loading = true;
    this.socialService.getTemplates(1, 50).subscribe({
      next: (response) => {
        this.loading = false;
        if (isResponseSuccessful(response) && response.response) {
          this.templates = response.response;
        }
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  useTemplate(templateId: number) {
    Swal.fire({
      title: 'Yeni Liste Oluştur',
      input: 'text',
      inputLabel: 'Liste Adı',
      inputPlaceholder: 'Örn: En İyi Komedi Animeleri',
      inputAttributes: {
        maxlength: '100'
      },
      showCancelButton: true,
      confirmButtonText: 'Oluştur',
      cancelButtonText: 'İptal',
      inputValidator: (value) => {
        if (!value || value.trim() === '') {
          return 'Liste adı gereklidir!';
        }
        return null;
      }
    }).then((result) => {
      if (result.isConfirmed && result.value) {
        const newTitle = result.value.trim();
        this.createListFromTemplate(templateId, newTitle);
      }
    });
  }

  private createListFromTemplate(templateId: number, newTitle: string) {
    // Template'ten liste oluşturma için önce template'in listId'sini almak gerekebilir
    // Şimdilik templateId'yi kullanarak liste oluşturmayı deniyoruz
    // Eğer template'in bir listId'si varsa, onu kullanabiliriz
    
    // Not: Template'ten liste oluşturma için backend'de özel bir endpoint olabilir
    // Şimdilik templateId'yi sourceListId olarak kullanıyoruz
    this.copyService.copyList(templateId, newTitle).subscribe({
      next: (response) => {
        if (isResponseSuccessful(response) && response.response) {
          const listId = response.response.listId;
          Swal.fire({
            icon: 'success',
            title: 'Başarılı',
            text: 'Liste başarıyla oluşturuldu!',
            timer: 2000,
            showConfirmButton: false
          }).then(() => {
            // Yeni listeye yönlendir
            if (listId) {
              this.router.navigate(['/list/edit', listId]);
            }
          });
        } else {
          Swal.fire({
            icon: 'error',
            title: 'Hata',
            text: (response as any).errorMessage || 'Liste oluşturulurken bir hata oluştu.'
          });
        }
      },
      error: (error) => {
        console.error('Liste oluşturma hatası:', error);
        Swal.fire({
          icon: 'error',
          title: 'Hata',
          text: 'Liste oluşturulurken bir hata oluştu.'
        });
      }
    });
  }
}

