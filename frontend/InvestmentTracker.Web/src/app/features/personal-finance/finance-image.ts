import { Component, computed, input, signal } from '@angular/core';
import { AppIcon } from '../../shared/app-icon';

export interface FinanceImageChange { data: string | null; expectedVersion: string | null }

export function cardImageUrl(id: number | null | undefined, version?: string | null) {
  return id && version ? `/api/personal-finance/cards/${id}/image?v=${encodeURIComponent(version)}` : null;
}

export function statementImageUrl(id: number | null | undefined, cycle: string, version?: string | null) {
  return id && version ? `/api/personal-finance/statements/${id}/${encodeURIComponent(cycle)}/image?v=${encodeURIComponent(version)}` : null;
}

@Component({
  selector: 'app-finance-image',
  imports: [AppIcon],
  template: `@if (source(); as url) {
    <img [src]="url" alt="" decoding="async" loading="lazy" (error)="failed(url)">
  } @else { <app-icon name="wallet" aria-hidden="true" /> }`,
  styles: [`
    :host { display: inline-grid; place-items: center; flex: 0 0 auto; width: var(--finance-image-size, 36px);
      height: var(--finance-image-size, 36px); border: 1px solid var(--border); border-radius: 7px;
      background: var(--surface-soft); color: var(--accent-text); overflow: hidden; }
    img { display: block; width: 100%; height: 100%; min-width: 0; min-height: 0; object-fit: contain;
      background: #fff; }
  `],
})
export class FinanceImage {
  readonly primary = input<string | null>(null);
  readonly fallback = input<string | null>(null);
  private readonly failures = signal(new Set<string>());
  readonly source = computed(() =>
    [this.primary(), this.fallback()].find(url => url !== null && !this.failures().has(url)) ?? null);

  failed(url: string) { this.failures.update(rows => new Set([...rows, url])); }
}
