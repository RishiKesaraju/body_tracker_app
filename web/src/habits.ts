import { Component, OnChanges, computed, input, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Food, api, post } from './insights';
import { targets } from './goals';

@Component({
  selector: 'app-habits',
  imports: [DecimalPipe],
  template: `
  <section class="card"><h2>Today's checklist</h2>
    @for (c of checks(); track c.label) { <div class="check" [class.done]="c.done"><i>{{ c.done ? '✓' : '' }}</i>{{ c.label }}<span>{{ c.detail }}</span></div> }
    <div class="modes">
      <button (click)="drink(8)">+8 oz water</button>
      <button (click)="drink(11); coconut.emit()">+ Coconut water</button>
      <button (click)="drink(-8)">−8 oz</button>
      <button (click)="set('rest', rested() ? 0 : 1)">{{ rested() ? 'Undo rest day' : 'Rest day' }}</button>
      <button (click)="remind()">Remind me</button>
    </div>
    @if (note()) { <p class="muted">{{ note() }}</p> }
  </section>`
})
export class Habits implements OnChanges {
  day = input.required<string>();
  meals = input.required<Food[]>();
  goals = input.required<ReturnType<typeof targets>>();
  coconut = output<void>();
  oz = signal(0);
  rested = signal(false);
  lifted = signal(false);
  note = signal('');
  private timer = 0;

  checks = computed(() => {
    const g = this.goals(), sum = (k: 'protein' | 'calories') => Math.round(this.meals().reduce((s, m) => s + m[k], 0));
    const p = sum('protein'), c = sum('calories');
    return [
      { label: 'Water', done: this.oz() >= g.water, detail: `${this.oz()} / ${g.water} oz` },
      { label: 'Protein', done: p >= g.protein, detail: `${p} / ${g.protein} g` },
      { label: 'Calories on track', done: Math.abs(c - g.calories) <= g.calories * .1, detail: `${c} / ${g.calories}` },
      { label: 'Gym', done: this.lifted() || this.rested(), detail: this.rested() ? 'rest day' : this.lifted() ? 'logged' : 'not yet' }
    ];
  });

  ngOnChanges() { this.refresh(); }

  async refresh() {
    const day = this.day();
    const value = async (kind: string) => (await api('/api/logs?kind=' + kind)).find((l: any) => l.date === day)?.value ?? 0;
    try {
      this.oz.set(await value('oz'));
      this.rested.set(!!await value('rest'));
      this.lifted.set((await api('/api/lifts')).some((l: any) => l.date === day));
    } catch { this.note.set("Couldn't reach the server."); }
  }

  async set(kind: string, value: number) {
    await post(`/api/logs?date=${this.day()}&kind=${kind}&value=${value}`);
    await this.refresh();
  }

  drink(n: number) {
    const total = Math.max(0, this.oz() + n);
    this.oz.set(total);
    this.set('oz', total);
  }

  async remind() {
    if (!('Notification' in window) || await Notification.requestPermission() !== 'granted') return this.note.set('Notifications are not available here.');
    clearInterval(this.timer);
    this.timer = window.setInterval(() => {
      const left = this.checks().filter(c => !c.done).map(c => c.label);
      if (left.length) new Notification('MealLens', { body: 'Still to do: ' + left.join(', ') });
    }, 2 * 3600_000);
    this.note.set('Reminders every 2 hours while this tab stays open.');
  }
}
