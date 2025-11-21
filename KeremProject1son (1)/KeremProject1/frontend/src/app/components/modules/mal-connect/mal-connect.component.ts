import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MalIntegrationService } from '../../../core/services/api/mal-integration.service';
import { UserService } from '../../../core/services/api/user.service';
import { AuthService } from '../../../core/services/public/auth.service';
import Swal from 'sweetalert2';
import { isResponseSuccessful } from '../../../core/utils/api-response.util';

@Component({
  selector: 'app-mal-connect',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './mal-connect.component.html',
  styleUrl: './mal-connect.component.scss'
})
export class MalConnectComponent implements OnInit {
  isConnected = false;
  malUsername: string = '';
  loading = false;
  showUsernameForm = false;
  usernameInput: string = '';
  connectingViaUsername = false;

  constructor(
    private malIntegrationService: MalIntegrationService,
    private userService: UserService,
    private authService: AuthService,
    private router: Router
  ) {}

  ngOnInit() {
    this.checkConnection();
    // OAuth callback kontrolü
    this.handleOAuthCallback();
  }

  handleOAuthCallback() {
    const urlParams = new URLSearchParams(window.location.search);
    const code = urlParams.get('code');
    const state = urlParams.get('state');
    
    if (code && state) {
      const codeVerifier = localStorage.getItem('mal_code_verifier');
      if (codeVerifier) {
        this.loading = true;
        this.malIntegrationService.handleCallback(code, codeVerifier).subscribe({
          next: (response) => {
            this.loading = false;
            if (isResponseSuccessful(response)) {
              Swal.fire({
                icon: 'success',
                title: 'Başarılı!',
                text: 'MAL hesabınız başarıyla bağlandı!'
              });
              localStorage.removeItem('mal_code_verifier');
              // URL'den query parametrelerini temizle
              window.history.replaceState({}, document.title, window.location.pathname);
              this.checkConnection();
            } else {
              Swal.fire({
                icon: 'error',
                title: 'Hata',
                text: (response as any).errorMessage || 'MAL bağlantısı başarısız oldu'
              });
            }
          },
          error: () => {
            this.loading = false;
            Swal.fire({
              icon: 'error',
              title: 'Hata',
              text: 'MAL bağlantısı sırasında bir hata oluştu'
            });
          }
        });
      }
    }
  }

  checkConnection() {
    this.userService.getMyProfile().subscribe({
      next: (response) => {
        if (isResponseSuccessful(response) && response.response) {
          this.isConnected = !!response.response.malUsername;
          this.malUsername = response.response.malUsername || '';
        }
      }
    });
  }

  connectMAL() {
    this.loading = true;
    this.malIntegrationService.getAuthUrl().subscribe({
      next: (response) => {
        this.loading = false;
        if (isResponseSuccessful(response) && response.response) {
          localStorage.setItem('mal_code_verifier', response.response.codeVerifier);
          
          // Popup window aç - daha büyük boyut
          const width = 800;
          const height = 900;
          const left = (window.screen.width - width) / 2;
          const top = (window.screen.height - height) / 2;
          
          const popup = window.open(
            response.response.authUrl,
            'MAL OAuth',
            `width=${width},height=${height},left=${left},top=${top},resizable=yes,scrollbars=yes`
          );

          if (!popup) {
            Swal.fire({
              icon: 'warning',
              title: 'Popup Engellendi',
              text: 'Lütfen popup engelleyiciyi kapatıp tekrar deneyin.'
            });
            localStorage.removeItem('mal_code_verifier');
            return;
          }

          // Popup'ı izle - message listener ekle
          const messageListener = (event: MessageEvent) => {
            // Güvenlik: sadece aynı origin'den gelen mesajları kabul et
            if (event.origin !== window.location.origin) {
              return;
            }

            if (event.data.type === 'MAL_OAUTH_SUCCESS' && event.data.code) {
              window.removeEventListener('message', messageListener);
              popup.close();
              this.handleOAuthCallbackWithCode(event.data.code, event.data.state);
            } else if (event.data.type === 'MAL_OAUTH_ERROR') {
              window.removeEventListener('message', messageListener);
              popup.close();
              localStorage.removeItem('mal_code_verifier');
              Swal.fire({
                icon: 'error',
                title: 'Hata',
                text: event.data.error || 'MAL bağlantısı başarısız oldu'
              });
            }
          };

          window.addEventListener('message', messageListener);

          // Popup kapandı mı kontrol et
          const checkPopup = setInterval(() => {
            if (popup.closed) {
              clearInterval(checkPopup);
              window.removeEventListener('message', messageListener);
              // Eğer hala code_verifier varsa, kullanıcı popup'ı kapattı
              if (localStorage.getItem('mal_code_verifier')) {
                localStorage.removeItem('mal_code_verifier');
              }
            }
          }, 500);

          // 5 dakika sonra timeout
          setTimeout(() => {
            clearInterval(checkPopup);
            window.removeEventListener('message', messageListener);
            if (popup && !popup.closed) {
              popup.close();
              localStorage.removeItem('mal_code_verifier');
              Swal.fire({
                icon: 'warning',
                title: 'Zaman Aşımı',
                text: 'MAL bağlantısı zaman aşımına uğradı. Lütfen tekrar deneyin.'
              });
            }
          }, 300000);
        }
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  handleOAuthCallbackWithCode(code: string, state: string) {
    const codeVerifier = localStorage.getItem('mal_code_verifier');
    if (!codeVerifier) {
      Swal.fire({
        icon: 'error',
        title: 'Hata',
        text: 'OAuth session bulunamadı. Lütfen tekrar deneyin.'
      });
      return;
    }

    this.loading = true;
    this.malIntegrationService.handleCallback(code, codeVerifier).subscribe({
      next: (response) => {
        this.loading = false;
        if (isResponseSuccessful(response)) {
          Swal.fire({
            icon: 'success',
            title: 'Başarılı!',
            text: 'MAL hesabınız başarıyla bağlandı!'
          });
          localStorage.removeItem('mal_code_verifier');
          this.checkConnection();
        } else {
          Swal.fire({
            icon: 'error',
            title: 'Hata',
            text: (response as any).errorMessage || 'MAL bağlantısı başarısız oldu'
          });
        }
      },
      error: () => {
        this.loading = false;
        localStorage.removeItem('mal_code_verifier');
        Swal.fire({
          icon: 'error',
          title: 'Hata',
          text: 'MAL bağlantısı sırasında bir hata oluştu'
        });
      }
    });
  }

  connectViaUsername() {
    if (!this.usernameInput.trim()) {
      Swal.fire({
        icon: 'error',
        title: 'Hata',
        text: 'Lütfen MAL kullanıcı adınızı girin'
      });
      return;
    }

    this.connectingViaUsername = true;
    
    // Username'i backend'e kaydet
    this.userService.updateProfile({
      malUsername: this.usernameInput.trim()
    }).subscribe({
      next: (response) => {
        this.connectingViaUsername = false;
        if (isResponseSuccessful(response)) {
          Swal.fire({
            icon: 'success',
            title: 'Başarılı!',
            text: 'MAL kullanıcı adınız başarıyla kaydedildi!'
          });
          this.showUsernameForm = false;
          this.usernameInput = '';
          this.checkConnection();
        } else {
          Swal.fire({
            icon: 'error',
            title: 'Hata',
            text: (response as any).errorMessage || 'MAL kullanıcı adı kaydedilemedi'
          });
        }
      },
      error: (error) => {
        this.connectingViaUsername = false;
        console.error('Username kaydetme hatası:', error);
        Swal.fire({
          icon: 'error',
          title: 'Hata',
          text: 'MAL kullanıcı adı kaydedilirken bir hata oluştu'
        });
      }
    });
  }

  disconnectMAL() {
    Swal.fire({
      title: 'Emin misiniz?',
      text: 'MAL bağlantısını kesmek istediğinize emin misiniz?',
      icon: 'warning',
      showCancelButton: true,
      confirmButtonText: 'Evet, Kes',
      cancelButtonText: 'İptal'
    }).then((result) => {
      if (result.isConfirmed) {
        // Backend'de disconnect endpoint'i varsa çağırılabilir
        Swal.fire({
          icon: 'success',
          title: 'Başarılı',
          text: 'MAL bağlantısı kesildi'
        });
        this.isConnected = false;
        this.malUsername = '';
      }
    });
  }
}

