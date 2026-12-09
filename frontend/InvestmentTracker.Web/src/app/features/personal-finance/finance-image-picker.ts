import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { normalizeAssetImage } from '../assets/normalize-asset-image';
import { FinanceImage, FinanceImageChange } from './finance-image';

@Component({
  selector: 'app-finance-image-picker',
  imports: [FinanceImage, MatButtonModule],
  template: `
    <div class="picker">
      <app-finance-image [primary]="preview()" [fallback]="fallback()" aria-hidden="true" />
      <div>
        <p class="first"><strong>{{ label() }}</strong></p>
        <p class="hint">PNG, JPEG ou WebP, até 5 MB.</p>
        <div class="actions">
          <button matButton="outlined" type="button" [disabled]="processing()" (click)="file.click()">Selecionar imagem</button>
          @if (preview()) {
            <button matButton="text" type="button" [disabled]="processing()" (click)="remove()">Remover imagem</button>
          }
          @if (change()) {
            <button matButton="text" type="button" [disabled]="processing()" (click)="changed.emit(null)">Desfazer alteração</button>
          }
        </div>
        <input #file type="file" hidden accept="image/png,image/jpeg,image/webp" [disabled]="processing()"
          (change)="pick(file.files?.[0]); file.value = ''">
        @if (processing()) { <p role="status">Preparando imagem…</p> }
        @if (error()) { <p class="notice error" role="alert">{{ error() }}</p> }
      </div>
    </div>
  `,
  styles: [`
    .picker { display: flex; align-items: flex-start; flex-wrap: wrap; gap: 10px 16px; padding: 12px; border: 1px solid var(--border); border-radius: 8px; }
    app-finance-image { --finance-image-size: 64px; }
    p { margin: 0 0 6px; }
    .hint { color: var(--muted); font-size: 13px; }
    .actions { display: flex; flex-wrap: wrap; gap: 6px; }
  `],
})
export class FinanceImagePicker {
  private readonly destroy = inject(DestroyRef);
  readonly label = input.required<string>();
  readonly url = input<string | null>(null);
  readonly fallback = input<string | null>(null);
  readonly version = input<string | null | undefined>(null);
  readonly change = input<FinanceImageChange | null>(null);
  readonly changed = output<FinanceImageChange | null>();
  readonly busy = output<boolean>();
  readonly processing = signal(false);
  readonly error = signal('');

  preview() {
    const change = this.change();
    if (!change) return this.url();
    return change.data ? 'data:image/png;base64,' + change.data : null;
  }

  remove() {
    this.error.set('');
    this.changed.emit(this.version() ? { data: null, expectedVersion: this.version()! } : null);
  }

  async pick(file?: File) {
    if (!file || this.processing()) return;
    this.error.set('');
    if (!['image/png', 'image/jpeg', 'image/webp'].includes(file.type) || file.size === 0 || file.size > 5 * 1024 * 1024) {
      this.error.set('Selecione uma imagem PNG, JPEG ou WebP de até 5 MB.');
      return;
    }
    this.processing.set(true);
    this.busy.emit(true);
    try {
      const data = await normalizeAssetImage(file);
      if (!this.destroy.destroyed) this.changed.emit({ data, expectedVersion: this.version() ?? null });
    } catch {
      if (!this.destroy.destroyed) this.error.set('Não foi possível preparar esta imagem. Selecione outro arquivo.');
    } finally {
      if (!this.destroy.destroyed) {
        this.processing.set(false);
        this.busy.emit(false);
      }
    }
  }
}
