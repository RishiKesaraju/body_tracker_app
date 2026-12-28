import { ChangeDetectorRef, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { bootstrapApplication } from '@angular/platform-browser';

import { Insights, Food, api, post, put, shift } from './insights';
import { Me } from './me';
import { Gym } from './gym';
import { Calendar } from './calendar';
import { Habits } from './habits';
import { loadProfile, targets } from './goals';

@Component({
  selector: 'app-root',
  imports: [DecimalPipe, Insights, Me, Gym, Habits, Calendar],
  template: `
  @if (!signedIn()) {
    <main class="auth"><header>MealLens</header>
      <form class="card" (submit)="authenticate($event)">
        <h2>{{ titles[authMode()] }}</h2>
        @if (notice()) { <p class="muted">{{ notice() }}</p> }
        @if (authMode() === 'register') {
          <label>First name <input name="firstName" autocomplete="given-name" maxlength="60" required></label>
          <label>Last name <input name="lastName" autocomplete="family-name" maxlength="60"></label>
        }
        @if (authMode() !== 'reset') { <label>Email <input name="email" type="email" autocomplete="email" required></label> }
        @if (authMode() !== 'forgot') {
          <label>{{ authMode() === 'reset' ? 'New password' : 'Password' }} <input name="password" type="password" minlength="8" [attr.autocomplete]="authMode() === 'login' ? 'current-password' : 'new-password'" required></label>
        }
        @if (authMode() === 'register' || authMode() === 'reset') {
          <label>Confirm password <input name="confirm" type="password" minlength="8" autocomplete="new-password" required></label>
        }
        <button class="add">{{ actions[authMode()] }}</button>
        @if (authMode() === 'login') {
          <button type="button" (click)="showAuth('forgot')">Forgot password?</button>
          <button type="button" (click)="showAuth('register')">New here? Create an account</button>
        } @else {
          <button type="button" (click)="showAuth('login')">Back to sign in</button>
        }
      </form>
      @if (error()) { <p role="alert">{{ error() }}</p> }
    </main>
  } @else {
  <main>
    @if (tab() === 'home') {
      <header>MealLens @if (streak()) { <small>🔥 {{ streak() }} day streak</small> } @if (me()?.firstName) { <small>Hi {{ me().firstName }}</small> } <button class="out" (click)="signOut()">Sign out</button></header>
      <nav class="strip">@for (d of days; track d) {
        <button [class.on]="d === day()" (click)="pick(d)">{{ weekday(d) }}<b>{{ d.slice(8) }}</b></button>
      }</nav>
      <section class="today">
        <div>
          <h1>{{ (goal() > shown() ? goal() - shown() : shown() - goal()) | number:'1.0-0' }}</h1>
          <p>calories {{ shown() > goal() ? 'over' : 'left' }}</p>
          <p class="muted">Goal {{ goal() }} kcal</p>
          @if (!profile()) { <button (click)="show('me')">Set up my metrics</button> }
        </div>
        <svg viewBox="0 0 120 120" aria-hidden="true"><circle cx="60" cy="60" r="52"/>
          <circle class="arc" cx="60" cy="60" r="52" pathLength="100" [style.opacity]="percent() ? 1 : 0" [style.stroke-dashoffset]="100 - percent()"/></svg>
      </section>
      <div class="tiles">@for (t of tiles(); track t.label) {
        <div><b>{{ t.amount | number:'1.0-0' }}g</b><span>{{ t.label }} {{ t.state }}</span>
          <svg viewBox="0 0 120 120" aria-hidden="true"><circle cx="60" cy="60" r="52"/>
            <circle class="arc" cx="60" cy="60" r="52" pathLength="100" [style.stroke]="t.color" [style.opacity]="t.pct ? 1 : 0" [style.stroke-dashoffset]="100 - t.pct"/></svg></div>
      }</div>
      @if (myFoods().length) {
        <h2>My foods</h2>
        <div class="again">@for (f of myFoods(); track f.id) { <button (click)="addMyFood(f)">+ {{ f.name }}</button> }</div>
      }
      @if (recent().length) {
        <h2>Log again</h2>
        <div class="again">@for (m of recent(); track m.id) { <button (click)="logAgain(m)">+ {{ m.name }}</button> }</div>
      }
      <app-habits [day]="day()" [meals]="meals()" [goals]="goals()" (coconut)="logAgain(coconut)" />
      <h2>Logged meals</h2>
      <ul>
        @for (m of meals(); track m.id) {
          <li><span role="button" tabindex="0" (click)="edit(m)" (keyup.enter)="edit(m)">{{ m.name }}<small>P {{ m.protein | number:'1.0-0' }}g · C {{ m.carbs | number:'1.0-0' }}g · F {{ m.fat | number:'1.0-0' }}g</small></span><b>{{ m.calories | number:'1.0-0' }}</b><button (click)="remove(m)" aria-label="Delete meal">✕</button></li>
        } @empty { <li>Nothing logged. Tap + to add a meal.</li> }
      </ul>
    }
    @if (tab() === 'scan') {
      <h2>My foods</h2>
      <div class="foods">
        @for (f of myFoods(); track f.id) {
          <span class="food"><button (click)="addMyFood(f)"><b>{{ f.name }}</b><small>{{ f.calories | number:'1.0-0' }} kcal · P {{ f.protein | number:'1.0-0' }} C {{ f.carbs | number:'1.0-0' }} F {{ f.fat | number:'1.0-0' }}</small></button><button class="x" (click)="editMyFood(f)" aria-label="Edit saved food">✎</button><button class="x" (click)="removeMyFood(f)" aria-label="Delete saved food">✕</button></span>
        } @empty { <p class="muted">Nothing saved yet. Save a food below, then add it with one tap.</p> }
      </div>
      @if (toast()) { <p class="toast">{{ toast() }}</p> }
      <h2>Add a meal</h2>
      <div class="row">
        <input type="search" aria-label="Search foods" placeholder="Search any food: banana, chicken breast, Big Mac..." (input)="typing($any($event.target).value)" (keyup.enter)="search($any($event.target).value)">
        <button (click)="edit(blank)">Manual</button>
      </div>
      @for (p of found(); track $index) { <button class="hit" (click)="pickFood(p)"><b>{{ p.name }}</b><small>{{ p.serving }} · {{ p.calories | number:'1.0-0' }} kcal · P {{ p.protein | number:'1.0-0' }} C {{ p.carbs | number:'1.0-0' }} F {{ p.fat | number:'1.0-0' }}</small></button> }
      @if (draft(); as d) {
        <form #mf class="card" (submit)="saveDraft($event)">
          <h2>{{ draftKind() === 'food' ? 'Edit saved food' : d.id ? 'Edit meal' : 'New meal' }}</h2>
          <label>Name <input name="name" required [value]="d.name"></label>
          @for (k of fields; track k) { <label>{{ labels[k] }} <input [name]="k" type="number" min="0" step="any" [value]="d[k]"></label> }
          <button class="add">{{ draftKind() === 'food' ? 'Save food' : d.id ? 'Save changes' : 'Add to today' }}</button>
          @if (draftKind() === 'meal') { <button type="button" (click)="saveDraftFood(mf)">Save to My foods</button> }
          <button type="button" (click)="draft.set(null)">Cancel</button>
        </form>
      }
      <div class="modes">
        <button [class.on]="mode() === 'food'" (click)="mode.set('food')">Food photo</button>
        <button [class.on]="mode() === 'label'" (click)="mode.set('label')">Label</button>
        <button [class.on]="mode() === 'barcode'" (click)="mode.set('barcode')">Barcode</button>
      </div>
      @if (mode() === 'barcode') { <input class="code" inputmode="numeric" aria-label="Barcode number" placeholder="Or type the barcode and press Enter" (keyup.enter)="find($any($event.target).value)"> }
      <label class="lens" [class.busy]="busy()">
        @if (photo()) { <img [src]="photo()" alt="Your meal"> } @else { <span>Take or choose a photo</span> }
        <input type="file" accept="image/*" (change)="scan($event)" [disabled]="busy()">
        <i></i>
      </label>
      @if (result(); as r) {
        <section class="card">
          <h2>{{ r.name }}</h2>
          <p class="muted">{{ r.serving }} · confidence: {{ r.confidence }}</p>
          <label>Portion {{ portion() }}×
            <input type="range" min="0.25" max="3" step="0.25" [value]="portion()" (input)="portion.set(+$any($event.target).value)">
          </label>
          @for (m of macros(r); track m.label) {
            <div class="bar">{{ m.label }} <b>{{ m.grams * portion() | number:'1.0-0' }} g</b><i [style.--c]="m.color" [style.width.%]="min(m.grams * portion())"></i></div>
          }
          <button class="add" (click)="save(r)">Add {{ r.calories * portion() | number:'1.0-0' }} kcal</button>
          <button type="button" (click)="saveFood(r)">Save to My foods</button>
        </section>
      }
    }
    @if (tab() === 'me') { <app-me [day]="day()" (saved)="profile.set($event)" /> }
    @if (tab() === 'calendar') { <app-calendar (pick)="openDay($event)" /> }
    @if (tab() === 'gym') { <app-gym [day]="day()" /> }
    @if (tab() === 'trends') { <app-insights [day]="day()" [goal]="goal()" [meals]="meals()" (added)="load()" /> }
    @if (error()) { <p role="alert">{{ error() }}</p> }
    <nav class="tabs">
      <button [class.on]="tab() === 'home'" (click)="show('home')">Home</button>
      <button [class.on]="tab() === 'gym'" (click)="show('gym')">Gym</button>
      <button [class.on]="tab() === 'calendar'" (click)="show('calendar')">Calendar</button>
      <button class="plus" aria-label="Add a meal" (click)="show('scan')">+</button>
      <button [class.on]="tab() === 'trends'" (click)="show('trends')">Trends</button>
      <button [class.on]="tab() === 'me'" (click)="show('me')">Me</button>
    </nav>
  </main>
  }`
})
class App {
  profile = signal(loadProfile());
  goals = computed(() => targets(this.profile()));
  goal = computed(() => this.goals().calories);
  today = new Date().toLocaleDateString('en-CA');
  day = signal(this.today);
  days = Array.from({ length: 7 }, (_, i) => shift(this.today, i - 6));
  weekday = (d: string) => new Date(d + 'T12:00').toLocaleDateString('en', { weekday: 'narrow' });
  pick(d: string) { this.day.set(d); this.load(); }
  tiles = computed(() => ([['Protein', 'protein', '#d9534f'], ['Carbs', 'carbs', '#d99a2b'], ['Fat', 'fat', '#4a7dbd']] as const)
    .map(([label, key, color]) => {
      const target = this.goals()[key], eaten = this.meals().reduce((t, m) => t + m[key], 0);
      return { label, color, amount: Math.abs(target - eaten), state: eaten > target ? 'over' : 'left', pct: Math.min(100, eaten / target * 100) };
    }));
  coconut: Food = { name: 'Coconut water (11 oz)', calories: 60, protein: 2, carbs: 12, fat: 0, sodium: 100, potassium: 650, calcium: 60, vitaminC: 5 };
  mode = signal('food');
  photo = signal('');
  busy = signal(false);
  error = signal('');
  result = signal<Food | null>(null);
  portion = signal(1);
  meals = signal<Food[]>([]);
  shown = signal(0);
  total = computed(() => this.meals().reduce((s, m) => s + m.calories, 0));
  percent = computed(() => Math.min(100, this.total() / this.goal() * 100));
  private frame = 0;
  private ref = inject(ChangeDetectorRef);
  tabs = ['scan', 'log', 'trends'];
  tab = signal('home');

  show(tab: string) {
    const change = () => { this.error.set(''); this.tab.set(tab); this.ref.detectChanges(); };
    const doc = document as any;
    doc.startViewTransition ? doc.startViewTransition(change) : change();
  }

  async lookup(code: string) {
    this.result.set(await this.api('/api/barcode/' + encodeURIComponent(code.trim())));
    this.portion.set(1);
  }

  find(code: string) {
    return this.run(() => this.lookup(code));
  }

  resetToken = new URLSearchParams(location.search).get('reset') ?? '';
  signedIn = signal(!!localStorage.getItem('token') && !this.resetToken);
  authMode = signal(this.resetToken ? 'reset' : 'login');
  notice = signal('');
  me = signal<any>(null);
  titles: Record<string, string> = { login: 'Sign in', register: 'Create account', forgot: 'Forgot password', reset: 'Choose a new password' };
  actions: Record<string, string> = { login: 'Sign in', register: 'Create account', forgot: 'Email me a reset link', reset: 'Update password' };

  constructor() {
    addEventListener('signedout', () => this.signedIn.set(false));
    addEventListener('profilechanged', () => this.syncProfile());
    if (this.signedIn()) { this.load(); this.syncProfile(); }
  }

  showAuth(mode: string) {
    this.error.set('');
    this.notice.set('');
    this.authMode.set(mode);
  }

  async authenticate(e: Event) {
    e.preventDefault();
    const f = new FormData(e.target as HTMLFormElement), mode = this.authMode();
    const text = (k: string) => String(f.get(k) ?? '').trim();
    this.error.set('');
    try {
      if ((mode === 'register' || mode === 'reset') && f.get('password') !== f.get('confirm')) { this.error.set("Passwords don't match."); return; }
      if (mode === 'forgot') {
        await post('/api/auth/forgot', { email: text('email') });
        this.notice.set('If that email has an account, a reset link is on its way. It works for one hour.');
        return;
      }
      if (mode === 'reset') {
        await post('/api/auth/reset', { token: this.resetToken, password: f.get('password') });
        history.replaceState(null, '', '/');
        this.resetToken = '';
        this.showAuth('login');
        this.notice.set('Password updated. Sign in with your new password.');
        return;
      }
      const r = await post('/api/auth/' + (mode === 'login' ? 'login' : 'register'), mode === 'login'
        ? { email: text('email'), password: f.get('password') }
        : { email: text('email'), password: f.get('password'), firstName: text('firstName'), lastName: text('lastName') });
      localStorage.setItem('token', r.token);
      this.signedIn.set(true);
      this.load();
      this.syncProfile();
    } catch (err: any) { this.error.set(err?.detail || 'Could not reach the server. Try again in a minute.'); }
  }

  async syncProfile() {
    try {
      const r = await this.api('/api/profile');
      this.me.set(r);
      const local = localStorage.getItem('profile');
      if (r.data) { localStorage.setItem('profile', r.data); this.profile.set(JSON.parse(r.data)); }
      else if (local) await put('/api/profile', { data: local });
    } catch { /* offline or signed out */ }
  }

  signOut() {
    localStorage.removeItem('token');
    localStorage.removeItem('profile');
    this.profile.set(null);
    this.me.set(null);
    this.signedIn.set(false);
  }

  min = (n: number) => Math.min(100, n);
  macros = (r: Food) => [
    { label: 'Protein', grams: r.protein, color: '#2f6b4f' },
    { label: 'Carbs', grams: r.carbs, color: '#c98a1b' },
    { label: 'Fat', grams: r.fat, color: '#b4533c' }];

  private api = api;

  private async run(work: () => Promise<void>) {
    this.error.set('');
    try { await work(); }
    catch (e: any) { this.error.set(e?.detail || (this.mode() === 'barcode' ? 'No product found. Try a sharper photo or type the number.' : 'Request failed. Check that the API is running, then try again.')); }
  }

  load() {
    return this.run(async () => {
      this.meals.set(await this.api('/api/meals?date=' + this.day()));
      this.recent.set(await this.api('/api/recent'));
      this.myFoods.set(await this.api('/api/myfoods'));
      this.streak.set(await this.api('/api/streak?today=' + this.today));
      this.countUp();
    });
  }

  private countUp() {
    cancelAnimationFrame(this.frame);
    const from = this.shown(), to = this.total(), start = performance.now();
    const tick = (now: number) => {
      const t = Math.max(0, Math.min(1, (now - start) / 900));
      this.shown.set(from + (to - from) * (1 - Math.pow(1 - t, 4)));
      if (t < 1) this.frame = requestAnimationFrame(tick);
    };
    this.frame = requestAnimationFrame(tick);
  }

  async scan(e: Event) {
    const input = e.target as HTMLInputElement, file = input.files?.[0];
    if (!file) return;
    input.value = '';
    if (this.mode() !== 'barcode' && !localStorage.getItem('aiConsent')) {
      if (!confirm('Your photo will be sent to a third-party AI service (Google or OpenAI) to estimate nutrition. Allow this?')) return;
      localStorage.setItem('aiConsent', 'yes');
    }
    URL.revokeObjectURL(this.photo());
    this.photo.set(URL.createObjectURL(file));
    this.result.set(null);
    this.busy.set(true);
    const body = new FormData();
    body.append('image', await shrink(file), 'photo.jpg');
    await this.run(async () => {
      if (this.mode() === 'barcode') {
        const { BrowserMultiFormatReader } = await import('@zxing/browser');
        const found = await new BrowserMultiFormatReader().decodeFromImageUrl(this.photo());
        await this.lookup(found.getText());
      } else {
        this.result.set(await this.api('/api/analyze?mode=' + this.mode(), { method: 'POST', body }));
        this.portion.set(1);
      }
    });
    this.busy.set(false);
  }

  save(r: Food) {
    const p = this.portion();
    this.result.set(null);
    return this.run(async () => {
      await this.api('/api/meals', { method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ date: this.day(), name: r.name, ...this.scaled(r, p) }) });
      this.burst();
      this.show('home');
      await this.load();
    });
  }

  scaled(r: any, p: number) {
    return Object.fromEntries(['calories', 'protein', 'carbs', 'fat', 'fiber', 'sodium', 'iron', 'calcium', 'vitaminC', 'potassium'].map(k => [k, (r[k] ?? 0) * p]));
  }

  go(n: number) {
    this.day.set(shift(this.day(), n));
    this.load();
  }


  tilt(e: PointerEvent, reset = false) {
    const el = e.currentTarget as HTMLElement, b = el.getBoundingClientRect();
    el.style.setProperty('--x', String(reset ? 0 : (e.clientX - b.left) / b.width - .5));
    el.style.setProperty('--y', String(reset ? 0 : (e.clientY - b.top) / b.height - .5));
  }

  burst() {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    for (let i = 0; i < 70; i++) {
      const s = document.createElement('i'), a = Math.random() * Math.PI * 2, d = 80 + Math.random() * 240;
      s.className = 'spark';
      s.style.background = ['#c98a1b', '#2f6b4f', '#b4533c', '#7a8f5c'][i % 4];
      document.body.append(s);
      s.animate([{ transform: 'none' }, { transform: `translate(${Math.cos(a) * d}px, ${Math.sin(a) * d + 120}px) rotate(720deg) scale(0)` }],
        { duration: 900 + Math.random() * 700, easing: 'cubic-bezier(.1,.8,.3,1)' }).onfinish = () => s.remove();
    }
  }

  recent = signal<Food[]>([]);
  streak = signal(0);
  found = signal<any[]>([]);
  draft = signal<Food | null>(null);
  draftKind = signal('meal');
  fields = ['calories', 'protein', 'carbs', 'fat', 'fiber', 'sodium', 'potassium', 'calcium', 'iron', 'vitaminC'] as const;
  labels: Record<string, string> = { calories: 'Calories', protein: 'Protein (g)', carbs: 'Carbs (g)', fat: 'Fat (g)', fiber: 'Fiber (g)', sodium: 'Sodium (mg)', potassium: 'Potassium (mg)', calcium: 'Calcium (mg)', iron: 'Iron (mg)', vitaminC: 'Vitamin C (mg)' };
  myFoods = signal<any[]>([]);
  toast = signal('');
  blank: Food = { name: '', calories: 0, protein: 0, carbs: 0, fat: 0 };

  private send(url: string, method: string, body: object) {
    return this.api(url, { method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  }

  edit(m: Food) {
    this.draftKind.set('meal');
    this.draft.set(m);
    this.show('scan');
  }

  search(q: string) {
    q = q.trim();
    if (/^\d{8,14}$/.test(q)) return this.find(q);
    return this.run(async () => this.found.set(await this.api('/api/foods?q=' + encodeURIComponent(q))));
  }

  private timer = 0;

  typing(q: string) {
    clearTimeout(this.timer);
    if (q.trim().length < 2) { this.found.set([]); return; }
    this.timer = window.setTimeout(() => this.search(q), 350);
  }

  pickFood(p: Food) {
    this.found.set([]);
    this.result.set(p);
    this.portion.set(1);
  }

  logAgain(m: Food) {
    return this.run(async () => {
      await this.send('/api/meals', 'POST', { ...m, id: 0, date: this.day() });
      await this.load();
    });
  }

  saveDraft(e: Event) {
    e.preventDefault();
    const d = this.draft()!, data = new FormData(e.target as HTMLFormElement);
    const meal: any = { ...d, date: this.day(), name: data.get('name') };
    for (const k of this.fields) meal[k] = +data.get(k)! || 0;
    if (this.draftKind() === 'food') {
      const food: any = { name: String(data.get('name') ?? '').trim() };
      for (const k of this.fields) food[k] = +data.get(k)! || 0;
      return this.run(async () => {
        await this.send('/api/myfoods/' + d.id, 'PUT', food);
        this.draft.set(null);
        await this.load();
        this.say(`Updated ${food.name}`);
      });
    }
    return this.run(async () => {
      await this.send(d.id ? '/api/meals/' + d.id : '/api/meals', d.id ? 'PUT' : 'POST', meal);
      this.draft.set(null);
      await this.load();
      this.show('home');
    });
  }


  openDay(d: string) {
    this.day.set(d);
    this.load();
    this.show('gym');
  }

  private say(text: string) {
    this.toast.set(text);
    setTimeout(() => this.toast.set(''), 3000);
  }

  editMyFood(f: any) {
    this.draftKind.set('food');
    this.draft.set({ ...f });
    this.show('scan');
    scrollTo({ top: 0, behavior: 'smooth' });
  }

  addMyFood(f: any) {
    return this.run(async () => {
      await post(`/api/myfoods/${f.id}/add?date=${this.day()}`);
      this.burst();
      await this.load();
      this.say(`Added ${f.name} (+${Math.round(f.calories)} kcal)`);
    });
  }

  removeMyFood(f: any) {
    return this.run(async () => {
      await this.api('/api/myfoods/' + f.id, { method: 'DELETE' });
      await this.load();
    });
  }

  saveFood(r: Food) {
    return this.run(async () => {
      await post('/api/myfoods', { name: r.name, ...this.scaled(r, this.portion()) });
      await this.load();
      this.say(`Saved ${r.name} to My foods`);
    });
  }

  saveDraftFood(form: HTMLFormElement) {
    const data = new FormData(form), name = String(data.get('name') ?? '').trim();
    if (!name) { this.say('Add a name first.'); return; }
    const food: any = { name };
    for (const k of this.fields) food[k] = +data.get(k)! || 0;
    return this.run(async () => {
      await post('/api/myfoods', food);
      await this.load();
      this.say(`Saved ${name} to My foods`);
    });
  }

  remove(m: Food) {
    return this.run(async () => { await this.api('/api/meals/' + m.id, { method: 'DELETE' }); await this.load(); });
  }
}

bootstrapApplication(App);

async function shrink(file: File): Promise<Blob> {
  try {
    const img = await createImageBitmap(file);
    const scale = Math.min(1, 1600 / Math.max(img.width, img.height));
    const canvas = document.createElement('canvas');
    canvas.width = Math.round(img.width * scale);
    canvas.height = Math.round(img.height * scale);
    canvas.getContext('2d')!.drawImage(img, 0, 0, canvas.width, canvas.height);
    return await new Promise<Blob>((ok, fail) => canvas.toBlob(b => (b ? ok(b) : fail()), 'image/jpeg', 0.85));
  } catch { return file; }
}
