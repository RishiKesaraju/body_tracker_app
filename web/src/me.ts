import { Component, output, signal } from '@angular/core';
import { post, shift } from './insights';
import { Profile, loadProfile, targets } from './goals';

@Component({
  selector: 'app-me',
  template: `
  <form class="card" (submit)="save($event)">
    <h2>My body</h2>
    <label>Weight <span class="row"><input name="weight" type="number" step="any" min="60" max="600" required [value]="p?.weight ?? ''">
      <select name="wUnit"><option value="lb">lb</option><option value="kg" [selected]="p?.wUnit === 'kg'">kg</option></select></span></label>
    <label>Height (total) <span class="row"><input name="height" type="number" step="any" min="48" max="230" required [value]="p?.height ?? ''">
      <select name="hUnit"><option value="in">in</option><option value="cm" [selected]="p?.hUnit === 'cm'">cm</option></select></span></label>
    <label>Age <input name="age" type="number" min="18" max="100" required [value]="p?.age ?? ''"></label>
    <label>Sex <select name="sex"><option value="5">Male</option><option value="-161" [selected]="p?.sex === -161">Female</option></select></label>
    <label>Activity <select name="activity"><option value="1.45">Some exercise</option><option value="1.2" [selected]="p?.activity === 1.2">Mostly sitting</option><option value="1.7" [selected]="p?.activity === 1.7">Very active</option></select></label>
    <label>Aim <select name="aim"><option value="0">Maintain</option><option value="-400" [selected]="p?.aim === -400">Lose slowly</option><option value="300" [selected]="p?.aim === 300">Build muscle</option></select></label>
    <button class="add">Save and calculate</button>
    @if (result(); as r) { <p><b>{{ r.calories }} kcal</b> · protein {{ r.protein }} g · carbs {{ r.carbs }} g · fat {{ r.fat }} g · water {{ r.water }} oz</p> }
    <p class="muted">General estimates, not medical advice.</p>
  </form>`
})
export class Me {
  saved = output<Profile>();
  p = loadProfile();
  result = signal(this.p ? targets(this.p) : null);

  save(e: Event) {
    e.preventDefault();
    const f = new FormData(e.target as HTMLFormElement), n = (k: string) => +f.get(k)!;
    const p: Profile = { weight: n('weight'), wUnit: String(f.get('wUnit')), height: n('height'), hUnit: String(f.get('hUnit')), age: n('age'), sex: n('sex'), activity: n('activity'), aim: n('aim') };
    localStorage.setItem('profile', JSON.stringify(p));
    this.p = p;
    this.result.set(targets(p));
    this.saved.emit(p);
    const today = shift(new Date().toLocaleDateString('en-CA'), 0);
    post(`/api/logs?date=${today}&kind=weight&value=${p.wUnit === 'kg' ? p.weight : p.weight / 2.20462}`).catch(() => {});
  }
}
