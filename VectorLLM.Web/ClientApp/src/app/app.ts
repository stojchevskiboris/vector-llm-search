import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { FilmDetailModalComponent } from './components/film-detail-modal/film-detail-modal.component';
import { MovieStudioApiService } from './services/movie-studio-api.service';

@Component({
  selector: 'app-root',
  imports: [CommonModule, RouterOutlet, RouterLink, RouterLinkActive, FilmDetailModalComponent],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App implements OnInit {
  readonly api = inject(MovieStudioApiService);

  ngOnInit(): void {
    this.api.refreshStatus();
  }
}
