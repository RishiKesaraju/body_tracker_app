export interface Profile { sex: number; age: number; weight: number; wUnit: string; height: number; hUnit: string; activity: number; aim: number; }
export const loadProfile = (): Profile | null => JSON.parse(localStorage.getItem('profile') ?? 'null');
export function targets(p: Profile | null) {
  if (!p) return { calories: 2000, protein: 120, carbs: 250, fat: 65, water: 80 };
  const lb = p.wUnit === 'lb' ? p.weight : p.weight * 2.20462;
  const cm = p.hUnit === 'in' ? p.height * 2.54 : p.height;
  const calories = Math.max(1500, Math.round(((10 * lb / 2.20462 + 6.25 * cm - 5 * p.age + p.sex) * p.activity + p.aim) / 10) * 10);
  const protein = Math.round(lb * 0.8), fat = Math.round(calories * 0.25 / 9);
  return { calories, protein, fat, carbs: Math.max(0, Math.round((calories - protein * 4 - fat * 9) / 4)), water: Math.round(lb / 2) };
}
