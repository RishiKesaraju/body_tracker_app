import { Component, OnChanges, computed, input, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { loadProfile } from './goals';

export interface Food { id?: number; name: string; serving?: string; confidence?: string; calories: number; protein: number; carbs: number; fat: number; fiber?: number; sodium?: number; iron?: number; calcium?: number; vitaminC?: number; potassium?: number; }

export async function api(url: string, init: RequestInit = {}) {
  const token = localStorage.getItem('token');
  const res = await fetch(url, { ...init, headers: { ...(init.headers as object), ...(token ? { Authorization: 'Bearer ' + token } : {}) } });
  if (res.status === 401 && !url.startsWith('/api/auth')) { localStorage.removeItem('token'); dispatchEvent(new Event('signedout')); }
  if (!res.ok) throw Object.assign(new Error(), { detail: (await res.json().catch(() => null))?.detail });
  return res.status === 204 ? null : res.json();
}
export const post = (url: string, body?: object) => api(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: body && JSON.stringify(body) });
export const put = (url: string, body: object) => api(url, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
export const shift = (day: string, n: number) => {
  const d = new Date(day + 'T12:00');
  d.setDate(d.getDate() + n);
  return d.toLocaleDateString('en-CA');
};

@Component({
  selector: 'app-insights',
  imports: [DecimalPipe],
  template: `
  <section class="card"><h2>Last 7 days</h2>
    <div class="week">@for (d of week(); track d.date) { <div><small>{{ d.calories | number:'1.0-0' }}</small><i [style.height.%]="d.pct"></i>{{ d.label }}</div> }</div>
  </section>
  <section class="card"><h2>Nutrients today</h2>
    @for (n of nutrients(); track n.label) {
      <div class="bar">{{ n.label }} <b>{{ n.total | number:'1.0-0' }} / {{ n.target | number }} {{ n.unit }}</b>
        <i [style.--c]="n.color" [style.width.%]="n.pct"></i>
        @if (n.tip) { <small>{{ n.tip }}</small> }
      </div>
    }
    <form class="supp" (submit)="addSupp($event)">
      <h2>Add nutrients manually</h2>
      <label>Name <input name="name" value="Supplement"></label>
      @for (f of fields; track f[0]) { <label>{{ f[1] }} <input [name]="f[0]" type="number" min="0" step="any"></label> }
      <button class="add">Add to today</button>
    </form>
    <p class="muted">Estimates from your logged food. Food first: a gap on one day doesn't mean you need a supplement.</p>
  </section>`
})
export class Insights implements OnChanges {
  day = input.required<string>();
  goal = input.required<number>();
  meals = input.required<Food[]>();
  added = output<void>();
  fields = [['fiber', 'Fiber (g)'], ['potassium', 'Potassium (mg)'], ['calcium', 'Calcium (mg)'], ['iron', 'Iron (mg)'], ['vitaminC', 'Vitamin C (mg)'], ['sodium', 'Sodium (mg)']];
  stats = signal<{ date: string; calories: number }[]>([]);

  week = computed(() => {
    const max = Math.max(this.goal(), ...this.stats().map(s => s.calories));
    return Array.from({ length: 7 }, (_, i) => {
      const date = shift(this.day(), i - 6);
      const calories = this.stats().find(s => s.date === date)?.calories ?? 0;
      return { date, calories, pct: calories / max * 65, label: new Date(date + 'T12:00').toLocaleDateString('en', { weekday: 'narrow' }) };
    });
  });

  nutrients = computed(() => ([
    ['Fiber', 'fiber', Math.round(this.goal() * .014), 'g', 'beans, oats, berries'],
    ['Potassium', 'potassium', 4700, 'mg', 'potatoes, bananas, coconut water'],
    ['Calcium', 'calcium', 1000, 'mg', 'dairy, tofu, fortified milk'],
    ['Iron', 'iron', loadProfile()?.sex === -161 ? 18 : 8, 'mg', 'lentils, spinach, red meat'],
    ['Vitamin C', 'vitaminC', 90, 'mg', 'citrus, peppers, strawberries'],
    ['Sodium (limit)', 'sodium', 2300, 'mg', '']
  ] as const).map(([label, key, target, unit, foods]) => {
    const total = this.meals().reduce((s, m) => s + (m[key] ?? 0), 0), ratio = total / target;
    const limit = key === 'sodium';
    return { label, total, target, unit, pct: Math.min(100, ratio * 100),
      color: (limit ? ratio > 1 : ratio < .5) ? '#d9534f' : !limit && ratio < .9 ? '#d99a2b' : '#2e8b57',
      tip: !limit && ratio < .9 ? 'Try ' + foods : '' };
  }));

  async addSupp(e: Event) {
    e.preventDefault();
    const form = e.target as HTMLFormElement, f = new FormData(form);
    const body: any = { date: this.day(), name: f.get('name') || 'Supplement', calories: 0, protein: 0, carbs: 0, fat: 0 };
    for (const [k] of this.fields) body[k] = +f.get(k)! || 0;
    await post('/api/meals', body);
    form.reset();
    this.added.emit();
  }

  ngOnChanges() { api('/api/stats?end=' + this.day()).then(s => this.stats.set(s)).catch(() => {}); }
}
