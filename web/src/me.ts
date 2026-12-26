import { Component, OnInit, output, signal } from '@angular/core';
import { api, post, put, shift } from './insights';
import { Profile, loadProfile, targets } from './goals';

@Component({
  selector: 'app-me',
  template: `
  @if (account(); as a) {
    <form class="card" (submit)="saveName($event)">
      <h2>Account</h2>
      <p class="muted">{{ a.email }}</p>
      <label>First name <input name="firstName" maxlength="60" [value]="a.firstName"></label>
      <label>Last name <input name="lastName" maxlength="60" [value]="a.lastName"></label>
      <button class="add">Save name</button>
    </form>
  }
  <form class="card" (submit)="save($event)">
    <h2>My body</h2>
    <label>Weight <span class="row"><input name="weight" type="number" step="any" min="60" max="600" required [value]="p?.weight ?? ''">
      <select name="wUnit"><option value="lb">lb</option><option value="kg" [selected]="p?.wUnit === 'kg'">kg</option></select></span></label>
    <label>Height (total) <span class="row"><input name="height" type="number" step="any" min="48" max="230" required [value]="p?.height ?? ''">
      <select name="hUnit"><option value="in">in</option><option value="cm" [selected]="p?.hUnit === 'cm'">cm</option></select></span></label>
    <label>Age <input name="age" type="number" min="18" max="100" required [value]="p?.age ?? ''"></label>
    <label>Sex <select name="sex"><option value="5">Male</option><option value="-161" [selected]="p?.sex === -161">Female</option></select></label>
    <label>Activity <select name="activity">@for (a of levels; track a[0]) { <option [value]="a[0]" [selected]="(p?.activity ?? 1.55) === a[0]">{{ a[1] }}</option> }</select></label>
    <label>Aim <select name="aim">@for (a of aims; track a[0]) { <option [value]="a[0]" [selected]="(p?.aim ?? 0) === a[0]">{{ a[1] }}</option> }</select></label>
    <button class="add">Save and calculate</button>
    @if (result(); as r) { <p><b>{{ r.calories }} kcal</b> · protein {{ r.protein }} g · carbs {{ r.carbs }} g · fat {{ r.fat }} g · water {{ r.water }} oz</p> }
    <p class="muted">General estimates, not medical advice.</p>
  </form>
  <button class="danger" type="button" (click)="deleteAccount()">Delete my account</button>`
})
export class Me implements OnInit {
  saved = output<Profile>();
  levels = [[1.2, 'Sedentary (desk job, no exercise)'], [1.375, 'Light (1-3 workouts a week)'], [1.55, 'Moderate (3-5 workouts a week)'], [1.725, 'Very active (6-7 workouts a week)']] as const;
  aims = [[-250, 'Lose slowly (about 0.5 lb a week)'], [0, 'Maintain'], [250, 'Build muscle (about 0.5 lb a week)']] as const;
  p = loadProfile();
  result = signal(this.p ? targets(this.p) : null);
  account = signal<any>(null);

  ngOnInit() { api('/api/profile').then(r => this.account.set(r)).catch(() => {}); }

  async saveName(e: Event) {
    e.preventDefault();
    const f = new FormData(e.target as HTMLFormElement);
    const firstName = String(f.get('firstName') ?? '').trim(), lastName = String(f.get('lastName') ?? '').trim();
    await put('/api/profile', { firstName, lastName });
    this.account.update(a => ({ ...a, firstName, lastName }));
    dispatchEvent(new Event('profilechanged'));
  }

  async deleteAccount() {
    if (!confirm('Delete your account and all your data? This cannot be undone.')) return;
    await api('/api/account', { method: 'DELETE' });
    localStorage.removeItem('token');
    localStorage.removeItem('profile');
    dispatchEvent(new Event('signedout'));
  }

  save(e: Event) {
    e.preventDefault();
    const f = new FormData(e.target as HTMLFormElement), n = (k: string) => +f.get(k)!;
    const p: Profile = { weight: n('weight'), wUnit: String(f.get('wUnit')), height: n('height'), hUnit: String(f.get('hUnit')), age: n('age'), sex: n('sex'), activity: n('activity'), aim: n('aim') };
    localStorage.setItem('profile', JSON.stringify(p));
    put('/api/profile', { data: JSON.stringify(p) }).catch(() => {});
    this.p = p;
    this.result.set(targets(p));
    this.saved.emit(p);
    const today = shift(new Date().toLocaleDateString('en-CA'), 0);
    post(`/api/logs?date=${today}&kind=weight&value=${p.wUnit === 'kg' ? p.weight : p.weight / 2.20462}`).catch(() => {});
  }
}
