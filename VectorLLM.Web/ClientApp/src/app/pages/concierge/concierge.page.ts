import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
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
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1 class="page-title">AI Movie Concierge (RAG Chat)</h1>
        <p class="page-subtitle">
          {{ status()?.activeProviderDescription || 'Multi-turn Semantic Kernel RAG & local vector steering' }}
        </p>
      </div>
      <button class="btn btn-sm" (click)="resetChat()">Reset Conversation</button>
    </div>

    <div class="card">
      <div class="chat-messages">
        @if (turns().length === 0) {
          <div class="empty-state">
            <p style="margin-top: 0;">Ask CineMind for movie recommendations, then refine naturally across turns!</p>
            <div class="chip-row" style="justify-content: center;">
              @for (starter of starters; track starter) {
                <button class="chip chip-clickable chip-cyan" (click)="sendQuick(starter)">{{ starter }}</button>
              }
            </div>
          </div>
        }

        @for (turn of turns(); track $index) {
          <div class="chat-bubble" [class.user]="turn.role === 'user'" [class.assistant]="turn.role === 'assistant'">
            <div style="font-size: 0.74rem; color: var(--text-muted); margin-bottom: 0.35rem; font-weight: 600;">
              {{ turn.role === 'user' ? 'You' : ('CineMind · ' + (turn.modeLabel || 'RAG')) }}
            </div>
            <div>{{ turn.text }}</div>

            @if (turn.steeringNotes?.length) {
              <div class="chip-row" style="margin-top: 0.65rem;">
                @for (note of turn.steeringNotes!; track note) {
                  <span class="chip chip-amber">{{ note }}</span>
                }
              </div>
            }

            @if (turn.groundedFilms?.length) {
              <div style="display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 0.55rem; margin-top: 0.85rem;">
                @for (pick of turn.groundedFilms!; track pick.film.filmId; let idx = $index) {
                  <div
                    class="card"
                    style="padding: 0.65rem 0.8rem; cursor: pointer; background: var(--bg-surface);"
                    (click)="api.openFilmDetail(pick.film.filmId)">
                    <div style="display: flex; justify-content: space-between; align-items: center; gap: 0.4rem;">
                      <strong style="font-size: 0.86rem;">#{{ idx + 1 }} {{ pick.film.title }}</strong>
                      <span class="chip chip-emerald">{{ (pick.finalScore * 100) | number:'1.0-0' }}%</span>
                    </div>
                    <div class="film-meta" style="margin-top: 0.25rem;">
                      {{ pick.film.rating || 'N/A' }} · {{ pick.film.length || 0 }}m · \${{ (pick.film.rentalRate ?? 0) | number:'1.2-2' }}
                    </div>
                  </div>
                }
              </div>
            }
          </div>
        }
      </div>

      @if (turns().length > 0) {
        <div class="chip-row" style="margin-bottom: 0.75rem;">
          <span class="film-meta" style="align-self: center;">Quick steer:</span>
          @for (ref of refinements; track ref) {
            <button type="button" class="chip chip-clickable" (click)="sendQuick(ref)">{{ ref }}</button>
          }
        </div>
      }

      <form (ngSubmit)="send()" style="display: flex; gap: 0.6rem;">
        <input
          class="input"
          style="flex: 1;"
          name="message"
          [ngModel]="draft()"
          (ngModelChange)="draft.set($event)"
          placeholder="Ask for a mood, genre, or refine: 'shorter and more comedy', 'like #2'..."
        />
        <button class="btn btn-primary" type="submit" [disabled]="sending() || !draft().trim()">
          {{ sending() ? 'Thinking...' : 'Send' }}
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
          { role: 'assistant', text: 'Sorry, something went wrong reaching the concierge endpoint.' }
        ]);
        this.sending.set(false);
      }
    });
  }

  resetChat(): void {
    this.api.resetConcierge(this.sessionId).subscribe(() => {
      this.turns.set([]);
      this.api.showToast('Conversation memory reset');
    });
  }
}
