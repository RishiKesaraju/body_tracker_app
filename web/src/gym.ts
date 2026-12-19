import { Component, OnChanges, computed, input, signal } from '@angular/core';
import { api, post } from './insights';
import { loadProfile } from './goals';

interface Routine { id: number; split: string; exercise: string; weight: number; sets: number; reps: number; }
interface Lift { id: number; date: string; split: string; exercise: string; weight: number; sets: number; reps: number; }
const plans: Record<string, string[]> = {
  Push: ['Bench press', 'Overhead press', 'Incline dumbbell press', 'Triceps pushdown'],
  Pull: ['Deadlift', 'Barbell row', 'Lat pulldown', 'Biceps curl'],
  Legs: ['Squat', 'Romanian deadlift', 'Leg press', 'Calf raise'],
  Upper: ['Bench press', 'Barbell row', 'Overhead press', 'Pull-up'],
  Lower: ['Squat', 'Romanian deadlift', 'Lunge', 'Leg curl']
};

@Component({
  selector: 'app-gym',
  template: `
  <div class="modes">@for (s of splits(); track s) { <button [class.on]="split() === s" (click)="split.set(s)">{{ s }}</button> }</div>
  <input class="code" placeholder="Other split (e.g. Arms), press Enter" (keyup.enter)="addSplit($any($event.target))">
  <section class="card"><h2>{{ split() }} routine</h2>
    @for (r of mine(); track r.id) {
      <div class="rx"><span>{{ r.exercise }}<small>{{ r.sets }} × {{ r.reps }} at {{ show(r.weight) }} {{ unit }}</small></span>
        <span class="bump"><button (click)="bump(r, 5)">+5</button><button (click)="bump(r, 2.5)">+2.5</button><button (click)="bump(r, 1.5)">+1.5</button><button (click)="dropRoutine(r.id)" aria-label="Remove">✕</button></span></div>
    } @empty { <p class="muted">No exercises saved for {{ split() }} yet. Fill the form below and tap Save to routine.</p> }
    @if (mine().length) {
      <button class="add" (click)="toggleDone()">{{ doneToday() ? 'Undo ' + split() + ' for today' : 'I did ' + split() + ' today' }}</button>
      <p class="muted">+5, +2.5 and +1.5 raise the weight for your next {{ split() }} day.</p>
    }
  </section>
  <form #f class="card" (submit)="add($event)">
    <label>Exercise <input name="exercise" list="ex" required></label>
    <datalist id="ex">@for (e of plans[split()] ?? []; track e) { <option [value]="e"></option> }</datalist>
    <label>Weight ({{ unit }}) <input name="weight" type="number" step="any" min="0" required></label>
    <label>Sets <input name="sets" type="number" min="1" value="3" required></label>
    <label>Reps <input name="reps" type="number" min="1" value="8" required></label>
    <button class="add">Log exercise</button>
    <button type="button" (click)="saveRoutine(f)">Save to {{ split() }} routine</button>
    @if (note()) { <p role="status">{{ note() }}</p> }
  </form>
  <ul>@for (l of today(); track l.id) { <li><span>{{ l.exercise }}<small>{{ l.sets }} × {{ l.reps }} at {{ show(l.weight) }} {{ unit }}</small></span><button (click)="remove(l.id)" aria-label="Delete">✕</button></li> }</ul>
  <section class="card"><h2>Strength progress</h2>
    @for (p of progress(); track p.name) {
      <div><b>{{ p.name }}</b> <small>Est. max {{ show(p.latest) }} {{ unit }} · {{ p.change >= 0 ? '+' : '' }}{{ p.change }}% since first log</small>
        <div class="trend">@for (h of p.bars; track $index) { <i [style.height.%]="h"></i> }</div></div>
    } @empty { <p class="muted">Log a lift to start your chart.</p> }
  </section>`
})
export class Gym implements OnChanges {
  day = input.required<string>();
  plans = plans;
  extra = signal<string[]>([]);
  routines = signal<Routine[]>([]);
  splits = computed(() => [...new Set([...Object.keys(plans), ...this.routines().map(r => r.split), ...this.extra()])]);
  mine = computed(() => this.routines().filter(r => r.split === this.split()));
  doneToday = computed(() => this.today().some(l => l.split === this.split()));
  split = signal('Push');
  lifts = signal<Lift[]>([]);
  note = signal('');
  unit = loadProfile()?.wUnit ?? 'lb';
  show = (lb: number) => Math.round(this.unit === 'kg' ? lb / 2.20462 : lb);
  max = (l: Lift) => l.weight * (1 + l.reps / 30);
  today = computed(() => this.lifts().filter(l => l.date === this.day()));

  progress = computed(() => [...new Set(this.lifts().map(l => l.exercise))].map(name => {
    const best = new Map<string, number>();
    for (const l of this.lifts().filter(x => x.exercise === name)) best.set(l.date, Math.max(best.get(l.date) ?? 0, this.max(l)));
    const all = [...best.values()], top = Math.max(...all, 1), latest = all.at(-1)!;
    return { name, latest, change: Math.round((latest / (all[0] || 1) - 1) * 100), bars: all.slice(-8).map(v => v / top * 100) };
  }));

  ngOnChanges() { this.refresh(); }
  async refresh() {
    try { this.lifts.set(await api('/api/lifts')); this.routines.set(await api('/api/routines')); }
    catch { this.note.set("Couldn't reach the server."); }
  }

  async add(e: Event) {
    e.preventDefault();
    const f = new FormData(e.target as HTMLFormElement);
    const exercise = String(f.get('exercise')).trim(), raw = +f.get('weight')!;
    const lift = { date: this.day(), split: this.split(), exercise, weight: this.unit === 'kg' ? raw * 2.20462 : raw, sets: +f.get('sets')!, reps: +f.get('reps')! };
    const before = this.lifts().filter(l => l.exercise === exercise).map(this.max);
    await post('/api/lifts', lift);
    this.note.set(before.length && this.max({ id: 0, ...lift }) > Math.max(...before) ? `🎉 New best on ${exercise}!` : 'Logged.');
    await this.refresh();
  }

  addSplit(el: HTMLInputElement) {
    const name = el.value.trim();
    if (!name) return;
    this.extra.update(x => [...x, name]);
    this.split.set(name);
    el.value = '';
  }

  async saveRoutine(form: HTMLFormElement) {
    const f = new FormData(form), exercise = String(f.get('exercise')).trim(), raw = +f.get('weight')!;
    if (!exercise || !raw) { this.note.set('Add an exercise and weight first.'); return; }
    await post('/api/routines', { split: this.split(), exercise, weight: this.unit === 'kg' ? raw * 2.20462 : raw, sets: +f.get('sets')! || 3, reps: +f.get('reps')! || 8 });
    this.note.set('Saved to ' + this.split() + ' routine.');
    await this.refresh();
  }

  async bump(r: Routine, amount: number) {
    const delta = this.unit === 'kg' ? amount * 2.20462 : amount;
    await api('/api/routines/' + r.id, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...r, weight: r.weight + delta }) });
    this.note.set(`${r.exercise}: +${amount} ${this.unit} next time.`);
    await this.refresh();
  }

  async dropRoutine(id: number) {
    await api('/api/routines/' + id, { method: 'DELETE' });
    await this.refresh();
  }

  async toggleDone() {
    const url = `/api/routines/${encodeURIComponent(this.split())}/complete?date=${this.day()}`;
    await (this.doneToday() ? api(url, { method: 'DELETE' }) : post(url));
    this.note.set(this.doneToday() ? 'Removed from today.' : `${this.split()} logged for today.`);
    await this.refresh();
  }

  async remove(id: number) {
    await api('/api/lifts/' + id, { method: 'DELETE' });
    await this.refresh();
  }
}
