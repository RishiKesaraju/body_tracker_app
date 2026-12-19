import { Component, OnInit, computed, output, signal } from '@angular/core';
import { api } from './insights';

@Component({
  selector: 'app-calendar',
  template: `
  <section class="card">
    <div class="cal-head"><button (click)="move(-1)" aria-label="Previous month">‹</button><h2>{{ title() }}</h2><button (click)="move(1)" aria-label="Next month">›</button></div>
    <p class="muted"><b>{{ monthCount() }}</b> workouts this month · <b>{{ yearCount() }}</b> in {{ cursor().getFullYear() }}</p>
    <div class="cal">
      @for (w of weekdays; track $index) { <span class="dow">{{ w }}</span> }
      @for (c of cells(); track $index) {
        @if (c) { <button class="day" [class.gym]="c.gym" [class.today]="c.date === today" (click)="pick.emit(c.date)">{{ c.n }}<i>{{ c.gym ? '✓' : '' }}</i></button> } @else { <span></span> }
      }
    </div>
    @if (failed()) { <p role="alert">Couldn't load your workouts.</p> }
  </section>`
})
export class Calendar implements OnInit {
  pick = output<string>();
  weekdays = ['S', 'M', 'T', 'W', 'T', 'F', 'S'];
  today = new Date().toLocaleDateString('en-CA');
  cursor = signal(new Date(new Date().getFullYear(), new Date().getMonth(), 1));
  days = signal(new Set<string>());
  failed = signal(false);

  title = computed(() => this.cursor().toLocaleDateString('en', { month: 'long', year: 'numeric' }));
  cells = computed(() => {
    const c = this.cursor(), y = c.getFullYear(), m = c.getMonth();
    const out: ({ n: number; date: string; gym: boolean } | null)[] = Array(c.getDay()).fill(null);
    for (let n = 1; n <= new Date(y, m + 1, 0).getDate(); n++) {
      const date = `${y}-${String(m + 1).padStart(2, '0')}-${String(n).padStart(2, '0')}`;
      out.push({ n, date, gym: this.days().has(date) });
    }
    return out;
  });
  monthCount = computed(() => this.cells().filter(c => c?.gym).length);
  yearCount = computed(() => [...this.days()].filter(d => d.startsWith(this.cursor().getFullYear() + '-')).length);

  ngOnInit() { api('/api/gymdays').then(d => this.days.set(new Set(d))).catch(() => this.failed.set(true)); }
  move(n: number) { const c = this.cursor(); this.cursor.set(new Date(c.getFullYear(), c.getMonth() + n, 1)); }
}
