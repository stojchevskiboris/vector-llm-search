import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LoaderComponent } from '../../components/loader/loader.component';
import { ConciergeStatusResponse, SearchResultDto } from '../../models/studio.models';
import { MovieStudioApiService } from '../../services/movie-studio-api.service';

interface ChatTurn {
  role: 'user' | 'assistant';
  text: string;
  modeLabel?: string;
  steeringNotes?: string[];
  groundedFilms?: SearchResultDto[];
}

@Component({
  selector: 'app-concierge-page',
  imports: [CommonModule, FormsModule, LoaderComponent],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">Concierge Chat</h1>
        <p class="page-subtitle">
          {{ status()?.activeProviderDescription || 'Multi-turn movie recommendations with conversational refinement' }}
        </p>
      </div>
      <div class="action-group-inline">
        <button class="btn btn-sm" (click)="resetChat()" [disabled]="turns().length === 0">Reset Conversation</button>
      </div>
    </div>

    <div class="card">
      <div class="chat-messages">
        @if (turns().length === 0 && !sending()) {
          <div class="empty-state">
            <p style="margin: 0 0 0.85rem;">Describe what you feel like watching, then refine in follow-up turns.</p>
            <div class="pill-row" style="justify-content: center;">
              @for (starter of starters; track starter) {
                <button class="pill pill-btn" (click)="sendQuick(starter)">{{ starter }}</button>
              }
            </div>
          </div>
        }

        @for (turn of turns(); track $index) {
          <div class="chat-bubble" [class.user]="turn.role === 'user'" [class.assistant]="turn.role === 'assistant'">
            <div class="section-label" style="margin-bottom: 0.3rem;">
              {{ turn.role === 'user' ? 'You' : ('CineMind · ' + (turn.modeLabel || 'RAG')) }}
            </div>
            <div>{{ turn.text }}</div>

            @if (turn.steeringNotes?.length) {
              <div class="pill-row" style="margin-top: 0.65rem;">
                @for (note of turn.steeringNotes!; track note) {
                  <span class="pill pill-accent">{{ note }}</span>
                }
              </div>
            }

            @if (turn.groundedFilms?.length) {
              <div style="display: grid; grid-template-columns: repeat(auto-fill, minmax(215px, 1fr)); gap: 0.5rem; margin-top: 0.8rem;">
                @for (pick of turn.groundedFilms!; track pick.film.filmId; let idx = $index) {
                  <div
                    style="padding: 0.6rem 0.75rem; cursor: pointer; background: var(--bg-surface); border: 1px solid var(--border); border-radius: var(--radius-sm);"
                    (click)="api.openFilmDetail(pick.film.filmId)">
                    <div style="display: flex; justify-content: space-between; align-items: center; gap: 0.4rem;">
                      <strong style="font-size: 0.84rem;">#{{ idx + 1 }} {{ pick.film.title }}</strong>
                      <span class="pill pill-positive">{{ (pick.finalScore * 100) | number:'1.0-0' }}%</span>
                    </div>
                    <div class="film-meta" style="margin-top: 0.2rem;">
                      {{ pick.film.rating || 'N/A' }} · {{ pick.film.length || 0 }}m · \${{ (pick.film.rentalRate ?? 0) | number:'1.2-2' }}
                    </div>
                  </div>
                }
              </div>
            }
          </div>
        }

        @if (sending()) {
          <div class="chat-bubble assistant">
            <app-loader variant="inline" label="Finding recommendations..." />
          </div>
        }
      </div>

      @if (turns().length > 0) {
        <div class="filter-row" style="margin-bottom: 0.75rem; padding-top: 0.75rem; border-top: 1px solid var(--border);">
          <span class="filter-label">Refine</span>
          <div class="btn-group" role="group" aria-label="Quick conversational refinements">
            @for (ref of refinements; track ref) {
              <button type="button" class="btn btn-sm" (click)="sendQuick(ref)" [disabled]="sending()">{{ ref }}</button>
            }
          </div>
        </div>
      }

      <form (ngSubmit)="send()" style="display: flex; gap: 0.5rem;">
        <input
          class="input"
          style="flex: 1;"
          name="message"
          [ngModel]="draft()"
          (ngModelChange)="draft.set($event)"
          placeholder="Ask for a mood, genre, or refine: 'shorter and more comedy', 'like #2'..."
        />
        <button class="btn btn-primary" type="submit" [disabled]="sending() || !draft().trim()">
          @if (sending()) {
            <app-loader variant="inline" label="Sending" />
          } @else {
            Send
          }
        </button>
      </form>
    </div>
  `
})
export class ConciergePageComponent implements OnInit {
  readonly api = inject(MovieStudioApiService);

  readonly sessionId = `web-${Math.random().toString(36).slice(2, 10)}`;
  readonly status = signal<ConciergeStatusResponse | null>(null);
  readonly turns = signal<ChatTurn[]>([]);
  readonly draft = signal('');
  readonly sending = signal(false);

  readonly starters = [
    'I want a suspenseful sci-fi movie',
    'Spooky haunted ghost movie',
    'Lighthearted romantic comedy under $3',
    'Family friendly adventure under 90 minutes'
  ];

  readonly refinements = ['shorter', 'more comedy', 'less dark', 'under $3', 'like #2'];

  ngOnInit(): void {
    this.api.getConciergeStatus().subscribe({
      next: s => this.status.set(s)
    });
  }

  sendQuick(text: string): void {
    this.draft.set(text);
    this.send();
  }

  send(): void {
    const msg = this.draft().trim();
    if (!msg || this.sending()) return;

    this.turns.update(t => [...t, { role: 'user', text: msg }]);
    this.draft.set('');
    this.sending.set(true);

    this.api.sendConciergeMessage(msg, this.sessionId).subscribe({
      next: res => {
        this.turns.update(t => [
          ...t,
          {
            role: 'assistant',
            text: res.assistantReply,
            modeLabel: res.modeLabel,
            steeringNotes: res.activeSteeringNotes,
            groundedFilms: res.groundedFilms
          }
        ]);
        this.sending.set(false);
      },
      error: () => {
        this.turns.update(t => [
          ...t,
          { role: 'assistant', text: 'Could not reach the concierge endpoint. Please try again.' }
        ]);
        this.sending.set(false);
      }
    });
  }

  resetChat(): void {
    this.api.resetConcierge(this.sessionId).subscribe(() => {
      this.turns.set([]);
      this.api.showToast('Conversation reset');
    });
  }
}
